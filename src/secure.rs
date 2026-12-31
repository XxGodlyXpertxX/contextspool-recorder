use crate::{Error, Result};
use cap_std::{
    ambient_authority,
    fs::{Dir, File},
};
use std::path::{Component, Path};

fn denied() -> std::io::Error {
    std::io::Error::new(
        std::io::ErrorKind::PermissionDenied,
        "storage is not private or contains links",
    )
}
fn validate_parent(path: &Path) -> Result<()> {
    if !path.is_absolute()
        || path.file_name().is_none()
        || path
            .components()
            .any(|c| matches!(c, Component::ParentDir | Component::CurDir))
    {
        return Err(Error::InvalidConfig);
    }
    #[cfg(windows)]
    if !matches!(path.components().next(), Some(Component::Prefix(p)) if
        matches!(p.kind(), std::path::Prefix::Disk(_)))
    {
        return Err(Error::InvalidConfig);
    }
    #[cfg(windows)]
    {
        use std::os::windows::ffi::OsStrExt;
        use windows_sys::Win32::Storage::FileSystem::GetDriveTypeW;
        let root = path.ancestors().last().ok_or(Error::InvalidConfig)?;
        let wide: Vec<u16> = root.as_os_str().encode_wide().chain(Some(0)).collect();
        // DRIVE_REMOVABLE, DRIVE_FIXED and DRIVE_RAMDISK only.
        if !matches!(unsafe { GetDriveTypeW(wide.as_ptr()) }, 2 | 3 | 6) {
            return Err(denied().into());
        }
    }
    let parent = path.parent().ok_or(Error::InvalidConfig)?;
    for part in parent.ancestors() {
        let meta = std::fs::symlink_metadata(part)?;
        if !meta.is_dir() || meta.file_type().is_symlink() {
            return Err(denied().into());
        }
        #[cfg(windows)]
        {
            use std::os::windows::fs::MetadataExt;
            if meta.file_attributes() & 0x400 != 0 {
                return Err(denied().into());
            }
        }
    }
    Ok(())
}
pub(crate) fn open_directory(path: &Path) -> Result<Dir> {
    validate_parent(path)?;
    let parent = open_parent(path)?;
    let name = path.file_name().ok_or(Error::InvalidConfig)?;
    // Creation and subsequent opening both use the already anchored parent.
    platform::create(&parent, name)?;
    use cap_fs_ext::DirExt;
    let dir = parent.open_dir_nofollow(name)?;
    platform::check_dir(&dir.try_clone()?.into_std_file())?;
    Ok(dir)
}
pub(crate) fn export_directory(path: &Path) -> Result<Dir> {
    validate_parent(path)?;
    open_parent(path)
}
fn open_parent(path: &Path) -> Result<Dir> {
    use cap_fs_ext::DirExt;
    let parent = path.parent().ok_or(Error::InvalidConfig)?;
    let root = parent.ancestors().last().ok_or(Error::InvalidConfig)?;
    let mut dir = Dir::open_ambient_dir(root, ambient_authority())?;
    for part in parent
        .strip_prefix(root)
        .map_err(|_| Error::InvalidConfig)?
        .components()
    {
        match part {
            Component::Normal(name) => dir = dir.open_dir_nofollow(name)?,
            _ => return Err(Error::InvalidConfig),
        }
    }
    Ok(dir)
}
pub(crate) fn check_file(file: &File) -> Result<()> {
    let f = file.try_clone()?.into_std();
    if !f.metadata()?.is_file() {
        return Err(denied().into());
    }
    platform::check_file(&f)?;
    Ok(())
}

