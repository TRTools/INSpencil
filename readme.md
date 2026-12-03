# INStools Ink

INStools Ink is a screen annotation tool for Windows. Use it to draw, highlight, add arrows, shapes and text on top of any app during reviews, meetings and presentations.

INStools Ink is an internal build of [ppInk](https://github.com/pubpub-zz/ppInk) by pubpub-zz. ppInk is a fork of [gInk](https://github.com/geovens/gInk) by Weizhi Nai. Both are MIT License. See [NOTICE.md](NOTICE.md).

The full feature manual is in [docs/ppInk-README.md](docs/ppInk-README.md). All ppInk features are available.

## Install

1. Go to the **Releases** page of this repo.
2. Download `INStoolsInk-Setup-<version>.exe` from the newest version release, or from **Latest build**.
3. Run it.
4. Select **Install for all users** (admin) or **Install for me only** (no admin).

Windows SmartScreen can show a warning because the installer is not signed. Select **More info > Run anyway**.

For Intune deployment, see [docs/INTUNE.md](docs/INTUNE.md).

## Use

1. Start INStools Ink. An icon shows in the system tray.
2. Click the tray icon, or press the hotkey, to start drawing.
3. Press **Esc** or click the exit button to stop drawing.
4. Right click the tray icon to open **Options**.

Settings are in `%APPDATA%\INStools Ink` when the app is installed in Program Files.

## Quick keys (work everywhere)

These keys work at all times, also while you use the desktop in Pointer mode. A pen key starts drawing if INStools Ink is not active.

| Key | Action |
|---|---|
| Ctrl + Alt + G | Start or stop drawing |
| Ctrl + Alt + 1 to 5 | Pen 1 to 5 (the first five enabled pens) |
| Ctrl + Alt + P | Pointer (use the desktop, ink stays on screen) |
| Ctrl + Alt + E | Eraser |
| Ctrl + Alt + Z | Undo |
| Ctrl + Alt + C | Clear all ink |
| Ctrl + Alt + V | Hide or show the ink |
| Ctrl + Alt + H | Hide or show the toolbar (ghost mode) |
| Ctrl + Alt + L | Highlight the cursor |

While you draw, the single letter keys also work: E eraser, R rectangle, O oval, L line, A arrow, T text, Ctrl + Z undo, Escape to stop. See **Options > Hotkeys**.

To change a quick key, edit the `QuickKey_` lines in `hotkeys.ini`. Set a key to `None` to turn it off. If another app already uses a key, INStools Ink skips it.

Note: on keyboard layouts that use AltGr (Ctrl + Alt) to type characters, such as Canadian Multilingual, some quick keys can block those characters. Change or turn off those keys.

**Ghost mode** hides the toolbar completely. Each drawing session starts with the toolbar visible.

**Highlighted cursor** shows a yellow circle around the mouse pointer. Colour and size are `Cursor_Highlight_Color` and `Cursor_Highlight_Size` in `config.ini`. You can also turn it on from the tray menu.

## Changes from ppInk

* New name: INStools Ink. The exe is `INStoolsInk.exe`.
* New tray and app icons.
* New toolbar icons (Fluent UI System Icons, filled). The active tool shows a blue tile.
* Toolbar has rounded corners and a hover state.
* Dark toolbar option. In **Options**, select **Dark toolbar (after restart)**, then **Save**. The setting is `Toolbar_Theme` in `config.ini`. The default light toolbar colour is now 243,243,243.
* The floating button is bigger (56 px) and more visible (opacity 90) by default.
* Epic Pen style: quick keys that work in Pointer mode, ghost mode and highlighted cursor (`src/QuickKeys.cs`).
* Compact default toolbar: 5 pens on one row (dark grey, red, blue, green, yellow highlighter). No Pan, Zoom or Load/Save buttons. Enable them again in Options.
* Settings folder is `%APPDATA%\INStools Ink` (not `%APPDATA%\ppInk`). You can install ppInk and INStools Ink on the same computer.
* After an upgrade, the app refreshes its resource files in the settings folder. ppInk did this only one time. Your `config.ini`, `pens.ini` and `hotkeys.ini` stay.
* The solution now builds **Release x64** as a real Release build. Before, it mapped to Debug x64.
* Inno Setup installer (all users or one user, silent switches).
* GitHub Actions build. It makes the installer and the Intune package.

The stroke save file format does not change. Files saved by ppInk open in INStools Ink.

## Known problem: crash at start on Windows 11 24H2 and 25H2

A Windows update (reported as KB5065426 and later) causes a crash in `Microsoft.Ink.dll` at start. The error mentions `DrawingAttributes.set_Color`. This is an upstream problem. See [ppInk issue #346](https://github.com/pubpub-zz/ppInk/issues/346). It is not confirmed as fixed.

If you get this crash:

1. Open the install folder (`C:\Program Files\INStools Ink`).
2. Right click `install_microsoft_ink_dll.bat` and select **Run as administrator**.
3. Start INStools Ink again.

This script replaces the system `microsoft.ink.dll` in the 64 bit GAC with the July 2025 copy. It keeps a backup with the extension `.sav`. Some users report that it does not fix the crash.

## Toolbar icons

The script `tools/make_toolbar_icons.py` makes the toolbar icons from Fluent UI System Icons. Use it if you change an icon. The script header gives the steps. The dark theme recolours the icons at run time (`src/ThemeIcons.cs`), so you do not need a second icon set.

## Build

The GitHub Actions workflow builds everything on a Windows runner.

* A push to `main` builds the installer and the Intune package. It replaces the **Latest build** prerelease on the Releases page (tag `latest`).
* A tag `vMAJOR.MINOR.PATCH` (for example `v1.0.0`) also publishes a GitHub Release.

To release a new version, run these in a normal (not admin) terminal in the repo folder:

```powershell
git tag v1.0.1
git push origin v1.0.1
```

Local build (Visual Studio 2022 with .NET Framework 4.8 targeting pack, Inno Setup 6.3 or later). Run in a **Developer PowerShell for VS 2022** as a normal user:

```powershell
nuget restore ppInk.sln
msbuild ppInk.sln -p:Configuration=Release -p:Platform=x64 "-p:PostBuildEvent="
iscc installer\INStoolsInk.iss
```

The build output goes to the `ppInk` folder. The installer goes to the `release` folder.

## Get ppInk updates

Run these in a normal (not admin) terminal in the repo folder:

```powershell
git remote add upstream https://github.com/pubpub-zz/ppInk.git
git fetch upstream --no-tags
git merge upstream/master
```

You need `git remote add` only one time. Use `--no-tags`. ppInk tags also start with `v` and would start a release build if you push them.

If the merge has conflicts, they are usually in the files listed in "Changes from ppInk".
