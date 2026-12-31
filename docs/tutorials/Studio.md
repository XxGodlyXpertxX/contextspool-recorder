# Inspect a report in Studio

Build the source using the [installation guide](../INSTALLATION.md). Run the setup with -OpenSample to launch Studio with the included synthetic bundle, or choose Open bundle and select docs/tutorials/sample-synthetic.zip in the source installation. The sample application version is independent of the ContextSpool release version.

See the [recording-to-inspection demonstration](images/contextspool-workflow.gif) for the example workflow.

In the file picker, browse to the source installation’s `docs/tutorials` directory and select `sample-synthetic.zip`. Use the full path if entering it manually.

![Studio overview with five numbered callouts](images/studio-overview-dark-annotated.png)

1. Check the offline status and open a local bundle.
2. Collapse the session navigation pane; select a session in the list.
3. Review retained events and severity totals.
4. Select an interval in the density timeline to explore its events.
5. Review report metadata and integrity status.

## Explore events

![Studio event explorer with numbered callouts](images/studio-events-dark-annotated.png)

1. Search and filter by level or kind.
2. Read the timeline and severity legend.
3. Move to the previous, next or latest failure, or show nearby context.
4. Select a row to inspect its fields.
5. Use the inspector's Details and Raw JSON tabs or copy the event.

Severity labels accompany colors. Trace and Info describe routine activity, Warn indicates a caution, and Error and Fatal indicate failures of increasing severity. The application defines the meaning of each numeric code. An optional local dictionary can supply those meanings. Values remain exact integers.

## Inspect bundle details

![Report details with numbered callouts](images/studio-report-details-dark-annotated.png)

1. Read the payload verification result.
2. Review filenames, sizes and SHA-256 hashes.
3. Review the report information and declared data disclosure.
4. Switch between manifest, events, timeline and statistics.
5. Inspect raw text, search it or copy the visible or original content.

Matching hashes establish consistency with the supplied manifest. They do not establish sender identity. Manifest declarations are supplied by the report producer. Recording counters describe the snapshot recorder and are not filtered by the selected session. Retained events may be fewer than accepted events after rotation or loss.

Original captures remain in [the screenshot directory](../screenshots/dark/).