#[cfg(unix)]
mod platform {
    use super::*;
    use std::os::unix::{ffi::OsStrExt, fs::MetadataExt, io::AsRawFd};
    pub fn create(parent: &Dir, name: &std::ffi::OsStr) -> Result<()> {
        let parent = parent.try_clone()?.into_std_file();
        let name = std::ffi::CString::new(name.as_bytes()).map_err(|_| Error::InvalidConfig)?;
        let result = unsafe { libc::mkdirat(parent.as_raw_fd(), name.as_ptr(), 0o700) };
        if result == 0 {
            return Ok(());
        }
        let err = std::io::Error::last_os_error();
        if err.kind() == std::io::ErrorKind::AlreadyExists {
            Ok(())
        } else {
            Err(err.into())
        }
    }
    pub fn check_dir(f: &std::fs::File) -> Result<()> {
        let m = f.metadata()?;
        if m.mode() & 0o077 != 0 || m.uid() != unsafe { libc::geteuid() } {
            return Err(denied().into());
        }
        Ok(())
    }
    pub fn check_file(f: &std::fs::File) -> Result<()> {
        check_dir(f)?;
        if f.metadata()?.nlink() != 1 {
            return Err(denied().into());
        }
        Ok(())
    }
}

#[cfg(windows)]
mod platform {
    use super::*;
    use std::{
        ffi::c_void,
        os::windows::{ffi::OsStrExt, io::AsRawHandle},
        ptr,
    };
    use windows_sys::Win32::{
        Foundation::{CloseHandle, LocalFree, HANDLE},
        Security::{Authorization::*, *},
        Storage::FileSystem::{GetFileInformationByHandle, BY_HANDLE_FILE_INFORMATION},
        System::Threading::{GetCurrentProcess, OpenProcessToken},
    };

