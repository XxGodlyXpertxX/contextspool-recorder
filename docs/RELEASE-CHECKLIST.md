# v0.1.0 source release checklist

Status: private draft only. Publication requires explicit owner approval.

## Source release

- [x] Apache-2.0 license, attribution and third-party notices retained.
- [x] Source checksums, translation references and canonical links reviewed.
- [x] Approve the v0.1.0 source commit, notes and source archive contents.
- [x] Verify GitHub account mapping and active branch and tag rules for the private prerelease.
- [x] Confirm only source archives and checksums are attached.
- [ ] Authorize public visibility for the existing source-only prerelease.
- [ ] After public activation, enable private vulnerability reporting in
  Settings â†’ Security and quality â†’ Advanced Security. Verify the reporting
  form under Security from a non-maintainer account. Avoid personal contact data.

## Binary distribution

- [ ] Complete independent security review and protected clean Windows 11 x64
  runtime qualification, including installation, repair, upgrade, rollback and
  uninstall. Windows Server results do not substitute for Windows 11.
- [ ] Resolve outstanding vendor review and clean-machine dependency-install
  qualification. Record actual results and artifact hashes.
- [ ] Decide signing and distribution separately. The frozen MSI and other
  binaries remain private and unqualified for distribution.

## Limits

Reports are unencrypted and can contain sensitive labels and values. Payload
hashes establish consistency with the supplied manifest and cannot authenticate
the sender. Source build evidence does not qualify the frozen MSI.
