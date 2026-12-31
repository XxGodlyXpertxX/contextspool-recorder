# Developer integration

The SDK operates independently of the desktop applications. The host chooses event codes, numeric values and static application labels. Never encode secrets in those fields. Use a new private directory under an existing trusted local parent.

## Rust

The complete example lives in [examples/recorder.rs](examples/recorder.rs).

~~~powershell
$store = Join-Path $env:LOCALAPPDATA ("ContextSpool-rust-" + [guid]::NewGuid().ToString("N"))
cargo run --locked --example recorder -- $store
~~~

The example opens the recorder, emits an event, takes a snapshot and shuts down. Check errors from emit, snapshot and shutdown. An accepted event has entered the queue and may still be waiting for the writer.

## C and C++

The [C example](examples/c/main.c) also compiles as C++. Use an x64 Visual Studio developer shell. Build the native library first.

~~~powershell
cargo build --locked --release --lib
$out = Join-Path $env:LOCALAPPDATA ("ContextSpool-native-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $out | Out-Null
cl /nologo /W4 /Iinclude examples\c\main.c "/Fo$out\main.obj" "/Fe$out\example-c.exe" /link /LIBPATH:target\release contextspool.dll.lib
Copy-Item target\release\contextspool.dll $out
$store = Join-Path $out 'recording-c'
& "$out\example-c.exe" $store
~~~

For C++ compile the same example with /TP and a separate output and recording directory.

~~~powershell
cl /nologo /TP /W4 /Iinclude examples\c\main.c "/Fo$out\main-cpp.obj" "/Fe$out\example-cpp.exe" /link /LIBPATH:target\release contextspool.dll.lib
& "$out\example-cpp.exe" (Join-Path $out 'recording-cpp')
~~~

The [header](include/contextspool.h) defines ABI version, status codes, ownership and buffer sizes. Initialize options with cs_options_init. Free each successful handle once, with exclusive ownership for close and free.

## C#

The [managed example](examples/csharp/Program.cs) uses the [SafeHandle binding](bindings/csharp/ContextSpool.cs). For a source build, use the existing interop script with the .NET Framework x64 compiler and MSVC tools.

~~~powershell
.\scripts\build-interop.cmd
$store = Join-Path $env:LOCALAPPDATA ("ContextSpool-csharp-" + [guid]::NewGuid().ToString("N"))
& .\target\interop\example-csharp.exe $store
~~~

For an SDK-based .NET 8 application, use the local managed package described in [SDK packaging](docs/SDK-PACKAGING.md). The matching native DLL must be available for Windows x64. Call Shutdown before disposal when durability errors need to be observed.

## Review and loss accounting

A bounded queue prevents producers from waiting for disk I/O. A full queue can drop or reject events according to policy. Track the returned status and counters. The writer rotates segments, overwriting older retained records. Recovery skips invalid or partial frames and resumes from the highest valid ordinal. Persisted and synced counters are cumulative, while a snapshot contains only retained records.

A snapshot owns immutable payloads. Present the manifest, timeline, events and statistics to the user. Obtain explicit approval for the exact digest before export to a new local destination. Reporter can provide the review UI. Studio opens the resulting bundle read-only. See [ARCHITECTURE.md](ARCHITECTURE.md) for lifecycle and ownership details.
