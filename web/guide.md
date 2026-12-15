---
title: Markdown guide
covers: writing markdown, and the Markdown Reader editor
---
# Markdown guide

Markdown is plain text with a few marks that say how it should look: `#` for a heading, `**` for bold, `-` for a list. The file stays readable as text, and a reader like this one turns it into a formatted page.

This guide is itself markdown. Press **Split** to see the source beside the result, and try changing it: the **?** button in the toolbar always brings back a fresh copy.

> [!TIP]
> The quickest way to learn is the toolbar in Edit and Split view: select some text, press a button, and watch what it types.

## Quick reference

| You type | You get |
|---|---|
| `# Title` | A top-level heading |
| `## Section` | A section heading (down to `######`) |
| `**bold**` | **bold** |
| `*italic*` | *italic* |
| `~~struck~~` | ~~struck~~ |
| `` `code` `` | `code` |
| `[text](https://example.com)` | [text](https://example.com) |
| `![alt text](picture.png)` | An image |
| `- item` | A bulleted list |
| `1. item` | A numbered list |
| `- [ ] task` | A checkbox |
| `> quote` | A quotation |
| `---` | A dividing line |

## Text

**Paragraphs** are separated by a blank line. Lines next to each other join into one paragraph, so you can break long lines in the source wherever you like.

To force a **line break** inside a paragraph, end the line with a backslash `\` or with two spaces.\
Like this.

**Emphasis:**

```markdown
*italic* or _italic_
**bold** or __bold__
***bold italic***
~~strikethrough~~
`inline code`
```

To show a character markdown would otherwise act on, put a backslash before it: `\*not italic\*` gives \*not italic\*.

## Headings

```markdown
# Document title
## Section
### Subsection
#### Smaller still
```

Use one `#` heading for the title and `##` for sections. Headings down to `####` appear in the **On this page** outline on the right, and each gets an anchor you can link to (see [Links](#links-and-images)).

## Lists

```markdown
- Bullets start with -, * or +
- Keep going on the next line
  - Indent two spaces to nest
  - Like this

1. Numbered lists start with a number and a full stop
2. The numbers you type don't have to be in order
3. Markdown counts them for you

- [x] A finished task
- [ ] A task still to do
```

- Bullets start with -, * or +
  - Indent two spaces to nest
1. Numbered lists start with a number and a full stop
2. Markdown counts them for you
- [x] A finished task
- [ ] A task still to do

Put a blank line before a list when it follows a paragraph, or some readers will treat it as part of the paragraph.

## Links and images

```markdown
[Inline link](https://commonmark.org)
<https://commonmark.org>               a bare address in angle brackets
[A file next to this one](setup.md)    opens that file
[A section of this page](#tables)      jumps to the heading
[Reference link][spec]

[spec]: https://spec.commonmark.org
```

Plain addresses like https://commonmark.org become links on their own.

**Section links** use the heading's text in lower case, with spaces turned into hyphens and punctuation dropped: `## Editor tips` becomes `#editor-tips`.

**Images** use the same form with `!` in front:

```markdown
![A diagram of the player](img/player.png)
```

Paths are relative to the markdown file, so keep pictures in a folder beside it. In the Mac and Windows apps they appear as soon as the file is open; in the browser version, use **Open folder** so the pictures come along.

## Quotes and callouts

```markdown
> A quotation. It can run over several lines
> and contain **formatting**.
```

> A quotation. It can run over several lines and contain **formatting**.

**Callouts** are quotes that start with a label. There are five:

```markdown
> [!NOTE]
> Background the reader should know.
```

> [!NOTE]
> Background the reader should know.

> [!TIP]
> A better way to do something.

> [!IMPORTANT]
> Something the reader must not miss.

> [!WARNING]
> Something that could go wrong.

> [!CAUTION]
> Something that will cause harm if ignored.

## Code

Inline code goes between single backticks: `npm install`. If the code itself has a backtick, use two: ``` `` a ` b `` ```.

**Code blocks** go between lines of three backticks. Name the language after the opening backticks to get colour highlighting:

````markdown
```python
def greet(name):
    return f"Hello, {name}"
```
````

```python
def greet(name):
    return f"Hello, {name}"
```

Common names: `js`, `ts`, `python`, `swift`, `rust`, `go`, `java`, `kotlin`, `sh`, `json`, `yaml`, `html`, `css`, `sql`, `diff`.

Leave the language off (or write `text`) for output, listings and drawings: the block is shown exactly as typed, with no colour. Every code block has a **Copy** button in its top corner.

## Tables

```markdown
| Shortcut | Action        | Notes        |
|:---------|:-------------:|-------------:|
| ⌘B       | Bold          | Left aligned |
| ⌘I       | Italic        | Centred      |
| ⌘K       | Link          | Right        |
```

| Shortcut | Action | Notes |
|:---|:---:|---:|
| ⌘B | Bold | Left aligned |
| ⌘I | Italic | Centred |
| ⌘K | Link | Right |

- The second line is required: it separates the heading row from the rest.
- Colons in that line set alignment: `:---` left, `:---:` centre, `---:` right.
- The columns don't need to line up in the source, though it is easier to read when they do.
- To put a `|` inside a cell, write `\|`.
- Keep cells short. For long text, a list under a heading usually reads better than a table.

The **▦** button in the toolbar inserts a two-column table to start from.

## Diagrams

### Mermaid

A code block named `mermaid` is drawn as a diagram:

````markdown
```mermaid
flowchart LR
  A[Write] --> B{Happy?}
  B -->|Yes| C[Publish]
  B -->|No| A
```
````

```mermaid
flowchart LR
  A[Write] --> B{Happy?}
  B -->|Yes| C[Publish]
  B -->|No| A
```

Mermaid also draws sequence diagrams, timelines, pie charts and more:

```mermaid
sequenceDiagram
  You->>Reader: Open README.md
  Reader->>You: Formatted page
  You->>Reader: Edit in Split view
  Reader-->>You: Live preview
```

The full syntax is at [mermaid.js.org](https://mermaid.js.org/intro/).

### Text drawings

Box-drawing characters in a plain code block make diagrams that also read well as text, in a terminal or on GitHub:

```
┌──────────┐     ┌──────────┐
│  Editor  │ ──▶ │  Reader  │
└──────────┘     └──────────┘
```

Every line of a drawing must be the same number of characters wide, or the right-hand edges won't meet. The editor uses a fixed-width font, so if the edges look ragged in Edit view, they are ragged in the file. Wide drawings stretch past the reading column so they show whole.

## Other things you can use

**Front matter**: lines between `---` at the very top of a file are details about the document, shown in the small box at the top of the page.

```markdown
---
title: Release notes
date: 2026-12-04
---
```

**Dividing line**: `---` on a line of its own, with a blank line above it (directly under text, `---` turns that text into a heading).

**A little HTML** works for things markdown has no mark for:

```markdown
Press <kbd>⌘</kbd> <kbd>S</kbd> to save.
This is <mark>highlighted</mark>.
H<sub>2</sub>O and E = mc<sup>2</sup>

<details>
<summary>Click to show more</summary>

Hidden text, which can use **markdown** too.

</details>
```

Press <kbd>⌘</kbd> <kbd>S</kbd> to save. This is <mark>highlighted</mark>. H<sub>2</sub>O and E = mc<sup>2</sup>.

<details>
<summary>Click to show more</summary>

Hidden text, which can use **markdown** too.

</details>

Scripts, forms and styles in HTML are removed for safety.

## Maths

Formulas are written in LaTeX between dollar signs: one `$` on each side inside a sentence, two for a formula on its own line.

```markdown
The area of a circle is $A = \pi r^2$.

$$
x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}
$$
```

The area of a circle is $A = \pi r^2$.

$$
x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}
$$

`\( ... \)` and `\[ ... \]` work too, which is how chat assistants often write formulas. A price such as $5 is left alone: the dollars only count as maths when there is no space just inside them.

## Footnotes

```markdown
Markdown was first released in 2004.[^1]

