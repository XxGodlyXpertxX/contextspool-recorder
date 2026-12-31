# Local SDK packaging

The headless Rust SDK and .NET binding can be built independently of the desktop UI. The managed package contains the matching Windows x64 native library. Other native platforms remain unqualified.

## Managed package

First complete [source setup](INSTALLATION.md). From the checkout, run

~~~powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
~~~

The script selects the latest completed default installation. Use -InstallationPath for a custom installation and -OutputRoot for a different local output directory. It creates a new package directory under Local AppData\ContextSpool\Packages, verifies the embedded native DLL against the installation hash, and writes SHA256SUMS.txt. It does not push to a package feed.

For a local consuming project, use the printed package directory as a NuGet source and the version in the package filename.

~~~powershell
dotnet add .\MyApp\MyApp.csproj package ContextSpool.Managed --version 0.1.0 --source <package-directory>
~~~

Replace the example project and directory with local paths. Keep the matching native runtime asset in the application output. See [interop](../INTEROP.md) for ownership and shutdown guidance.

## Rust crate

From a source checkout with the MSVC toolchain, run

~~~powershell
cargo package --locked
~~~

Cargo creates a local .crate archive under target\package and verifies the package build. Review its contents and license notices before any redistribution. No command here publishes to crates.io or NuGet.
