# Deploy INSpencil with Intune

Each tagged build makes `INSpencil-Setup-<version>.intunewin`. Get it from the GitHub Release page, or from the build artifact.

## Add the app

1. In Intune, go to **Apps > Windows > Add**.
2. Select **Windows app (Win32)**.
3. Upload `INSpencil-Setup-<version>.intunewin`.

## Program

| Setting | Value |
|---|---|
| Install command | `INSpencil-Setup-<version>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup"` |
| Uninstall command | `"%ProgramFiles%\INSpencil\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` |
| Install behavior | System |
| Device restart behavior | No specific action |

If you do not want the app to start at sign in, replace `/TASKS="startup"` with `/MERGETASKS="!startup"`.

The installer stops a running copy of `INSpencil.exe` before it installs or uninstalls.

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
| Path | `%ProgramFiles%\INSpencil` |
| File or folder | `INSpencil.exe` |
| Detection method | String (version) |
| Operator | Greater than or equal to |
| Value | `<version>.0` (for example `1.1.0.0`) |
| Associated with a 32 bit app on 64 bit clients | No |

Alternative registry rule: key `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{515A493F-184D-46F9-88D3-B563E60541FE}_is1`, value `DisplayVersion`.

## Upgrades

Upload the new `.intunewin` as a new app. Set **Supersedence** to the old app with **Uninstall previous version = No**. The installer upgrades in place because the AppId does not change.

User settings stay in `%APPDATA%\INSpencil\settings.ini`.

The installer also removes the old INStools Ink app (machine wide when it runs as SYSTEM).

## Manual test before deployment

Run these in a PowerShell window **as admin**:

```powershell
.\INSpencil-Setup-1.1.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup" /LOG="$env:TEMP\INSpencil-install.log"
Test-Path "$env:ProgramFiles\INSpencil\INSpencil.exe"
& "$env:ProgramFiles\INSpencil\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```
