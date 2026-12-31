# Troubleshooting

- If a bundle cannot be opened, verify that it is a local ZIP produced by a compatible SDK and that its payload hashes match its manifest. Keep the original for investigation.
- If no events appear, check the selected session, search and level or kind filters. Reset filters to view all retained events.
- If counts differ, compare retained events with recorder counters and check rotation, drops and rejected submissions.
- If export is unavailable, choose a new local destination and confirm review of the current snapshot.
- If the SDK cannot load its native library, verify the Windows x64 architecture and that the matching DLL is deployed with the application.
- If installation or repair fails, use a new private local destination and inspect the installer error. Preserve existing user data.

See [Security](../../SECURITY.md) for private vulnerability reporting and [distribution](../BUILD.md) for verification.
