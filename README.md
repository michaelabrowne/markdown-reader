# Markdown Reader

A Mac and Windows app for reading and editing markdown files, with a clean black-on-white page.

**Reading**

- Tables, GitHub callouts, code highlighting, task lists, front matter, footnotes, maths (KaTeX), Mermaid diagrams, and box-drawing diagrams that stay aligned.
- Light, dark or automatic appearance.
- Reading preferences (**Aa**): serif, sans or fixed-width text, its size, line spacing, page width, and whether long code lines wrap.
- An outline of the headings beside the page, which follows you as you scroll.
- Find (⌘F) with every match marked and counted.
- Zen mode (⇧⌘F): the page and nothing else.
- Keyboard reading keys: `j` `k` `d` `u` `gg` `G` `[` `]` `/`.
- Click a picture to see it large. Right-click selected text to search for it or ask an assistant about it.
- Each document opens where you stopped reading.
- Present a document as slides, cut at its dividing lines.

**Editing**

- Three views: Read (⌘1), Split (⌘2) and Edit (⌘3). Edits save straight to the file, the way TextEdit does. File > Revert To Saved goes back.
- The source is coloured as you type, with optional line numbers.
- Formatting buttons and shortcuts (⌘B, ⌘I, ⇧⌘X, ⌘K) that come off again when pressed twice; lists that carry on by themselves.
- The editor and the page stay at the same line when you change view, and in Split the page follows the editor.

**Opening**

- Open `.md` files from Finder (Open With, or drag onto the Dock icon), with ⌘O, or from the file list of the current folder.
- **Open…** (⇧⌘O): recent files with how far you read, pinned folders, Claude Code plans (`~/.claude/plans`), a web address (GitHub, Gist, GitLab and Bitbucket links work as they are), or pasted markdown (⇧⌘V), including text with `\n` written out.
- Several files can be open at once: as tabs of one window on the Mac, as separate windows on Windows (Window menu, Ctrl+Tab). The files open when you quit come back the next time.
- With nothing to reopen, the app starts with an empty window and a start page, not a file chooser.
- If another app changes the file, the page reloads.

**Copying and exporting**

- Copy as rich text (⇧⌘C) for Word, Pages, Mail, Google Docs and Notion; as markdown; or as HTML.
- Export as PDF, a Word document (RTF), a self-contained web page, or markdown. Print with ⌘P.

A built-in markdown guide covers all of it: Help > Markdown Reader Guide, or the **?** button in the toolbar.

Everything is bundled, so the app works offline.

New to markdown? [**Learn Markdown**](https://michaelabrowne.github.io/markdown-reader/course/) is a free interactive course: short lessons with examples, and exercises that check your work as you type.

## Requirements

- macOS 13 (Ventura) or later, on Apple silicon or Intel.
- To build the Mac app: Xcode or the Xcode command-line tools (for `swiftc`, `codesign` and `iconutil`), Node.js with npm, and Python 3.

Install the command-line tools if you don't have Xcode:

```sh
xcode-select --install
```

Node.js comes from [nodejs.org](https://nodejs.org) or `brew install node`.

## Build the Mac app

```sh
git clone https://github.com/michaelabrowne/markdown-reader.git
cd markdown-reader
./build.sh
```

The first build runs `npm install` to fetch the libraries the app bundles. The app is written to `dist/Markdown Reader.app`.

## Install on a Mac

Copy the app into Applications:

```sh
ditto "dist/Markdown Reader.app" "/Applications/Markdown Reader.app"
```

Run that again after each rebuild.

Every push to `main` is also built on GitHub: open the [Mac build](https://github.com/michaelabrowne/markdown-reader/actions/workflows/mac.yml) runs, choose the latest, and download **MarkdownReader-mac** under Artifacts.

The app is signed ad hoc (not with a developer certificate), so a copy built on one Mac and opened on another is blocked by Gatekeeper the first time. Right-click the app, choose Open, and confirm. An app you build yourself on the same Mac opens normally.

To open every `.md` file with it: in Finder, select a `.md` file, choose File > Get Info, set **Open with** to Markdown Reader, and click **Change All**.

## Windows

The Windows app shows the same page in Microsoft's WebView2, which comes with Windows 10 and 11. It runs on .NET Framework 4.8, also part of Windows, so there is nothing else to install.

### Download

Every push to `main` is built on GitHub: open the [Windows build](https://github.com/michaelabrowne/markdown-reader/actions/workflows/windows.yml) runs, choose the latest, and download **MarkdownReader-windows** under Artifacts. It holds:

- `MarkdownReader-setup.exe`: installs for your account only (no administrator rights needed), adds a Start menu entry, and puts Markdown Reader in **Open with** for `.md` files.
- `MarkdownReader-windows.zip`: the app as a folder, to run without installing.

Pushing a tag such as `v1.0.0` also attaches both files to a GitHub release.

The app isn't signed with a code-signing certificate, so Windows SmartScreen warns the first time it runs. Choose **More info**, then **Run anyway**.

To open every `.md` file with it: right-click a `.md` file, choose **Open with > Choose another app**, pick Markdown Reader, and tick **Always**.

### Build on Windows

Needs [Node.js](https://nodejs.org), [Python 3](https://www.python.org) and the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later). [Inno Setup 6](https://jrsoftware.org/isinfo.php) is optional and makes the installer.

```powershell
git clone https://github.com/michaelabrowne/markdown-reader.git
cd markdown-reader
powershell -ExecutionPolicy Bypass -File win\build.ps1
```

The app is written to `dist\windows\Markdown Reader`, with a zip and (with Inno Setup) the installer beside it.

## How it is put together

| Path | What it is |
|---|---|
| `web/index.html` | The page: rendering, editor, toolbar, outline, find, copying and exporting. It also works on its own in a browser, using CDN copies of its libraries. |
| `web/guide.md` | The built-in guide. `tools/embed-guide.py` copies it into the page at build time. |
| `mac/main.swift` | The Mac app: an AppKit document app that shows the page in a WKWebView and handles opening, saving, tabs, menus and file changes. |
| `mac/Info.plist` | App details and the markdown file types it opens. |
| `mac/make-icon.swift` | Draws the app icon. |
| `web/fonts.css` | Points the bundled page at the bundled fonts. |
| `tools/bundle-web.py` | Copies the page, libraries and fonts into an app, swapping the page's CDN links for the bundled copies. Both builds use it. |
| `build.sh` | Builds the Mac app: bundles the page, draws the icon, compiles and signs. |
| `win/Program.cs`, `win/DocumentForm.cs` | The Windows app: a WinForms window per file, showing the page in WebView2. |
| `win/build.ps1` | Builds the Windows app, zip and installer. |
| `win/installer.iss` | The Inno Setup installer. |
| `win/selftest/` | A document the GitHub build opens in the finished Windows app, to check the page draws tables, images and diagrams. |
| `.github/workflows/windows.yml` | Builds and tests the Windows app on GitHub. |
| `.github/workflows/mac.yml` | Builds the Mac app on GitHub. |
| `course/index.html` | The Learn Markdown course, published with GitHub Pages. |

To change the guide, edit `web/guide.md` and rebuild. To try the page in a browser, open `web/index.html` directly or serve the folder:

```sh
python3 -m http.server --directory web 8000
```

## Libraries

[marked](https://marked.js.org) for markdown, [DOMPurify](https://github.com/cure53/DOMPurify) to keep HTML in documents safe, [highlight.js](https://highlightjs.org) for code, [Mermaid](https://mermaid.js.org) for diagrams, [KaTeX](https://katex.org) for maths, and the Spectral and Inter fonts from [Fontsource](https://fontsource.org).
