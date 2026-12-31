using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ContextSpool {
    internal static class NativeText {
        internal static string DecodeUtf8(IntPtr buffer, int length) {
#if NET8_0_OR_GREATER
            return Marshal.PtrToStringUTF8(buffer, length);
#else
            // The .NET Framework smoke compiler has no PtrToStringUTF8.
            byte[] bytes=new byte[length];
            Marshal.Copy(buffer, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
#endif
        }
    }
    public enum Status { Ok=0, InvalidConfig=1, InvalidEvent=2, Dropped=3, QueueFull=4,
        Closed=5, WorkerFailed=6, Timeout=7, Busy=8, InvalidData=9,
        ApprovalMismatch=10, BufferTooSmall=11, IoError=12 }
    public enum EventKind : uint { Event=1, Breadcrumb=2 }
    public enum Level : uint { Trace=0, Info=1, Warn=2, Error=3, Fatal=4 }
    public enum Backpressure : uint { DropNewest=0, Reject=1, PreservePriority=2 }
    public enum Durability : uint { OnDemand=0, Interval=1 }
    public sealed class RecorderOptions {
        public uint QueueCapacity { get; set; }
        public uint Segments { get; set; }
        public ulong SegmentBytes { get; set; }
        public uint FlushMs { get; set; }
        public Backpressure Backpressure { get; set; }
        public Durability Durability { get; set; }
        public RecorderOptions() {
            QueueCapacity=1024; Segments=4; SegmentBytes=256*1024; FlushMs=1000;
            Backpressure=Backpressure.DropNewest; Durability=Durability.Interval;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Statistics {
        public ulong Accepted, Dropped, Rejected, Persisted, Overwritten, Recovered, Corrupt, Synced;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Slice { internal IntPtr Data; internal UIntPtr Length; }
    internal sealed class Utf8 : IDisposable {
        private GCHandle pin;
        internal Slice Value;
        internal Utf8(string text) {
            if (text == null) throw new ArgumentNullException("text");
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            Value = new Slice { Data=pin.AddrOfPinnedObject(), Length=(UIntPtr)bytes.Length };
        }
        public void Dispose() { if (pin.IsAllocated) pin.Free(); }
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Options {
        internal uint Size, Abi;
        internal Slice Directory, AppId, AppVersion;
        internal uint QueueCapacity, Segments;
        internal ulong SegmentBytes;
        internal uint FlushMs, Backpressure, Durability;
    }
    internal sealed class RecorderHandle : SafeHandleZeroOrMinusOneIsInvalid {
        internal RecorderHandle(IntPtr p) : base(true) { SetHandle(p); }
        protected override bool ReleaseHandle() { return Native.cs_close(handle)==0; }
    }
    internal sealed class SnapshotHandle : SafeHandleZeroOrMinusOneIsInvalid {
        internal SnapshotHandle(IntPtr p) : base(true) { SetHandle(p); }
        protected override bool ReleaseHandle() { return Native.cs_snapshot_free(handle)==0; }
    }
    internal sealed class ApprovedHandle : SafeHandleZeroOrMinusOneIsInvalid {
        internal ApprovedHandle(IntPtr p) : base(true) { SetHandle(p); }
        protected override bool ReleaseHandle() { return Native.cs_approved_free(handle)==0; }
    }
    internal sealed class BundleHandle : SafeHandleZeroOrMinusOneIsInvalid {
        internal BundleHandle(IntPtr p) : base(true) { SetHandle(p); }
        protected override bool ReleaseHandle() { return Native.cs_bundle_free(handle)==0; }
    }
    internal static class Native {
        const string Dll = "contextspool";
        const CallingConvention C = CallingConvention.Cdecl;
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern uint cs_abi_version();
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_options_init(uint abi, out Options o, UIntPtr size);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_open(ref Options o, out IntPtr r);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_emit(RecorderHandle r, uint kind, uint level, uint code, long value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_flush(RecorderHandle r, uint ms);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_shutdown(RecorderHandle r, uint ms);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_stats(RecorderHandle r, out Statistics s);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_close(IntPtr r);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_snapshot(RecorderHandle r, uint ms, out IntPtr s);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_snapshot_read(SnapshotHandle s, uint field, IntPtr buffer, UIntPtr capacity, out UIntPtr required);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_snapshot_approve(SnapshotHandle s, Slice digest, out IntPtr a);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_snapshot_export(ApprovedHandle a, Slice path);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_snapshot_free(IntPtr s);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_approved_free(IntPtr a);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_bundle_open(Slice path, out IntPtr b);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_bundle_open_compact(Slice path, out IntPtr b);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_bundle_read(BundleHandle b, uint field, IntPtr buffer, UIntPtr capacity, out UIntPtr required);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_bundle_read_range(BundleHandle b, uint field, UIntPtr offset, IntPtr buffer, UIntPtr capacity, out UIntPtr written);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_bundle_free(IntPtr b);
        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
        [DllImport(Dll, CallingConvention=C)] internal static extern int cs_dictionary_read(Slice path, IntPtr buffer, UIntPtr capacity, out UIntPtr required);
        internal static void Check(int status) {
            if (status != 0) throw new ContextSpoolException((Status)status);
        }
    }
    public sealed class ContextSpoolException : Exception {
        public Status Status { get; private set; }
        internal ContextSpoolException(Status status) : base("ContextSpool: " + status) { Status=status; }
    }
    public sealed class Recorder : IDisposable {
        private readonly RecorderHandle handle;
        public Recorder(string directory, string appId, string appVersion)
            : this(directory, appId, appVersion, null) {}
        public Recorder(string directory, string appId, string appVersion, RecorderOptions options) {
            if (Native.cs_abi_version()!=1) throw new NotSupportedException("Unsupported ContextSpool ABI");
            Options o;
            Native.Check(Native.cs_options_init(1, out o, (UIntPtr)Marshal.SizeOf(typeof(Options))));
            if (options!=null) {
                o.QueueCapacity=options.QueueCapacity; o.Segments=options.Segments;
                o.SegmentBytes=options.SegmentBytes; o.FlushMs=options.FlushMs;
                o.Backpressure=(uint)options.Backpressure; o.Durability=(uint)options.Durability;
            }
            using (var d=new Utf8(directory))
            using (var id=new Utf8(appId))
            using (var v=new Utf8(appVersion)) {
                o.Directory=d.Value; o.AppId=id.Value; o.AppVersion=v.Value;
                IntPtr p; Native.Check(Native.cs_open(ref o, out p));
                handle=new RecorderHandle(p);
            }
        }
        public Status Emit(EventKind kind, Level level, uint code, long value) {
            return (Status)Native.cs_emit(handle, (uint)kind, (uint)level, code, value);
        }
        public void Flush(uint timeoutMs) { Native.Check(Native.cs_flush(handle, timeoutMs)); }
        public void Shutdown(uint timeoutMs) { Native.Check(Native.cs_shutdown(handle, timeoutMs)); }
        public Statistics Stats { get { Statistics s; Native.Check(Native.cs_stats(handle, out s)); return s; } }
        public Snapshot Snapshot(uint timeoutMs) {
            IntPtr p; Native.Check(Native.cs_snapshot(handle, timeoutMs, out p)); return new Snapshot(p);
        }
        public void Dispose() { handle.Dispose(); }
    }
    public sealed class Snapshot : IDisposable {
        private readonly SnapshotHandle handle;
        internal Snapshot(IntPtr p) { handle=new SnapshotHandle(p); }
        private string Read(uint field) {
            UIntPtr size;
            Native.Check(Native.cs_snapshot_read(handle, field, IntPtr.Zero, UIntPtr.Zero, out size));
            int n=checked((int)size.ToUInt64());
            if (n==0) return "";
            IntPtr p=Marshal.AllocHGlobal(n);
            try {
                Native.Check(Native.cs_snapshot_read(handle, field, p, (UIntPtr)n, out size));
                // Decode directly from the native buffer without a payload-sized
                // managed byte array on the large object heap.
                return NativeText.DecodeUtf8(p,n);
            } finally { Marshal.FreeHGlobal(p); }
        }
        public string Manifest { get { return Read(1); } }
        public string Timeline { get { return Read(2); } }
        public string Digest { get { return Read(3); } }
        public string EventsJsonLines { get { return Read(4); } }
        public string StatisticsJson { get { return Read(5); } }
        public ApprovedSnapshot Approve(string reviewedDigest) {
            using (var d=new Utf8(reviewedDigest)) {
                IntPtr p; Native.Check(Native.cs_snapshot_approve(handle, d.Value, out p));
                return new ApprovedSnapshot(p);
            }
        }
        public void Dispose() { handle.Dispose(); }
    }
    public sealed class ApprovedSnapshot : IDisposable {
        private readonly ApprovedHandle handle;
        internal ApprovedSnapshot(IntPtr p) { handle=new ApprovedHandle(p); }
        public void Export(string absolutePath) {
            using (var p=new Utf8(absolutePath)) Native.Check(Native.cs_snapshot_export(handle, p.Value));
        }
        public void Dispose() { handle.Dispose(); }
    }
    /// <summary>Bounded, handle-relative reading of a local developer dictionary.</summary>
    public static class LocalDictionary {
        public static byte[] Read(string absolutePath) {
            byte[] bytes=new byte[65536];
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try {
                using (var path=new Utf8(absolutePath)) {
                    UIntPtr size;
                    Native.Check(Native.cs_dictionary_read(path.Value,pin.AddrOfPinnedObject(),(UIntPtr)bytes.Length,out size));
                    int count=checked((int)size.ToUInt64());
                    Array.Resize(ref bytes,count);
                    return bytes;
                }
            } finally { pin.Free(); }
        }
    }
    /// <summary>Read-only inspection of a local archive. Hashes do not establish authenticity.</summary>
    public sealed class BundleInspection : IDisposable {
        private readonly BundleHandle handle;
        public BundleInspection(string absolutePath) : this(absolutePath,false) { }
        /// <summary>Validates the complete bundle and releases the native timeline.
        /// The caller must reconstruct and verify the timeline before presenting it.
        /// Timeline accessors are unavailable on this inspection.</summary>
        public static BundleInspection OpenCompact(string absolutePath) { return new BundleInspection(absolutePath,true); }
        private BundleInspection(string absolutePath,bool compact) {
            using (var p=new Utf8(absolutePath)) {
                IntPtr b;
                Native.Check(compact ? Native.cs_bundle_open_compact(p.Value, out b) : Native.cs_bundle_open(p.Value, out b));
                handle=new BundleHandle(b);
            }
        }
        private string Read(uint field) {
            UIntPtr size;
            Native.Check(Native.cs_bundle_read(handle, field, IntPtr.Zero, UIntPtr.Zero, out size));
            int n=checked((int)size.ToUInt64());
            if (n==0) return "";
            IntPtr p=Marshal.AllocHGlobal(n);
            try {
                Native.Check(Native.cs_bundle_read(handle, field, p, (UIntPtr)n, out size));
                return NativeText.DecodeUtf8(p,n);
            } finally { Marshal.FreeHGlobal(p); }
        }
        private byte[] ReadBytes(uint field) {
            UIntPtr size;
            Native.Check(Native.cs_bundle_read(handle, field, IntPtr.Zero, UIntPtr.Zero, out size));
            int n=checked((int)size.ToUInt64());
            if(n==0) return new byte[0];
            byte[] bytes=new byte[n];
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try {
                Native.Check(Native.cs_bundle_read(handle,field,pin.AddrOfPinnedObject(),(UIntPtr)n,out size));
                if(size.ToUInt64()!=(ulong)n) throw new InvalidOperationException("Bundle length changed.");
                return bytes;
            } finally { pin.Free(); }
        }
        // Caller owns the returned arrays. The native handle remains alive during each copy.
        public byte[] ReadTimelineBytes() { return ReadBytes(2); }
        public byte[] ReadEventsBytes() { return ReadBytes(4); }
        private byte[][] ReadChunks(uint field,System.Threading.CancellationToken token) {
            UIntPtr size;
            Native.Check(Native.cs_bundle_read(handle,field,IntPtr.Zero,UIntPtr.Zero,out size));
            int n=checked((int)size.ToUInt64());
            const int chunkSize=65536;
            byte[][] chunks=new byte[(n+chunkSize-1)/chunkSize][];
            for(int i=0,offset=0;i<chunks.Length;i++) {
                token.ThrowIfCancellationRequested();
                byte[] chunk=new byte[Math.Min(chunkSize,n-offset)];
                var pin=GCHandle.Alloc(chunk,GCHandleType.Pinned);
                try {
                    Native.Check(Native.cs_bundle_read_range(handle,field,(UIntPtr)offset,pin.AddrOfPinnedObject(),(UIntPtr)chunk.Length,out size));
                    if(size.ToUInt64()!=(ulong)chunk.Length) throw new InvalidOperationException("Bundle length changed.");
                } finally { pin.Free(); }
                chunks[i]=chunk; offset+=chunk.Length;
            }
            return chunks;
        }
        public byte[][] ReadTimelineChunks(System.Threading.CancellationToken token) { return ReadChunks(2,token); }
        public byte[][] ReadEventsChunks(System.Threading.CancellationToken token) { return ReadChunks(4,token); }
        public string Manifest { get { return Read(1); } }
        public string Timeline { get { return Read(2); } }
        public string EventsJsonLines { get { return Read(4); } }
        public string StatisticsJson { get { return Read(5); } }
        public void Dispose() { handle.Dispose(); }
    }
}
