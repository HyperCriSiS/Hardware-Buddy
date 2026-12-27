#!/usr/bin/env bash
# Zips the three app builds of this run as release assets and signs each zip for the self-update of installed
# copies. The signed text is the file name and the SHA-256 hash of the zip, as AppUpdater.IsSigned checks it.
set -euo pipefail

mkdir -p artifacts release
version=""
for arch in x64 x86 arm64; do
  gh run download "$GITHUB_RUN_ID" --repo "$GITHUB_REPOSITORY" -n "LibreHardwareMonitor.Avalonia (win-$arch)" -D "artifacts/$arch"
  v=$(jq -r '.libraries | keys[] | select(startswith("LibreHardwareMonitor.Avalonia/")) | split("/")[1]' "artifacts/$arch/LibreHardwareMonitor.Avalonia.deps.json")
  [ -z "$version" ] || [ "$version" = "$v" ] || { echo "The builds disagree on the version."; exit 1; }
  version=$v
done
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-pre[0-9]+)?$ ]] || { echo "Unexpected version $version."; exit 1; }

key=$(mktemp)
trap 'rm -f "$key"' EXIT
printf '%s\n' "$UPDATE_SIGNING_KEY" > "$key"
for arch in x64 x86 arm64; do
  name="LibreHardwareMonitor-$version-win-$arch.zip"
  (cd "artifacts/$arch" && zip -qrX "../../release/$name" .)
  printf '%s %s' "$name" "$(sha256sum "release/$name" | cut -d' ' -f1)" > message
  openssl dgst -sha256 -sign "$key" -out signature message
  # A secret that does not match the public key in the app fails here instead of at every installed copy.
  openssl dgst -sha256 -verify update-signing-key.pub -signature signature message > /dev/null
  base64 -w0 signature > "release/$name.sig"
done
echo "Signed the zips of $version."
