#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
rid="${1:-osx-arm64}"
case "$rid" in osx-arm64) triple=arm64-apple-macos14.0;; osx-x64) triple=x86_64-apple-macos14.0;; *) echo 'Expected osx-arm64 or osx-x64' >&2;exit 1;; esac
root="$PWD/dist/$rid"
app="$root/Desktop Privacy.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
dotnet publish DesktopPrivacy.Mac.csproj -c Release -r "$rid" --self-contained true -o "$app/Contents/MacOS"
xcrun swiftc native/DeviceAuth.swift -target "$triple" -o "$app/Contents/MacOS/DeviceAuth" -framework LocalAuthentication
cp Info.plist "$app/Contents/Info.plist"
cp README.md "$root/README.md"
chmod +x "$app/Contents/MacOS/DesktopPrivacy" "$app/Contents/MacOS/DeviceAuth"
plutil -lint "$app/Contents/Info.plist"
# Ad-hoc integrity signature only; no Developer ID or notarization is claimed.
codesign --force --deep --sign - "$app"
codesign --verify --deep --strict --verbose=2 "$app"
ditto -c -k --sequesterRsrc --keepParent "$app" "$root/DesktopPrivacy-mac-$rid-beta.zip"
shasum -a 256 "$root/DesktopPrivacy-mac-$rid-beta.zip" > "$root/SHA256SUMS.txt"
