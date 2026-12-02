; INStools Ink installer (Inno Setup 6.3 or later)
;
; Build (from the repo root, after the Release x64 build):
;   iscc /DAppVersion=1.0.0 installer\INStoolsInk.iss
; If AppVersion is not given, the script reads the version from INStoolsInk.exe.
;
; Silent install, all users (Intune, SYSTEM context):
;   INStoolsInk-Setup-1.0.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup"
; Silent uninstall:
;   "%ProgramFiles%\INStools Ink\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART

#define AppName "INStools Ink"
#define AppExe "INStoolsInk.exe"
#define SourceDir "..\ppInk"
#ifndef AppVersion
  #define AppVersion GetVersionNumbersString(SourceDir + "\" + AppExe)
#endif

[Setup]
; Do not change AppId. Upgrades and uninstall use it.
AppId={{418A0E9D-6755-44B2-A025-46334B15794B}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=TRTools
AppPublisherURL=https://github.com/TRTools/instools-ink
AppComments=Screen annotation tool. Based on ppInk (pubpub-zz) and gInk (Weizhi Nai). MIT License.
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
; Default is all users (admin). The user can select "only for me" (no admin) in the dialog,
; or use /CURRENTUSER on the command line.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\release
OutputBaseFilename=INStoolsInk-Setup-{#AppVersion}
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
LicenseFile=..\license.txt
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startup"; Description: "Start {#AppName} when I sign in to Windows"; GroupDescription: "Options:"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; \
  Excludes: "*.xcf,*.pdb,*.xml,*.w32,*.x64,OldPenUI.zip,httpRequests.md,crash.txt,ppInk.exe,ppInk.exe.config,Cyotek.Windows.Forms.ColorPicker.32.dll,Cyotek.Windows.Forms.ColorPicker.64.dll,Microsoft.Ink.64.dll,*.vshost.*"
Source: "..\license.txt"; DestDir: "{app}"; DestName: "LICENSE-gInk.txt"; Flags: ignoreversion
Source: "..\NOTICE.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
Name: "{autostartup}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "StopApp"

[Code]
// .NET Framework 4.8 or later is necessary (included in Windows 10 1903 and later).
function IsDotNet48Installed(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release)
            and (Release >= 528040);
end;

function InitializeSetup(): Boolean;
begin
  Result := IsDotNet48Installed();
  if not Result then
    SuppressibleMsgBox('{#AppName} needs .NET Framework 4.8 or later. Install it, then run this setup again.',
      mbCriticalError, MB_OK, IDOK);
end;

// Stop a running copy before files are replaced (tray apps do not always close on request).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