    fn user_sid() -> Result<Vec<usize>> {
        unsafe {
            let mut token: HANDLE = ptr::null_mut();
            if OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token) == 0 {
                return Err(std::io::Error::last_os_error().into());
            }
            let mut size = 0;
            GetTokenInformation(token, TokenUser, ptr::null_mut(), 0, &mut size);
            let mut buf = vec![0usize; (size as usize).div_ceil(std::mem::size_of::<usize>())];
            let ok =
                GetTokenInformation(token, TokenUser, buf.as_mut_ptr().cast(), size, &mut size);
            CloseHandle(token);
            if ok == 0 || size == 0 {
                return Err(std::io::Error::last_os_error().into());
            }
            let sid = (*(buf.as_ptr() as *const TOKEN_USER)).User.Sid;
            let len = GetLengthSid(sid) as usize;
            let mut copy = vec![0usize; len.div_ceil(std::mem::size_of::<usize>())];
            ptr::copy_nonoverlapping(sid as *const u8, copy.as_mut_ptr().cast(), len);
            Ok(copy)
        }
    }
    pub fn create(parent: &Dir, name: &std::ffi::OsStr) -> Result<()> {
        use windows_sys::Wdk::{Foundation::OBJECT_ATTRIBUTES, Storage::FileSystem::*};
        use windows_sys::Win32::{
            Foundation::{RtlNtStatusToDosError, OBJ_CASE_INSENSITIVE, UNICODE_STRING},
            Storage::FileSystem::{
                FILE_ADD_FILE, FILE_ADD_SUBDIRECTORY, FILE_ATTRIBUTE_DIRECTORY,
                FILE_LIST_DIRECTORY, FILE_READ_ATTRIBUTES, FILE_SHARE_DELETE, FILE_SHARE_READ,
                FILE_SHARE_WRITE, FILE_TRAVERSE, READ_CONTROL, SYNCHRONIZE,
            },
            System::IO::IO_STATUS_BLOCK,
        };
        let parent = parent.try_clone()?.into_std_file();
        let mut name: Vec<u16> = name.encode_wide().collect();
        let length =
            u16::try_from(name.len().saturating_mul(2)).map_err(|_| Error::InvalidConfig)?;
        if length == 0 {
            return Err(Error::InvalidConfig);
        }
        let name = UNICODE_STRING {
            Length: length,
            MaximumLength: length,
            Buffer: name.as_mut_ptr(),
        };
        let sid = user_sid()?;
        unsafe {
            let mut sid_text: *mut u16 = ptr::null_mut();
            if ConvertSidToStringSidW(sid.as_ptr() as *mut c_void, &mut sid_text) == 0 {
                return Err(std::io::Error::last_os_error().into());
            }
            let mut n = 0;
            while *sid_text.add(n) != 0 {
                n += 1;
            }
            let text = String::from_utf16_lossy(std::slice::from_raw_parts(sid_text, n));
            LocalFree(sid_text.cast());
            let sddl: Vec<u16> = format!("O:{text}D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;{text})\0")
                .encode_utf16()
                .collect();
            let mut sd: PSECURITY_DESCRIPTOR = ptr::null_mut();
            if ConvertStringSecurityDescriptorToSecurityDescriptorW(
                sddl.as_ptr(),
                1,
                &mut sd,
                ptr::null_mut(),
            ) == 0
            {
                return Err(std::io::Error::last_os_error().into());
            }
            // NtCreateFile supports a name relative to the pinned parent handle and
            // supplies the protected DACL atomically on creation. Existing directories
            // are opened without changing their ACL and checked by the caller.
            let attrs = OBJECT_ATTRIBUTES {
                Length: std::mem::size_of::<OBJECT_ATTRIBUTES>() as u32,
                RootDirectory: parent.as_raw_handle() as HANDLE,
                ObjectName: &name,
                Attributes: OBJ_CASE_INSENSITIVE,
                SecurityDescriptor: sd.cast(),
                SecurityQualityOfService: ptr::null(),
            };
            let mut handle: HANDLE = ptr::null_mut();
            let mut io = IO_STATUS_BLOCK::default();
            let status = NtCreateFile(
                &mut handle,
                FILE_LIST_DIRECTORY
                    | FILE_TRAVERSE
                    | FILE_READ_ATTRIBUTES
                    | READ_CONTROL
                    | SYNCHRONIZE
                    | FILE_ADD_FILE
                    | FILE_ADD_SUBDIRECTORY,
                &attrs,
                &mut io,
                ptr::null(),
                FILE_ATTRIBUTE_DIRECTORY,
                FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                FILE_OPEN_IF,
                FILE_DIRECTORY_FILE | FILE_SYNCHRONOUS_IO_NONALERT | FILE_OPEN_REPARSE_POINT,
                ptr::null(),
                0,
            );
            LocalFree(sd);
            if status < 0 {
                return Err(
                    std::io::Error::from_raw_os_error(RtlNtStatusToDosError(status) as i32).into(),
                );
            }
            CloseHandle(handle);
            Ok(())
        }
    }
    fn check_acl(f: &std::fs::File, allow_admin_owner: bool) -> Result<()> {
        let sid = user_sid()?;
        unsafe {
            let mut owner: PSID = ptr::null_mut();
            let mut acl: *mut ACL = ptr::null_mut();
            let mut sd: PSECURITY_DESCRIPTOR = ptr::null_mut();
            let code = GetSecurityInfo(
                f.as_raw_handle() as HANDLE,
                SE_FILE_OBJECT,
                OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
                &mut owner,
                ptr::null_mut(),
                &mut acl,
                ptr::null_mut(),
                &mut sd,
            );
            if code != 0 {
                return Err(std::io::Error::from_raw_os_error(code as i32).into());
            }
            let result = (|| {
                if owner.is_null() || acl.is_null() || IsValidAcl(acl) == 0 {
                    return Err(std::io::Error::new(
                        std::io::ErrorKind::PermissionDenied,
                        "missing owner or invalid storage ACL",
                    )
                    .into());
                }
                // Elevated Windows tokens can assign the built-in Administrators
                // group as the default owner of newly created files.
                let user_owned = EqualSid(owner, sid.as_ptr() as PSID) != 0;
                let admin_owned =
                    allow_admin_owner && IsWellKnownSid(owner, WinBuiltinAdministratorsSid) != 0;
                if !user_owned && !admin_owned {
                    return Err(std::io::Error::new(
                        std::io::ErrorKind::PermissionDenied,
                        "unexpected storage owner",
                    )
                    .into());
                }
                for i in 0..(*acl).AceCount as u32 {
                    let mut ace: *mut c_void = ptr::null_mut();
                    if GetAce(acl, i, &mut ace) == 0 || ace.is_null() {
                        return Err(denied().into());
                    }
                    let h = &*(ace as *const ACE_HEADER);
                    if h.AceType != 0 {
                        return Err(denied().into());
                    }
                    let allowed = &*(ace as *const ACCESS_ALLOWED_ACE);
                    let target = &allowed.SidStart as *const u32 as PSID;
                    if EqualSid(target, sid.as_ptr() as PSID) == 0
                        && IsWellKnownSid(target, WinLocalSystemSid) == 0
                    {
                        return Err(denied().into());
                    }
                }
                Ok(())
            })();
            LocalFree(sd);
            result
        }
    }
    pub fn check_dir(f: &std::fs::File) -> Result<()> {
        check_acl(f, false)
    }
    pub fn check_file(f: &std::fs::File) -> Result<()> {
        unsafe {
            let mut info: BY_HANDLE_FILE_INFORMATION = std::mem::zeroed();
            if GetFileInformationByHandle(f.as_raw_handle() as HANDLE, &mut info) == 0 {
                return Err(std::io::Error::last_os_error().into());
            }
            if info.nNumberOfLinks != 1 || info.dwFileAttributes & 0x400 != 0 {
                return Err(denied().into());
            }
        }
        check_acl(f, true)
    }
}

