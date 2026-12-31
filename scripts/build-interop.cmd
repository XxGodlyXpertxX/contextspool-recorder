@echo off
setlocal
pushd "%~dp0.."
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" goto no_vs
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%i"
if not defined VSROOT goto no_vs
call "%VSROOT%\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64 >nul
if errorlevel 1 goto failed
cargo build --locked --release
if errorlevel 1 goto failed
if not exist target\interop mkdir target\interop
cl /nologo /W4 /Iinclude examples\c\main.c /Fotarget\interop\main.obj /Fetarget\interop\example-c.exe /link /LIBPATH:target\release contextspool.dll.lib
if errorlevel 1 goto failed
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto no_csc
"%CSC%" /nologo /out:target\interop\example-csharp.exe bindings\csharp\ContextSpool.cs examples\csharp\Program.cs
if errorlevel 1 goto failed
"%CSC%" /nologo /out:target\interop\managed-smoke.exe bindings\csharp\ContextSpool.cs tests\interop\ManagedSmoke.cs
if errorlevel 1 goto failed
copy /y target\release\contextspool.dll target\interop\contextspool.dll >nul
popd
exit /b 0
:no_vs
echo Visual Studio C++ Build Tools with vswhere are required.
goto failed
:no_csc
echo .NET Framework x64 C# compiler is required for this smoke build.
:failed
popd
exit /b 1
