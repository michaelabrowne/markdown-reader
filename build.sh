#!/bin/bash
# Builds dist/Markdown Reader.app from web/index.html and mac/*.swift.
set -euo pipefail
cd "$(dirname "$0")"

NAME="Markdown Reader"
APP="dist/$NAME.app"
RES="$APP/Contents/Resources"

[ -d node_modules ] || npm install --no-audit --no-fund

rm -rf build "$APP"
mkdir -p build "$APP/Contents/MacOS" "$RES/web/lib" "$RES/web/fonts"

# Page, with CDN libraries and Google Fonts swapped for bundled copies so it works offline.
cp node_modules/marked/marked.min.js node_modules/dompurify/dist/purify.min.js \
   node_modules/@highlightjs/cdn-assets/highlight.min.js node_modules/mermaid/dist/mermaid.min.js "$RES/web/lib/"
for f in spectral/files/spectral-latin-{400-normal,400-italic,500-normal,700-normal} \
         inter/files/inter-latin-{400,500,600}-normal; do
  cp "node_modules/@fontsource/$f.woff2" "$RES/web/fonts/"
done
cp mac/fonts.css "$RES/web/fonts.css"
python3 -I tools/embed-guide.py .   # web/guide.md becomes the page's built-in guide
python3 -I - web/index.html "$RES/web/index.html" <<'PY'
import re, sys
s = open(sys.argv[1]).read()
s = re.sub(r'<link rel="preconnect"[^>]*>\n?', '', s)
s = re.sub(r'<link href="https://fonts\.googleapis\.com[^>]*>', '<link rel="stylesheet" href="fonts.css">', s)
s = re.sub(r'https://cdnjs\.cloudflare\.com/ajax/libs/[^/]+/[^/]+/([\w.-]+\.js)', r'lib/\1', s)
assert 'cdnjs' not in s and 'googleapis' not in s, 'a remote URL is left in the page'
open(sys.argv[2], 'w').write(s)
PY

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
