# Publication and release controls

This repository holds a reviewed source snapshot. Development takes place separately. The owner, XxGodlyXpertxX (GitHub account ID 286576989), controls publication updates. GodlyXpert is the project display name.

## Required review

1. Prepare changes in the development repository. Export only reviewed source files, required notices, documentation and approved synthetic assets. Exclude Git history, private reports, credentials, generated binaries and machine-specific data.
2. Review the complete diff and provenance. Refresh SOURCE-SHA256SUMS.txt after changes. Verify translation source blob IDs with `git hash-object README.md`.
3. Run `python scripts/Test-PublicationSnapshot.py --offline` and the relevant source tests. Record actual results and unresolved qualification limits.
4. The owner reviews the exact candidate tree, commit message, author and committer. Only the owner may authorize an update. Use the ownerâ€™s authenticated GitHub account and verify both GitHub account mappings afterward.
5. For an approved update, the owner temporarily changes the applicable ruleset, performs the reviewed update, restores the ruleset, and verifies its active state with no bypass actors. Record the approved commit and evidence privately.
6. Run `python scripts/Test-PublicationSnapshot.py --online --expected-commit <full-sha>` from a clean checkout after protections are restored. Stop on any failure. Verify the approved release and its target against the pinned release policy.

## Publication boundary

The branches and tags are locked by repository rulesets. Actions are disabled. There is no automatic release or publishing workflow. No agent should receive an owner credential or permission to change repository settings. Give development agents read-only access to this repository, or no access. A user with repository administration rights can change rulesets or visibility; GitHub cannot use a branch ruleset to prevent an administrator from doing so. Keep the owner's administrative session separate from development automation.

Changing visibility, publishing a release, creating a version tag or distributing binaries requires separate explicit owner approval. The frozen MSI and other binaries remain unqualified for distribution. A source snapshot does not establish independent clean-machine or security qualification. The verification script is read-only and cannot grant approval or publish anything.

## Provenance

The initial tree was exported from reviewed development revision `77569150dae9635899453d23a4989f32d33275c0`. Its development history is retained separately. Original source and third-party licenses, notices and attribution remain in the tree. The initial publication commit records the owner's authorization of this snapshot and does not recreate historical authorship.

## Access separation

The owner is the only current repository collaborator. Development agents
should work in the separate development repository and have no administrative
or write access here. A shared owner-authenticated CLI session cannot be
restricted by these repository rules. The owner must isolate that session
from development agents. Do not create or revoke credentials as part of
routine preparation.

See the source-release checklist for the remaining owner decisions and the
private vulnerability reporting activation check.

## Release and visibility verification

The private v0.1.0 source-only prerelease is pinned in
publication-release-policy.json. Its tag, source commit, notes and uploaded
archive hashes must remain unchanged. The publication guard checks the current
main commit separately from the immutable release commit. Additional releases,
assets, drafts, changed notes or visibility changes fail verification.

Run the online check with the independently reviewed full main commit:

    python scripts/Test-PublicationSnapshot.py --online --expected-commit <full-sha>

The default requires private visibility. Public verification additionally
requires an owner-approved, out-of-repository record and its SHA-256 supplied
through a trusted channel. Create that record only after explicit owner
approval for the exact public transition. Pass it with --expected-visibility
public, --approval-record and --approval-sha256. The record binds the owner,
repository, release, tag, release commit, current publication commit and policy
hash, and includes a UTC expiry. Keep the record and its digest in the private
owner evidence store. Do not commit them or treat a self-generated digest as
proof of approval. The guard verifies the record against the supplied trusted
digest. It cannot authenticate the operator who supplies that digest.

The record JSON contains decision (approve-public-source-prerelease),
owner_id, repository_id, release_id, tag, release_commit, publication_commit,
policy_sha256, visibility (public), and expires_utc (an ISO 8601 timestamp
with timezone). The policy hash is the SHA-256 of the exact policy file bytes.

GitHub collaborator, deploy-key and invitation checks cover repository access.
They cannot establish whether an owner credential is available to a local
development agent. The owner must keep administrative sessions outside agent
environments and confirm that separation before making the repository public.
No guard can prevent an administrator from changing repository settings.

After separately approved public activation, enable private vulnerability
reporting in Settings → Security and quality → Advanced Security and verify
the reporting route from a signed-out or non-maintainer perspective. GitHub
makes the form available for public repositories. Keep older repositories
private and binary distribution unqualified.