#[cfg(not(any(windows, unix)))]
mod platform {
    use super::*;
    pub fn create(_: &Path) -> Result<()> {
        Err(Error::InvalidConfig)
    }
    pub fn check_dir(_: &std::fs::File) -> Result<()> {
        Err(Error::InvalidConfig)
    }
    pub fn check_file(_: &std::fs::File) -> Result<()> {
        Err(Error::InvalidConfig)
    }
}

/// Read a bounded local dictionary through the anchored parent. No path is reopened
/// after validation, and links in any component are rejected.
pub(crate) fn read_dictionary(path: &Path) -> Result<Vec<u8>> {
    use cap_fs_ext::{FollowSymlinks, OpenOptionsFollowExt};
    use cap_std::fs::OpenOptions;
    use std::io::Read;
    let parent = export_directory(path)?;
    let mut options = OpenOptions::new();
    options.read(true).follow(FollowSymlinks::No);
    let file = parent
        .open_with(path.file_name().ok_or(Error::InvalidConfig)?, &options)?
        .into_std();
    let meta = file.metadata()?;
    if !meta.is_file() || meta.len() > 65536 {
        return Err(Error::InvalidData);
    }
    #[cfg(windows)]
    {
        use std::os::windows::fs::MetadataExt;
        if meta.file_attributes() & 0x400 != 0 {
            return Err(Error::InvalidData);
        }
    }
    let mut bytes = Vec::new();
    file.take(65537).read_to_end(&mut bytes)?;
    if bytes.len() > 65536 {
        return Err(Error::InvalidData);
    }
    Ok(bytes)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn dictionary_reads_are_bounded_and_do_not_follow_directory_links() {
        let mut random = [0u8; 16];
        getrandom::fill(&mut random).unwrap();
        let root = std::env::temp_dir().join(format!("cs-dict-{}", crate::format::hex(&random)));
        let link = root.with_extension("link");
        std::fs::create_dir(&root).unwrap();
        let file = root.join("codes.json");
        std::fs::write(&file, b"{}").unwrap();
        assert_eq!(read_dictionary(&file).unwrap(), b"{}");
        std::fs::write(&file, vec![b'x'; 65537]).unwrap();
        assert!(read_dictionary(&file).is_err());
        #[cfg(windows)]
        {
            let status = std::process::Command::new("powershell")
                .args(["-NoProfile", "-NonInteractive", "-Command",
                    "$ErrorActionPreference='Stop'; $null=New-Item -ItemType Junction -Path $env:CS_TEST_LINK -Target $env:CS_TEST_ROOT"])
                .env("CS_TEST_LINK", &link).env("CS_TEST_ROOT", &root).status().unwrap();
            assert!(status.success());
            assert!(read_dictionary(&link.join("codes.json")).is_err());
            std::fs::remove_dir(&link).unwrap();
        }
        #[cfg(unix)]
        {
            std::os::unix::fs::symlink(&root, &link).unwrap();
            assert!(read_dictionary(&link.join("codes.json")).is_err());
            std::fs::remove_file(&link).unwrap();
        }
        std::fs::remove_dir_all(root).unwrap();
    }
}
