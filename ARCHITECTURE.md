# Architecture

![Local recording and explicit snapshot review](docs/branding/architecture.png)


## Components

The Rust recorder owns a bounded multi-producer channel and one writer thread. Producers validate a fixed event schema and use a nonblocking queue send. The writer assigns sequence numbers, encodes frames and writes the active segment. It drains up to 64 immediately available events per batch and groups contiguous writes within a segment. It does not wait to fill a batch. Control messages share the queue with events. C and C# callers use the same recorder through ABI version 1.

The optional PreservePriority policy reserves one eighth of queue slots, with a minimum of one when capacity exceeds one, for Warn and higher. It does not evict queued events or guarantee delivery. A bounded reservation attempt can drop events during contention. The default remains DropNewest.

## Delivery and durability

An accepted event has entered the in-process queue. Acceptance does not mean the event has reached disk. A full queue returns Dropped for drop-newest or QueueFull for reject. Invalid events and calls after shutdown or worker failure are rejected. Producers may also be rejected during a concurrent lifecycle transition. Producers never wait for queue space or disk I/O.

Persisted means the writer completed the frame write to the operating system. Synced is the persisted count at the last successful OS file sync. It is a cumulative session count and does not imply those frames remain in the ring. Interval durability requests a sync at the configured interval while there is new data. On-demand durability syncs during flush, snapshot and shutdown. Rotation can overwrite earlier records before a sync.

Flush places a barrier in the queue and syncs events ahead of it. Concurrent producers may enqueue later events. Snapshot briefly pauses admission while it captures counters and enqueues its barrier. Producers can receive Busy during this interval. The writer syncs and copies retained records into immutable owned data. Admission counters describe the barrier and writer counters describe its processed prefix. Concurrent rejections may occur during capture. Live statistics are independently sampled. Shutdown stops admission, drains the queue and requests a sync. A timeout does not cancel an already queued control operation or the writer. Retry shutdown to observe completion. A failed writer stops processing and subsequent operations report failure. Dropping a recorder attempts shutdown for up to one second, so applications should call shutdown explicitly to observe errors.

These guarantees depend on the operating system and storage device honoring sync requests. Process termination can lose queued events and a torn write can lose a frame. Power loss, filesystem metadata durability and hardware cache behavior require separate qualification.

## Storage

The directory is created under an existing absolute local parent. Windows storage uses a protected DACL for the current user and SYSTEM. Existing storage and files are checked for ownership, ACLs and reparse points. Directory traversal opens components without following links. Files are opened without following links and must have one hard link. A lock file permits one recorder per directory. Unix checks exist for development and remain unqualified.

The layout file fixes the segment count and slots per segment. Each slot is 168 bytes. A frame contains a magic value, format version, length, random session ID, session sequence, global ordinal, monotonic elapsed nanoseconds, estimated Unix milliseconds, event code, kind, level, signed value, fixed-width application ID and version, and a truncated SHA-256 checksum. Integer fields are little endian. The checksum detects accidental corruption and provides no authentication.

The writer rotates to the next segment when full and truncates it. Recovery scans bounded segments, skips invalid or partial slots and resumes after the highest valid ordinal. A new session starts its own sequence and monotonic clock. Timestamp order within a session is nondecreasing. Global ordinals order retained frames across restarts. A corrupted layout or unexpected directory entry causes initialization to fail. Storage is bounded by segment slots plus the layout and lock files.

Windows files may be owned by the built-in Administrators group when created by an elevated token. Such files must still have an ACL restricted to the current user and SYSTEM. The storage directory itself must be owned by the current user.

## Data and review

Events contain only a kind, level, nonzero numeric code and signed numeric value. Applications supply static, validated ASCII application ID and version labels. There is no free-text event field or automatic environment, input, memory or network collection. Callers must allowlist codes and values in their own application and avoid encoding secrets in numeric values or labels.

A snapshot owns its timeline, JSONL events, statistics and manifest. The manifest lists SHA-256 hashes, included fields and exclusions. Its SHA-256 digest is presented for review. Approval requires the exact digest and returns a separate handle referencing the same immutable content. The host must obtain informed user consent before approval. Export writes a temporary ZIP in the selected destination directory, syncs it and creates a new destination using a hard link. Existing destinations are never replaced. The destination must support hard links. The host is responsible for selecting a private destination and managing retention.

Rust exposes each snapshot component as bytes. The C ABI exposes the manifest, timeline, digest, events and statistics through cs_snapshot_read. The C# binding exposes the same data as strings. Review all payloads before requesting approval.

The separate read-only bundle inspector validates the local archive structure and payload hashes without extraction. It offers no approval or export operation. Hashes do not authenticate an imported bundle. See [UI_ARCHITECTURE.md](UI_ARCHITECTURE.md) for the versioned data contract and limits.

## ABI and ownership

Call cs_abi_version and cs_options_init with the supported version and exact structure size. UTF-8 slices are borrowed only during the call. They exclude a terminating NUL. Paths must be absolute. Options and output buffers belong to the caller. A size query for cs_snapshot_read returns the required byte count without a terminator. Allocate that count and read again.

The status codes and structures are defined in [contextspool.h](include/contextspool.h). Timeout values must be 1 through 60000 milliseconds. An I/O status does not expose OS error details through the ABI. Initialize output handles to null and free each successful handle exactly once. Snapshot and approval handles may outlive the recorder. The C API requires valid, aligned pointers and valid buffer lengths. Invalid non-null pointers and use-after-free are undefined behavior.

Operations on a live recorder are thread-safe. Close and free must have exclusive ownership and must never race with another operation on the same handle. Concurrent shutdown calls may return Busy. The C# wrapper uses SafeHandle to keep native handles alive during calls. Call Shutdown before Dispose when durability errors must be observed.

## Bounds

Defaults are a 1024-event queue, four 256 KiB segments and a one-second sync interval. Configuration limits queue capacity to 65536, segments to 2 through 16, each segment to 4 MiB and total configured segment capacity to 32 MiB. Segment capacity is rounded down to whole frames. Snapshot memory is bounded by retained data per snapshot. The application owns the number and lifetime of snapshots.
