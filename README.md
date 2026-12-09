# Inkwell

A small, dark, autosaving rich-text editor for Windows with Chrome-style tabs.

- **Tabs** — a tab strip at the top with `+`, a close `×`, middle-click close, and
  `Ctrl+T` / `Ctrl+W` / `Ctrl+Tab`. Each tab is its own document with its own
  undo history, caret and scroll position. Tab titles come from the first line
  of the text.
- **Auto-update** — on launch it checks the public GitHub release, downloads a
  newer build in the background and offers to restart into it. Toggle it in
  *Settings → Updates*; **Check now** is there too. No reinstall needed.
- **Line numbers** — a quiet numbered gutter on the left, separated by a thin
  divider, with the current line highlighted in the accent colour. Toggle it in
  *Settings → Behaviour*.
- **Light and dark themes** — switching to a light background also rescues
  plain white/black text so notes stay readable.
- **Opens at the top** — files start scrolled to the beginning. Prefer the old
  behaviour (jump to the end)? Turn it off in *Settings → Behaviour*.
- **Drag & drop** — drop one or more `.txt`, `.md`, `.log`, `.csv`, `.json`,
  `.rtf`, `.inkwell` (and other plain-text) files anywhere on the window. If the
  current tab is empty it is filled in place; otherwise each file opens in its
  own new tab. Hold **Ctrl** while dropping to paste the file's contents into the
  current tab at the caret, even if it already has text. No cloud, no uploads.
- **Autosave** — saves ~1s after you stop typing, and on close/deactivate.
- **Formatting toolbar** — clean monochrome icons for undo/redo, font size, bold,
  italic, underline, strikethrough, align left/centre/right, bulleted list,
  indent/outdent, text colour, highlighter, export and Clear. Right-click adds
  weight (thin / normal / bold), 13 colour presets, a custom picker, and cut /
  copy / paste / select all.
- **Character-precise selection** — dragging always selects exactly the characters
  the pointer crosses, never whole words. Double-clicking anywhere inside a run like
  `#710` selects the whole run (even between two of its characters), and dragging
  after a double-click continues by character.
- **Ctrl+click or Ctrl+drag to pick several pieces** — Ctrl+click adds or removes a
  single character, and Ctrl+drag works like an ordinary text selection but *adds*
  that whole run to the picks without disturbing anything already picked. Any
  formatting from the right-click menu is applied to all of them at once. `Esc`,
  a plain click, or typing clears the picks.
- **Settings** — the sliders icon at the right end of the formatting toolbar. Change the
  accent colour, the background (text follows automatically so it stays readable),
  and the text colour. Colours apply instantly and are remembered. While the
  settings page is open the formatting toolbar is hidden to give it more room
  (press **Esc** or click a tab to go back).
  The same page
  also lets you choose a custom app icon (`.ico`, `.png`, `.jpg`, `.bmp` or `.gif`).
  Non-square images open a crop window where you can drag the square and change
  its size; the full-resolution square crop is kept as `icon.png` and the usual
  Windows icon sizes are packed from it.
  Colours use an in-app picker with a saturation/value square, hue strip,
  presets, hex and RGB readout.
  Under **Behaviour** you can toggle *Open files at the top*, *Show line
  numbers*, and switch smooth mouse-wheel scrolling off for the standard,
  instant Windows wheel behaviour.
  The icon is used in the title bar and taskbar, and is also written into
  `Inkwell.exe` and into any shortcut that points at it (Desktop, Start menu,
  taskbar), so Explorer shows it too.
- **Default app** — the Settings page has *Make default editor* and *Open with…*.
  Inkwell registers itself for `.txt`, `.md`, `.markdown`, `.log`, `.ini`,
  `.csv`, `.rtf` and `.inkwell`; Windows then asks you to confirm it under
  Default apps. Once it is the default, double-clicking a text file opens it in
  Inkwell, and a second launch hands the file to the window that is already open
  instead of starting another.
