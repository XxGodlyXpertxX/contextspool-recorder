# Source security review

## Scope

Review of the proposed source package, including storage and export boundaries, bundle parsing, the native ABI, desktop consent and MSI authoring. This is a focused source review, not a formal audit or a new runtime qualification. Dependencies and compiled artifacts require separate verification.

## Observations

- `src/secure.rs` rejects nonlocal paths and reparse points in storage ancestors, opens directories through anchored no-follow handles, and checks Windows ACLs and file link counts. The trust model excludes a malicious process running as the same user or an administrator.
- `src/snapshot.rs` binds approval to a manifest digest. Export creates a new temporary file under the anchored parent, syncs it, links it to a new destination and removes the temporary name. Hard-link support is required. Failure can leave a destination if cleanup fails, so inspect the result before retrying.
- `src/inspect.rs` restricts archive entries to the expected names, rejects duplicates and encrypted or compressed entries, limits sizes and checks manifest hashes. A valid hash does not authenticate the sender. Large inputs still consume memory.
- `src/ffi.rs` catches Rust unwinds at the ABI boundary and checks lengths and nulls. Native callers remain responsible for valid pointers, alignment and exclusive handle disposal. Invalid non-null pointers can cause undefined behavior.
- `desktop/ContextSpool.Reporter/ReporterControl.cs` gates export on an exact snapshot, a local destination and explicit consent. Labels and values can reveal sensitive data. `StudioPreferences.cs` stores layout preferences locally.
- `installer/msi/package.wxs` and `generate-payload.py` use standard MSI components and avoid custom executable actions. MSI maintenance may affect files at authored names. Same-user redirection, races, interruption and legacy migration remain unverified on protected Windows 11.

The PowerShell process invocation in `src/secure.rs` is confined to a Windows-only unit test that creates a synthetic junction. The reviewed production paths do not contain that invocation. Build and test scripts may invoke compilers and local tools.

## Release gates

Obtain independent review of the installer and native boundaries. Complete protected Windows 11 x64 qualification before distributing binaries. Resolve the outstanding vendor adjudication for the unchanged Studio assembly. Review dependencies and release provenance for each new build. Do not interpret a clean scanner result as an assurance of safety.
