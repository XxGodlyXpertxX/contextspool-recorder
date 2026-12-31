# Build guide

## Prerequisites

Use Windows x64, Git, Rust 1.89 or newer with the MSVC x64 toolchain, Visual Studio C++ Build Tools with the Windows SDK, .NET 8 SDK for the root SDK scope, and .NET 10 SDK for the desktop scope. The checked-in global.json files select compatible feature bands. Install Python 3.11 or newer for the validation scripts. Use a Visual Studio x64 developer shell for native examples.

Check `rustc --version`, `cargo --version`, `dotnet --version` at the root and in `desktop`, and `python --version`. Follow your organization's software installation and network policies. Dependency restore accesses the configured package feeds.

## SDK and desktop

From the repository root

```powershell
cargo fetch --locked
cargo build --locked --release --lib
if ($LASTEXITCODE) { throw 'Native build failed' }
.\scripts\build-desktop.ps1
if ($LASTEXITCODE) { throw 'Desktop build failed' }
```

The desktop script builds Studio, Reporter, the example host, custom host and qualification project in Release, then runs the managed qualification checks on synthetic data. Output is under each project's `bin\Release` directory. The native library is copied from `target\release`. Launch Studio from its Release output. The Demo host provides a synthetic Reporter workflow.

For native and C# interop smoke checks

```powershell
cmd /c scripts\build-interop.cmd
if ($LASTEXITCODE) { throw 'Interop build failed' }
python scripts/test-abi.py --dll target/release/contextspool.dll --out target/abi.json
if ($LASTEXITCODE) { throw 'ABI check failed' }
python scripts/test-managed-host.py
if ($LASTEXITCODE) { throw 'Managed check failed' }
```

The interop build uses the .NET Framework x64 C# compiler supplied with Windows and the Visual Studio C++ tools. For routine source checks run `cargo fmt --check`, `cargo clippy --locked --all-targets -- -D warnings` and `cargo test --locked`. Some Windows unit tests create temporary junctions in their own synthetic test directories.

## Reproducibility

Record the source commit, clean working tree status, OS and architecture, exact Rust/MSVC/.NET/Python versions, dependency lockfile, restored package identities, and build commands. Preserve build logs and SHA-256 hashes of outputs. Rust dependencies are pinned by Cargo.lock. Desktop projects use deterministic compilation settings; SDK patches, native linker, paths, runtime packages and signing can affect final bytes. A clean independent rebuild and byte comparison are required before claiming bit-for-bit reproducibility.

## Distribution boundary

The source tree includes [MSI authoring](../installer/msi/README.md) for engineering review. The MSI candidate is not distributed or rebuilt by source setup. Binary release requires independent review and protected Windows runtime qualification. For a local managed SDK package, see [SDK packaging](SDK-PACKAGING.md).