[^1]: By John Gruber, with Aaron Swartz.
```

Markdown was first released in 2004.[^1]

[^1]: By John Gruber, with Aaron Swartz.

The notes are numbered in the order they are used and collected at the end of the page, each with a link back to its place.

## Slides

**⋯ > Present as slides** shows the document one section at a time, cut at each dividing line (`---`). The arrow keys and Space move between slides, and Esc leaves. A document with `marp: true` in its front matter opens as slides straight away.

---

## Editor tips

### Views

| View | Shortcut | Use it for |
|---|---|---|
| Read | ⌘1 | Reading, with the outline beside the page |
| Split | ⌘2 | Writing with a live preview; the preview scrolls with the source |
| Edit | ⌘3 | Writing with the whole window |

⌘1 to ⌘3 work in the Mac and Windows apps. Everywhere, ⌘E or ⌘U switches between Read and Edit, and ⌘\ turns Split on and off. The editor and the page stay at the same place when you change view, and in Split the page follows the line you are on.

The source is coloured as you type (headings, emphasis, links, lists and code). **⋯ > Settings** turns that off, adds line numbers, and moves the preview to the left.

### The toolbar

The buttons above the source work on whatever you have selected. With nothing selected they type a placeholder and select it, ready for you to type over.

| Button | Shortcut | What it does |
|---|---|---|
| **H** | | Makes the line a `##` heading |
| **B** | ⌘B | Bold; press it again to take the bold off |
| *I* | ⌘I | Italic, the same way |
| ~~S~~ | ⇧⌘X | Strikethrough, the same way |
| • | | Bulleted list, one item per selected line |
| 1. | | Numbered list, one item per selected line |
| ☐ | | Task list |
| ❝ | | Quote |
| &lt;/&gt; | | Inline code |
| { } | | Code block |
| 🔗 | ⌘K | Link: wraps the selection, then selects `https://` so you can paste the address |
| ▦ | | Inserts a table |
| ― | | Dividing line |
| ? | | Opens this guide |

### Typing faster

