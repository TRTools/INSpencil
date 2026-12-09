# INSpencil

INSpencil is a screen annotation tool for Windows, made for iN Studio. It works like Epic Pen: a small toolbar floats on your screen, you draw over any app, and you can go back to your apps while the ink stays on screen.

It is a WPF app for .NET Framework 4.8. The older ppInk based version (INStools Ink) is on the branch `ppink-legacy`.

## Install

1. Go to the **Releases** page of this repo.
2. Download `INSpencil-Setup-<version>.exe` from the newest version release, or from **Latest build**.
3. Run it.
4. Select **Install for all users** (admin) or **Install for me only** (no admin).

The installer removes the old INStools Ink app if it finds it.

Windows SmartScreen can show a warning because the installer is not signed. Select **More info > Run anyway**.

For Intune deployment, see [docs/INTUNE.md](docs/INTUNE.md).

## Use

The toolbar shows these buttons, from the top:

| Button | What it does |
|---|---|
| Handle (dots) | Drag the toolbar to a new place |
| Cursor | Use your apps. The ink stays on screen |
| Pen | Draw |
| Highlighter | Highlight |
| Eraser | Click or drag over a stroke or a text to remove it |
| Text | Click on the screen and type. Enter ends the text. Shift + Enter adds a line. Escape cancels. Click a text again to change it |
| Shapes | Line, arrow, rectangle, ellipse, revision cloud. Hold Shift for 45 degree lines, squares and circles |
| Colour dot | 16 colours and 4 sizes for the current tool |
| Undo, Redo | Undo or redo the last change |
| Clear | Remove all ink. Undo brings it back |
| Camera | Screenshot with the ink: **Full screen** (the monitor with the mouse pointer) or **Select area** (drag a rectangle; Escape or right click cancels). Saved to your Desktop and copied to the clipboard |
| Board | Whiteboard or blackboard behind the ink. Going back to the cursor turns the board off |
| Menu (...) | Hide ink, screenshot, ghost mode, highlight cursor, dark theme, settings, exit |

The tray icon has the same main commands. Double click the tray icon to show the toolbar again after ghost mode.

## Hotkeys

The hotkeys work at all times, also while you use other apps. Press the key of the active tool again to go back to the cursor.

To stop drawing at any time: press Escape, right click, or use **Stop drawing** in the tray menu.

| Key | Action |
|---|---|
| Ctrl + Alt + 1 | Cursor |
| Ctrl + Alt + 2 | Pen |
| Ctrl + Alt + 3 | Highlighter |
| Ctrl + Alt + 4 | Eraser |
| Ctrl + Alt + 5 | Text |
| Ctrl + Alt + 6 | Line |
| Ctrl + Alt + 7 | Arrow |
| Ctrl + Alt + 8 | Rectangle |
| Ctrl + Alt + 9 | Ellipse |
| Ctrl + Alt + 0 | Revision cloud |
| Ctrl + Alt + Z | Undo |
| Ctrl + Alt + Y | Redo |
| Ctrl + Alt + C | Clear all ink |
| Ctrl + Alt + V | Hide or show the ink |
| Ctrl + Alt + G | Ghost mode: hide or show the toolbar |
| Ctrl + Alt + L | Highlight the cursor |
| Ctrl + Alt + W | Whiteboard |
| Ctrl + Alt + B | Blackboard |
| Ctrl + Alt + S | Screenshot, full screen (Desktop and clipboard) |
| Ctrl + Alt + R | Screenshot, select area (Desktop and clipboard) |

To change a hotkey, open **Menu > Hotkeys and settings**, edit the `[Hotkeys]` section, save, then restart INSpencil. Use `None` to turn a hotkey off. If another app already uses a key, INSpencil tells you at start and skips that key.

On keyboard layouts that use AltGr (Ctrl + Alt) to type characters, such as Canadian Multilingual, some hotkeys can block those characters. Change or turn off those keys.

## Settings

Settings are in `%APPDATA%\INSpencil\settings.ini`: toolbar position, theme, colours, sizes, screenshot folder and area (`[Screenshot] Folder`, empty = Desktop; `Area = Monitor` or `All`), cursor highlight and hotkeys. Errors go to `error.log` in the same folder.

## Build

The GitHub Actions workflow builds everything on a Windows runner.

* A push to `main` builds the installer and the Intune package. It replaces the **Latest build** prerelease on the Releases page.
* A tag `vMAJOR.MINOR.PATCH` (for example `v1.1.0`) also publishes a GitHub Release.

Local build (Visual Studio 2022 with the .NET Framework 4.8 targeting pack, Inno Setup 6.3 or later). Run these in a **Developer PowerShell for VS 2022** as a normal user:

```powershell
msbuild src\INSpencil\INSpencil.csproj -restore -p:Configuration=Release
iscc installer\INSpencil.iss
```

The installer goes to the `release` folder.

## Icons

Toolbar icons are Fluent UI System Icons (MIT License), stored as vector geometry in `src/INSpencil/Icons.xaml`. To change them, run `tools/make_wpf_icons.py` (the steps are in the script header). The app icon comes from `tools/make_icons.py`.
