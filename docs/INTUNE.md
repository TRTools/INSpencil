# Deploy INStools Ink with Intune

Each tagged build makes `INStoolsInk-Setup-<version>.intunewin`. Get it from the GitHub Release page, or from the build artifact.

## Add the app

1. In Intune, go to **Apps > Windows > Add**.
2. Select **Windows app (Win32)**.
3. Upload `INStoolsInk-Setup-<version>.intunewin`.

## Program

| Setting | Value |
|---|---|
| Install command | `INStoolsInk-Setup-<version>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup"` |
| Uninstall command | `"%ProgramFiles%\INStools Ink\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` |
| Install behavior | System |
| Device restart behavior | No specific action |

If you do not want the app to start at sign in, replace `/TASKS="startup"` with `/MERGETASKS="!startup"`.

The installer stops a running copy of `INStoolsInk.exe` before it installs or uninstalls.

## Requirements

| Setting | Value |
|---|---|
| Operating system architecture | x64 |
| Minimum operating system | Windows 10 1903 (.NET Framework 4.8 is necessary) |

## Detection rule

Use a file rule:

| Setting | Value |
|---|---|
| Rule type | File |
| Path | `%ProgramFiles%\INStools Ink` |
| File or folder | `INStoolsInk.exe` |
| Detection method | String (version) |
| Operator | Greater than or equal to |
| Value | `<version>.0` (for example `1.0.0.0`) |
| Associated with a 32 bit app on 64 bit clients | No |

Alternative registry rule: key `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{418A0E9D-6755-44B2-A025-46334B15794B}_is1`, value `DisplayVersion`.

## Upgrades

Upload the new `.intunewin` as a new app. Set **Supersedence** to the old app with **Uninstall previous version = No**. The installer upgrades in place because the AppId does not change.

User settings stay in `%APPDATA%\INStools Ink`. The upgrade keeps `config.ini`, `pens.ini` and `hotkeys.ini`. It refreshes the other resource files at the next start.

## Manual test before deployment

Run these in a PowerShell window **as admin**:

```powershell
.\INStoolsInk-Setup-1.0.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup" /LOG="$env:TEMP\INStoolsInk-install.log"
Test-Path "$env:ProgramFiles\INStools Ink\INStoolsInk.exe"
& "$env:ProgramFiles\INStools Ink\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```
