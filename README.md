# Markdown Reader

A Mac app for reading and editing markdown files, with a clean black-on-white page.

- Open `.md` files from Finder (Open With, or drag onto the Dock icon), with ⌘O, or from the file list of the current folder.
- Three views: Read (⌘1), Split (⌘2) and Edit (⌘3). Edits save straight to the file, the way TextEdit does. File > Revert To Saved goes back.
- Tables, GitHub callouts, code highlighting, task lists, front matter, Mermaid diagrams, and box-drawing diagrams that stay aligned.
- An outline of the headings beside the page, which follows you as you scroll.
- If another app changes the file, the page reloads.
- A built-in markdown guide with editor tips: Help > Markdown Reader Guide, or the **?** button in the toolbar.

Everything is bundled, so the app works offline.

## Requirements

- macOS 13 (Ventura) or later, on Apple silicon or Intel.
- To build: Xcode or the Xcode command-line tools (for `swiftc`, `codesign` and `iconutil`), Node.js with npm, and Python 3.

Install the command-line tools if you don't have Xcode:

```sh
xcode-select --install
```

Node.js comes from [nodejs.org](https://nodejs.org) or `brew install node`.

## Build

```sh
git clone https://github.com/michaelabrowne/markdown-reader.git
cd markdown-reader
./build.sh
```

The first build runs `npm install` to fetch the libraries the app bundles. The app is written to `dist/Markdown Reader.app`.

## Install

Copy the app into Applications:

```sh
ditto "dist/Markdown Reader.app" "/Applications/Markdown Reader.app"
```

Run that again after each rebuild.

The app is signed ad hoc (not with a developer certificate), so a copy built on one Mac and opened on another is blocked by Gatekeeper the first time. Right-click the app, choose Open, and confirm. An app you build yourself on the same Mac opens normally.

To open every `.md` file with it: in Finder, select a `.md` file, choose File > Get Info, set **Open with** to Markdown Reader, and click **Change All**.

## How it is put together

| Path | What it is |
|---|---|
| `web/index.html` | The page: rendering, editor, toolbar, outline. It also works on its own in a browser, using CDN copies of its libraries. |
| `web/guide.md` | The built-in guide. `tools/embed-guide.py` copies it into the page at build time. |
| `mac/main.swift` | The app: an AppKit document app that shows the page in a WKWebView and handles opening, saving, tabs, menus and file changes. |
| `mac/Info.plist` | App details and the markdown file types it opens. |
| `mac/make-icon.swift` | Draws the app icon. |
| `mac/fonts.css` | Points the page at the bundled fonts. |
| `build.sh` | Builds the app: bundles the libraries and fonts, swaps the page's CDN links for the bundled copies, draws the icon, compiles and signs. |

To change the guide, edit `web/guide.md` and rebuild. To try the page in a browser, open `web/index.html` directly or serve the folder:

```sh
python3 -m http.server --directory web 8000
```

## Libraries

[marked](https://marked.js.org) for markdown, [DOMPurify](https://github.com/cure53/DOMPurify) to keep HTML in documents safe, [highlight.js](https://highlightjs.org) for code, [Mermaid](https://mermaid.js.org) for diagrams, and the Spectral and Inter fonts from [Fontsource](https://fontsource.org).
