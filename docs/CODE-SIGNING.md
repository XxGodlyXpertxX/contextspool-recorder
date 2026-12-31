# Code signing

SignPath Foundation offers a free program for eligible open-source projects. Eligibility and approval are separate from source publication. Review the current [terms](https://signpath.org/terms), [program information](https://signpath.org/) and [project documentation](https://docs.signpath.io/projects) before applying.

## Application preparation

Prepare the public repository and project home, an OSI-approved license covering all project components, evidence of active maintenance and a released version in the form to be signed. Provide a download page and a verifiable build pipeline tied to source. Identify maintainers and confirm repository ownership. SignPath may assess project reputation for executable applications.

Document dependency provenance, build inputs and checksums. Restrict signing to project-owned artifacts and handle third-party binaries according to the program terms. Configure multifactor authentication for GitHub and SignPath. Establish trusted authors, reviewers and signing approvers.

Configure file metadata restrictions for project name and consistent product versions. Confirm the current policy for bundled upstream runtimes and libraries before submitting an MSI for signing.

## Proposed signing policy

Require review of external changes and approval of each signing request by a trusted project member. Limit signing to reviewed release builds from protected source revisions. Preserve source, build logs, hashes and signature verification results. Publish the approved policy and privacy information on the project site.

After approval, use the required attribution “Free code signing provided by SignPath.io, certificate by SignPath Foundation” in the designated project materials. Do not claim approval or signing before it is granted.

The current candidate is unsigned. Source publication alone may not satisfy the released-in-form requirement. Seek confirmation from SignPath after the owner approves the source release and binary qualification is complete. No application has been submitted.
