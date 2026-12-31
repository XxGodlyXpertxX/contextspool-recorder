# Understanding diagnostic events

Each event carries a session identifier, sequence, ordinal, timestamps, application labels, kind, severity, numeric code and signed integer value. Codes have application-specific meanings. Use the application's documented dictionary when available, and retain the numeric code when sharing findings.

Severity colors are reinforced by text labels. Trace and Info indicate routine activity, Warn a caution, Error a failure and Fatal a critical failure. A breadcrumb records context around an event.

The report includes retained events across sessions. A session selection narrows the visible events. Recorder counters describe the recorder's lifetime at the snapshot barrier, so they need not equal the retained or selected count. Accepted events can be overwritten by rotation. Dropped and rejected counts describe different outcomes. See [Studio](Studio.md) for inspection and [Reporter](Reporter.md) for consent.

Hashes verify consistency of payloads against the manifest. They provide no proof of who created the report.
