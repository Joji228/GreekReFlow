#!/bin/bash
# Builds GreekReFlow.app for macOS and zips it.
#   tools/mac/build-app.sh [arm64|x64]      (default: arm64, for Apple silicon Macs)
# Output: dist/mac/<arch>/GreekReFlow.app and dist/mac/GreekReFlow-<version>-mac-<arch>.zip
# Needs the .NET 10 SDK. Run on a Mac to sign the app (ad hoc unless SIGN_IDENTITY names a certificate)
# and give it an icon; elsewhere the app is built but left unsigned.
set -euo pipefail

arch="${1:-arm64}"
case "$arch" in arm64|x64) ;; *) echo "Architecture must be arm64 or x64" >&2; exit 1 ;; esac

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$root/dist/mac"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/GreekReFlow.Mac/GreekReFlow.Mac.csproj" | head -1)"
version="${version%.0}"

# Not a single file: the native libraries (AppKit bridge, Skia) sit next to the program inside the bundle, where
# macOS expects them and codesign signs them, instead of being unpacked to a temporary folder at every start.
rm -rf "$out/publish-$arch"
dotnet publish "$root/src/GreekReFlow.Mac" -c Release -r "osx-$arch" --self-contained true -o "$out/publish-$arch"

app="$out/$arch/GreekReFlow.app"
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R "$out/publish-$arch/." "$app/Contents/MacOS/"
rm -f "$app/Contents/MacOS/"*.pdb
chmod +x "$app/Contents/MacOS/GreekReFlow"
sed "s/@VERSION@/$version/g" "$root/tools/mac/Info.plist" > "$app/Contents/Info.plist"
cp "$root/LICENSE" "$app/Contents/Resources/LICENSE.txt"

# The icon, drawn from docs/logo.svg by Quick Look (macOS only).
if command -v qlmanage >/dev/null && command -v iconutil >/dev/null && command -v sips >/dev/null; then
    work="$(mktemp -d)"
    qlmanage -t -s 1024 -o "$work" "$root/docs/logo.svg" >/dev/null 2>&1 || true
    if [ -f "$work/logo.svg.png" ]; then
        set_dir="$work/GreekReFlow.iconset"
        mkdir -p "$set_dir"
        for size in 16 32 128 256 512; do
            sips -z $size $size "$work/logo.svg.png" --out "$set_dir/icon_${size}x${size}.png" >/dev/null
            sips -z $((size * 2)) $((size * 2)) "$work/logo.svg.png" --out "$set_dir/icon_${size}x${size}@2x.png" >/dev/null
        done
        iconutil -c icns "$set_dir" -o "$app/Contents/Resources/GreekReFlow.icns" || true
    fi
    rm -rf "$work"
fi

if command -v codesign >/dev/null; then
    codesign --force --deep --sign "${SIGN_IDENTITY:--}" "$app"
fi

zip_name="GreekReFlow-$version-mac-$arch.zip"
rm -f "$out/$zip_name"
if command -v ditto >/dev/null; then
    (cd "$out/$arch" && ditto -c -k --keepParent GreekReFlow.app "../$zip_name")
else
    (cd "$out/$arch" && zip -qry "../$zip_name" GreekReFlow.app)
fi
echo "Built $out/$zip_name"
