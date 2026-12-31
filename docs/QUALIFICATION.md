# Qualification and limitations

## Source qualification

The source checkout at 110b4b998d89034552f830715c74c6bb622db5fc was built and exercised on one Windows 11 x64 development host. This is the scope of the retained engineering qualification.

| Area | Result and scope |
| --- | --- |
| Source setup | PowerShell 5.1 built a fresh checkout. PowerShell 7 and the documented CMD invocation reused a verified installation. Repeat setup, interrupted-build recovery, update, removal and preservation of modified files were tested. |
| Applications | Studio opened the synthetic bundle and exercised navigation, timeline selection, search, filters, inspection and report details. Reporter reviewed and exported a consented synthetic snapshot; Studio reopened it and payload hashes matched. |
| SDK | Rust unit and integration tests, formatting, Clippy, native ABI and C/C# examples passed. The managed qualification suite passed 156 checks. |
| Memory | The 199,728-event report reached 514.08 MiB peak working set on this host, below the 600 MiB budget. This measurement does not guarantee the same result on every machine. |
| Local packages | After the source qualification, Cargo package verification and local NuGet creation and consumption passed. The managed package includes the matching native DLL and available third-party notices. These checks did not publish packages. |

Subsequent changes to Cargo and managed package metadata and notice inclusion did not change application code. Package creation and consumption were checked separately after those changes. See the source history for the exact revisions.

## Open checks

- Independent clean Windows 11 x64 source installation remains outstanding. The affirmative winget dependency-installation path was not exercised; missing-dependency refusal and consent-declined behavior were tested.
- Physical DPI, high contrast and screen-reader checks remain open. Automated render-scale checks do not establish accessibility on every system.
- The frozen MSI and other binary distribution remain unqualified. Historical static MSI review covered 607 payload IDs with no CustomAction table and documented per-user ICE91 warnings. Protected Windows 11 install, repair, upgrade, rollback and uninstall cases did not complete.
- Independent security review and vendor adjudication remain open. A zero-detection scan does not establish safety.

Windows 10, Linux, macOS and other architectures are unqualified. Reports are unencrypted. Payload hashes establish consistency with a supplied manifest and cannot authenticate its sender. See the [security review](SECURITY-REVIEW.md).
