; INSpencil installer (Inno Setup 6.3 or later)
;
; Build (from the repo root, after the Release build):
;   iscc /DAppVersion=1.1.0 installer\INSpencil.iss
;
; Silent install, all users (Intune, SYSTEM context):
;   INSpencil-Setup-<version>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS /TASKS="startup"
; Silent uninstall:
;   "%ProgramFiles%\INSpencil\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
;
; The setup also removes the old "INStools Ink" app if it is installed.

#define AppName "INSpencil"
#define AppExe "INSpencil.exe"
#define SourceDir "..\src\INSpencil\bin\Release\net48"
#define OldInkAppId "{418A0E9D-6755-44B2-A025-46334B15794B}_is1"
#ifndef AppVersion
  #define AppVersion GetVersionNumbersString(SourceDir + "\" + AppExe)
#endif

[Setup]
; Do not change AppId. Upgrades and uninstall use it.
AppId={{515A493F-184D-46F9-88D3-B563E60541FE}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=TRTools
AppPublisherURL=https://github.com/TRTools/INSpencil
AppComments=Screen annotation tool for iN Studio.
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\release
OutputBaseFilename=INSpencil-Setup-{#AppVersion}
SetupIconFile=..\src\INSpencil\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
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
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion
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

// Remove the old INStools Ink app (same tool, old name) so only one copy is on the computer.
procedure RemoveOldInk(RootKey: Integer);
var
  Cmd: String;
  ResultCode: Integer;
begin
  if RegQueryStringValue(RootKey, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#OldInkAppId}', 'UninstallString', Cmd) then
  begin
    Cmd := RemoveQuotes(Cmd);
    if FileExists(Cmd) then
      Exec(Cmd, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM INStoolsInk.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if IsAdminInstallMode then
    RemoveOldInk(HKLM);
  RemoveOldInk(HKCU);
  Result := '';
end;
