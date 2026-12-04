#!/bin/bash
# Builds dist/Markdown Reader.app from web/index.html and mac/*.swift.
set -euo pipefail
cd "$(dirname "$0")"

NAME="Markdown Reader"
APP="dist/$NAME.app"
RES="$APP/Contents/Resources"

[ -d node_modules ] || npm install --no-audit --no-fund

rm -rf build "$APP"
mkdir -p build "$APP/Contents/MacOS"

# Page, libraries and fonts
python3 -I tools/bundle-web.py . "$RES/web"

# Icon
swiftc -O mac/make-icon.swift -o build/make-icon
build/make-icon build/icon-1024.png
mkdir -p build/AppIcon.iconset
for s in 16 32 128 256 512; do
  sips -z $s $s build/icon-1024.png --out build/AppIcon.iconset/icon_${s}x${s}.png >/dev/null
  sips -z $((s*2)) $((s*2)) build/icon-1024.png --out build/AppIcon.iconset/icon_${s}x${s}@2x.png >/dev/null
done
iconutil -c icns build/AppIcon.iconset -o "$RES/AppIcon.icns"

# App
cp mac/Info.plist "$APP/Contents/Info.plist"
swiftc -O -swift-version 5 -target "$(uname -m)-apple-macos13.0" mac/main.swift -o "$APP/Contents/MacOS/MarkdownReader"
codesign --force --deep --sign - "$APP" >/dev/null
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f "$APP"

echo "Built $APP"
