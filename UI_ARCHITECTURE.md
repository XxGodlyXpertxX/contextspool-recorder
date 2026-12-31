# UI architecture

The headless SDK owns recording, storage, immutable snapshots, digest approval and local export. Rust, C and the existing .NET 8 binding remain usable without WPF. The C ABI remains version 1.

## Optional desktop layers

| Layer | Responsibility |
| --- | --- |
| ContextSpool.Managed | The existing SafeHandle binding, compiled separately for the desktop target. |
| ContextSpool.Diagnostics | Bounded, strict presentation validation and typed 64-bit data. No UI dependency. |
| ContextSpool.Controls | Shared WPF theme, virtualized event browser, filtering and inspector. |
| ContextSpool.Reporter | Embeddable review control with explicit digest consent and local export. |
| ContextSpool.Studio | Offline, read-only bundle viewer. It has no approval or export operation. |
| ContextSpool.CustomHost | Independent host example without a Reporter reference. |

The native inspector opens an absolute local path without following links. It accepts exactly four stored ZIP entries, checks lengths and hashes, validates the complete event and statistics schemas, and checks the timeline against the events. It never extracts entries. The archive limit is 192 MiB, with separate limits for each entry and 199,728 events. The desktop parser independently validates the contract before displaying data. Numeric fields remain signed or unsigned 64-bit integers throughout.

Hash checks establish consistency with the supplied manifest. They cannot establish sender authenticity. Imported labels and values remain untrusted and may contain sensitive application data. WPF displays them as text. No imported markup is executed.

## Ownership and concurrency

The host transfers a snapshot to `ReporterControl.SetSnapshotAsync` on the UI dispatcher. The control owns it after the call is accepted. The host must keep the recorder's storage directory available until review and export finish. Replacing or cancelling a review invalidates consent. Export holds the snapshot until the native operation and verification finish. The host must keep the control alive while `IsExporting` is true. A destination is selected explicitly and the native export never overwrites an existing file.

Native inspection cannot be interrupted midway through the ABI call. Studio serializes these calls and discards cancelled results. Reporter similarly gates snapshot preparation. Filtering and parsing run off the dispatcher, with cancellation checks. The event list virtualizes and recycles rows. Rapid operations cannot queue concurrent native opens.

Hosts can set `FontFamily`, `FontSize`, `SetBrand`, `SetTheme` resource overrides and `ReduceMotion`. The host may omit Reporter entirely and implement review using the public binding. See [desktop integration](docs/DESKTOP.md).

## Snapshot contract

The ZIP contains `manifest.json`, `timeline.txt`, `events.jsonl` and `statistics.json`. The schema is `contextspool.snapshot/1`. The approval digest hashes the exact manifest bytes. Each event contains session, sequence, ordinal, monotonic and Unix timestamps, application labels, kind, level, code and value. Ordinals order retained records across sessions. Monotonic timestamps are session-local.

Counters are cumulative session counters except recovered and corrupt, which describe the opening scan. Snapshot counters reflect a queue barrier and writer sync. Retained event count need not equal persisted count. Rotation and recovery can leave ordinal gaps. Event codes have no built-in meaning.

Native crash capture remains disabled. No layer requires network access, accounts, telemetry or cloud services.
