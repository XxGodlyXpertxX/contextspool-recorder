# Contributing

Discuss substantial changes before implementation. Keep changes focused and preserve the versioned C ABI, bounded storage, exact integer values and explicit snapshot approval.

Use the [build guide](docs/BUILD.md) on Windows x64. Run formatting, Clippy, Rust tests and the interop and desktop checks appropriate to your change. Use synthetic data in tests and screenshots. State the commands and results in your review, including checks you could not run.

Changes to storage, parsing, exports or installer behavior need targeted regression tests and a security review. Installer runtime tests belong on an authorized disposable, protected Windows machine. Never run destructive tests against real user data.

Do not include private reports, credentials, proprietary material or generated binaries in contributions. By submitting a contribution, you agree it may be distributed under the project's approved license. See [SECURITY](SECURITY.md) for sensitive issues.

Publication changes follow the [owner-controlled release process](docs/PUBLICATION.md). Development checkouts must never push directly to the publication branch or publish a release.
