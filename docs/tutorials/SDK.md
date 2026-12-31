# Integrate the SDK

Start with the [interop guide](../../INTEROP.md) for the Rust, C, C++ and C# APIs and build commands. The SDK can run without Studio or Reporter.

1. Create a private local recording directory and configure bounded storage.
2. Emit a numeric code, severity, kind and signed 64-bit value. Keep labels and values free of secrets.
3. Flush or shut down according to the durability requirements of the host.
4. Capture a snapshot, present its content to the user and obtain explicit approval of its digest.
5. Export the approved snapshot to a new local path.

The Windows managed package includes the matching native x64 library. Keep native dependencies in the application deployment. See [build guide](../BUILD.md) for package verification and [the C# example](../../examples/csharp/Program.cs).
