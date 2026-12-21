# Security policy

Hardware Buddy runs with administrator rights, reads hardware through the PawnIO driver, can start at sign-in through an elevated scheduled task and can serve sensor readings over a web server. Please report anything that could let someone else run code with its rights, read data or change hardware settings through it privately, not in a public issue.

## Updates

The app installs an update only when the zip file carries a valid ECDSA P-256 signature over its file name and SHA-256 hash. The private key is the secret `UPDATE_SIGNING_KEY` of the environment `update-signing`, which only builds of `master` can use; the public key is `update-signing-key.pub`, built into the app. An unsigned or changed zip, or a signed zip under another version or architecture, is refused. Every `master` build is signed, so a signature proves that a zip was built from `master`, not that it was released; the app tells pre-releases by the `-pre` in the signed version, not by the flag on GitHub. A release whose signature does not match stops updates until it is removed. If the key is lost or exposed, a new pair replaces it and installed copies are updated by hand once.

## Reporting

Use GitHub's private vulnerability reporting: on this repository, **Security**, then **Report a vulnerability**. Please include the version, the Windows version and the steps to reproduce.

A problem that also exists in LibreHardwareMonitor is worth reporting to [LibreHardwareMonitor/LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) as well.

## Supported versions

Only the latest release gets fixes.
