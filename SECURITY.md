# Security policy

Report suspected vulnerabilities through GitHub’s private vulnerability reporting form when it is available under Security → Report a vulnerability. Do not include vulnerability details in public issues. If the form is unavailable, ask the maintainer for a private contact route without posting the details.

Before public release, the owner must enable and verify private vulnerability reporting on the public repository or provide another verified private contact route. GitHub’s private reporting form is a feature for public repositories.

Include the affected version or commit, impact, safe reproduction steps and synthetic inputs. Avoid real diagnostic reports, credentials and personal data. Allow time for investigation before public disclosure.

## Trust boundaries

ContextSpool handles local files and untrusted diagnostic bundles. Reports are unencrypted and may contain sensitive application labels, codes and values. Review snapshots before export and protect both recording directories and exported bundles.

Payload hashes establish consistency with a supplied manifest. They do not authenticate the sender. Only open bundles from an appropriate trust context. An application using the C ABI must supply valid, aligned pointers and obey handle lifetimes.

The MSI authoring uses standard Windows Installer operations. Same-user filesystem redirection, name collisions and interrupted operations require independent review and protected runtime qualification before binary distribution. No security guarantee is made for those unverified cases.

## Public-release reporting checklist

The repository remains private. GitHub makes private vulnerability reporting
available for public repositories. After separately approved visibility changes,
the owner should enable it in Settings → Security and quality → Advanced
Security, then verify the Security → Report a vulnerability route from a
researcher account. Do not put personal contact details in this policy.
See https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/configure-vulnerability-reporting/configure-for-a-repository