- **Lists carry on by themselves.** Press Return at the end of a list item and the next bullet, number, checkbox or `>` is typed for you. Press Return on an empty item to end the list.
- **Tab** types two spaces. Press it at the start of a list item to nest that item.
- **Select several lines** before pressing •, 1., ☐ or ❝ to turn them all into list items or quotes at once.
- **Undo** (⌘Z) and **Redo** (⇧⌘Z) step back through every change, including the toolbar's.
- **Leave a blank line** between paragraphs, lists, tables and code blocks. Most surprises in markdown come from a missing blank line.

### Reading

- **On this page** on the right lists the headings and follows you as you scroll. Click one to jump there.
- **Aa** opens the reading preferences: serif, sans or fixed-width text, its size (⌘− and ⌘+ in the apps, where ⌘0 resets it), the line spacing, the page width, and whether long code lines scroll or wrap.
- **The half-moon button** switches between light, dark and automatic, which follows your computer.
- **Find** (⌘F, or `/`) marks every match and shows how many there are. Return goes to the next one, ⇧Return to the one before, Esc closes it. It searches the source in Edit view.
- **Zen mode** (⇧⌘F) hides everything but the page. Esc brings the rest back.
- **Click a picture** to see it large. The arrow keys move between the pictures on the page.
- **Select some text and right-click** to copy it, search for it, or ask an assistant about it.
- **Your place is remembered**: a document opens where you stopped reading, and the thin line under the toolbar shows how far through it you are.

With the page in front (not the editor), these keys move around without the mouse. Settings turns them off.

| Key | Moves |
|---|---|
| `j` `k` | Down and up a little |
| `d` `u` | Down and up half a page |
| `gg` `G` | To the top and to the bottom |
| `[` `]` | To the heading before and the heading after |
| `/` | Opens Find |

### Opening

**Open…** (⇧⌘O) gathers the ways in:

- **Recent**: the files you have opened, with how far you read each one.
- **Folders** (in the apps): pin the folders you keep markdown in, and their files are one click away.
- **Claude plans** (in the apps): the plans Claude Code keeps in `~/.claude/plans`.
- **Web address**: opens the markdown at a link. A GitHub, Gist, GitLab or Bitbucket file page works as it is.
- **Paste** (⇧⌘V): renders markdown from the clipboard. Text copied from an API response, with `\n` written out instead of line breaks, is put right first.

### Copying and exporting

**Copy** puts the whole document on the clipboard:

- **Rich text** (⇧⌘C) pastes into Word, Pages, Mail, Google Docs and Notion with its headings, tables, lists and code intact.
- **Markdown** is the source as written.
- **HTML** is the page as code.

**Export** saves it as a file:

- **PDF** (⌘P is Print, which can also save a PDF): the page as printed, black on white whatever the theme.
- **Word document (.rtf)**: opens in Word, Pages and LibreOffice.
- **Web page (.html)**: one file with its pictures and diagrams inside, to send or publish.
- **Markdown (.md)**.

Diagrams go into rich text and Word documents as pictures, drawn in light colours whatever the theme. Formulas go in as their LaTeX source.

### In the Mac app

- **Edits save to the file as you go**, the way TextEdit does; the title bar says *Edited* until they are saved. File > Revert To Saved goes back to the last saved copy, and ⌘S saves at once.
- **The file list** shows the other markdown files in the same folder and the folders below it. Type in *Filter documents* to narrow it; ⌃⌘S hides it.
- **Links to other files** open them in a new tab. Drop markdown files on the window or the Dock icon to open them too.
- **If another app changes the file**, the page reloads, as long as you have no unsaved edits.
- File > Show in Finder (⇧⌘R) reveals the file; Help > Markdown Reader Guide brings this page back.
- Everything in **Copy**, **Export** and **⋯** is in the File, Edit and View menus too.
- The app opens with the files that were open when you last quit, as tabs of one window. With none, it opens an empty window with a start page.

### In the Windows app

- Use **Ctrl** wherever this guide says ⌘: Ctrl+1 to Ctrl+3 switch views, Ctrl+B is bold, Ctrl+S saves.
- **Edits save to the file as you go.** The title bar shows a `*` until they are saved. File > Revert to Saved goes back to the last saved copy.
- **The file list** shows the other markdown files in the same folder and below it; Ctrl+Shift+L hides it.
- **Links to other files** open them in a new window. Drop markdown files on the window to open them too.
- **If another app changes the file**, the page reloads, as long as you have no unsaved edits.
- File > Show in Explorer (Ctrl+Shift+R) reveals the file; F1 brings this guide back; F11 is full screen.
- Everything in **Copy**, **Export** and **⋯** is in the File, Edit and View menus too. F3 finds the next match.
- Each file opens as a tab of one window. Ctrl+Tab goes to the next tab and Ctrl+W closes the one in front; so does a click on its ✕ or a middle click. The **Window** menu lists every open file.
- The app opens with the tabs that were open when you last closed it. With none, it opens an empty tab with a start page.

### In the browser version

- Open files with **Open… > Browse files** or **Open folder**, or by dropping them on the page. Use **Open folder** when a document has pictures beside it.
- Documents and edits are kept in that browser only. Use **Copy** or **Export** to take your edits somewhere else.
- **PDF** opens the browser's print window: choose *Save as PDF* there.
