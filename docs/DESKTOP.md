# Desktop integration

The Windows desktop projects use WPF. Studio opens bundles read-only. Reporter can be embedded in a host through `ReporterControl`. The Demo project supplies a synthetic host and the CustomHost project demonstrates use of the recorder without Reporter.

Transfer an immutable snapshot to `ReporterControl.SetSnapshotAsync` on the UI dispatcher. The control owns the snapshot after accepting it. Keep the recorder storage available until review and export finish, and keep the control alive while `IsExporting` is true. Replacing or cancelling a review invalidates consent.

The controls share theme resources, severity labels, a virtualized event browser and the approved brand mark. See [UI architecture](../UI_ARCHITECTURE.md) and the [build guide](BUILD.md).