- **Export with formatting** — the download button on the toolbar, right-click →
  *Export a copy…*, or `Ctrl+E`. Pick the format in the save dialog:
  `.inkwell` (Inkwell's own document format — a byte-for-byte RTF copy that keeps
  every colour, font, size, alignment and highlight), `.rtf`, `.html`, `.md` or
  plain `.txt`. HTML and Markdown keep colours and highlighting (Markdown uses
  inline HTML for styled runs); plain text intentionally drops formatting.
- **Everything persists** — every tab is stored as RTF, so colours, weights,
  underline, the tab order and the selected tab all survive closing and reopening.
- Single instance, remembers window size/position, dark title bar.

## Install it

Download the newest **`InkwellSetup.exe`** from
[the latest release](https://github.com/YZONQ/Inkwell/releases/latest) and
double-click it. The app then updates itself from that release — you only
install once.

- Installs for the current user only — **no administrator rights**.
- Goes to `%LOCALAPPDATA%\Programs\Inkwell`.
- Creates a Start Menu shortcut and offers a Desktop shortcut.
- Registers `.inkwell` and the text formats, plus a normal uninstall entry.
- Starts Inkwell when it finishes.

Prefer no installer? Download `Inkwell-portable.zip` from the same release,
unzip it anywhere and run `Inkwell.exe`.

## Uninstall

Use *Settings → Apps → Installed apps → Inkwell → Uninstall*, or run
`%LOCALAPPDATA%\Programs\Inkwell\Inkwell.exe --uninstall`.

Uninstall removes the app folder, shortcuts and file associations. **Your notes
are deliberately kept** in `%APPDATA%\Inkwell` so nothing is lost; delete that
folder yourself if you also want to remove the notes and settings.

## Export

| Format | Keeps colours / formatting |
| --- | --- |
| `.inkwell` | Yes — exact Inkwell document (RTF payload) |
| `.rtf` | Yes — opens in Word, WordPad and most rich-text apps |
| `.html` | Yes — colours, fonts, alignment, highlights |
| `.md` | Mostly — inline HTML keeps colour/highlight; bold/italic become Markdown |
| `.txt` | No — plain text only |

## Where your text lives

```
%APPDATA%\Inkwell\session.txt      which tabs are open + which one is selected
%APPDATA%\Inkwell\docs\<id>.rtf    one RTF file per tab (keeps all formatting)
%APPDATA%\Inkwell\window.txt       window size / position
%APPDATA%\Inkwell\settings.txt     theme colours + chosen app icon
%APPDATA%\Inkwell\icon.ico         icon used inside the exe / shortcuts
%APPDATA%\Inkwell\icon.png         full-resolution square icon source (if you chose an image)
%APPDATA%\Inkwell\icon.*           the image you chose
%APPDATA%\Inkwell\icon.applied     remembers the exe was already patched
```

`Inkwell.exe.orig` next to the app is a clean copy kept so *Reset icon* can put
the original exe icon back.

Delete the `Inkwell` folder to start over with a blank page.

## Shortcuts

| Keys | Action |
| --- | --- |
| Ctrl+T | new tab |
| Ctrl+W | close tab |
| Ctrl+Tab / Ctrl+Shift+Tab | next / previous tab |
| Ctrl+B / Ctrl+I / Ctrl+U | bold / italic / underline on the selection |
| Ctrl+E | export a copy (inkwell / rtf / html / md / txt) |
| Ctrl+S | save now (autosave also runs by itself) |
| Ctrl+Z / Ctrl+Y | undo / redo |
| Ctrl+A, Ctrl+C, Ctrl+X, Ctrl+V | the usual |

## Rebuilding

Requires only the .NET Framework compiler that ships with Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build\build.ps1
```

`build\make-icon.ps1` regenerates `assets\app.ico` (drawn in code, no binary assets).

## Layout

```
Inkwell.exe              the app (run directly for portable use)
InkwellSetup.exe         one-file per-user installer
dist\InkwellSetup.exe    installer copy to share
dist\Inkwell-portable.zip  zipped portable app
installer\Setup.cs       installer UI + payload/shortcuts/uninstall entry
src\Inkwell.cs           all UI + tabs + editing + persistence + export code
src\app.manifest         DPI awareness / OS compatibility
assets\app.ico           generated icon
build\build.ps1          compile script (csc.exe, no SDK needed)
build\make-icon.ps1      icon generator
```
