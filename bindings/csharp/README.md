# ContextSpool.Managed

Headless SafeHandle-based recorder and snapshot bindings for .NET 8 or later.
The package includes the Windows x64 native recorder. Studio, Reporter and WPF
are optional separate applications. Other native runtime assets are unqualified.

Create a Recorder with a private writable directory. Check each Emit status,
then take a snapshot, review its digest and explicitly approve it before export.
Call Shutdown before disposal when persistence is required. The bounded queue
can drop events under load. See the source distribution for integration examples.
