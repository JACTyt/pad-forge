; PadForge installer (Inno Setup 6). Build with ./build/build-installer.ps1, which passes:
;   /DAppVersion=0.2.0  /DSourceDir=<published app folder>  /DOutputDir=<artifacts>
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef AppNumericVersion
  #define AppNumericVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\app"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

; Pinned third-party drivers: downloaded only with the user's consent, verified by SHA-256.
#define ViGEmUrl    "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe"
#define ViGEmSha256 "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a"
#define HidHideUrl    "https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe"
#define HidHideSha256 "f4bbbcb82e6258641b887c74bc81c4c5f66e4aa811808dfc304347687b7605f6"

[Setup]
AppId={{6B0D3E8A-3F5C-4C1B-9E55-5A0F6C2D7B11}
AppName=PadForge
AppVersion={#AppVersion}
AppVerName=PadForge {#AppVersion}
AppPublisher=PadForge contributors
AppPublisherURL=https://github.com/JACTyt/pad-forge
AppSupportURL=https://github.com/JACTyt/pad-forge/issues
AppUpdatesURL=https://github.com/JACTyt/pad-forge/releases
DefaultDirName={autopf}\PadForge
DefaultGroupName=PadForge
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=PadForge-{#AppVersion}-setup-win-x64
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; Drivers need admin rights anyway.
PrivilegesRequired=admin
CloseApplications=force
RestartApplications=no
UninstallDisplayIcon={app}\PadForge.exe
WizardStyle=modern
VersionInfoVersion={#AppNumericVersion}

[Languages]
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
uk.DriversGroup=Драйвери (завантажуються з GitHub автора, nefarius):
en.DriversGroup=Drivers (downloaded from the author's GitHub, nefarius):
uk.TaskViGEm=ViGEmBus — віртуальні Xbox 360 / DualShock 4 (потрібен для емуляції)
en.TaskViGEm=ViGEmBus — virtual Xbox 360 / DualShock 4 (required for emulation)
uk.TaskHidHide=HidHide — приховування фізичного контролера від ігор
en.TaskHidHide=HidHide — hide the physical controller from games
uk.TaskAutostart=Запускати PadForge разом з Windows (у трей)
en.TaskAutostart=Start PadForge with Windows (in tray)
uk.LaunchApp=Запустити PadForge
en.LaunchApp=Launch PadForge
uk.Downloading=Завантаження драйверів…
en.Downloading=Downloading drivers…
uk.DownloadFailed=Не вдалося завантажити драйвер: %1%n%nЙого можна встановити пізніше з екрана «Драйвери» в PadForge.
en.DownloadFailed=Could not download a driver: %1%n%nYou can install it later from the "Drivers" screen in PadForge.

[Tasks]
Name: "vigem"; Description: "{cm:TaskViGEm}"; GroupDescription: "{cm:DriversGroup}"; Check: not IsViGEmInstalled
Name: "hidhide"; Description: "{cm:TaskHidHide}"; GroupDescription: "{cm:DriversGroup}"; Check: not IsHidHideInstalled
Name: "autostart"; Description: "{cm:TaskAutostart}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\PadForge"; Filename: "{app}\PadForge.exe"
Name: "{autodesktop}\PadForge"; Filename: "{app}\PadForge.exe"; Tasks: desktopicon

[Registry]
; Same value PadForge's own "Start with Windows" switch writes, so the setting stays in sync.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PadForge"; \
  ValueData: """{app}\PadForge.exe"" --minimized"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\PadForge.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
; Close the window/tray app cleanly first: a killed process leaves a dead icon in the tray.
Filename: "{app}\PadForge.exe"; Parameters: "--exit"; Flags: runhidden waituntilterminated; RunOnceId: "CloseApp"
; Stop the agent gracefully and unhide any devices PadForge hid, so no controller stays invisible.
Filename: "{app}\PadForge.Agent.exe"; Parameters: "--shutdown"; Flags: runhidden waituntilterminated; RunOnceId: "StopAgent"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
var
  DownloadPage: TDownloadWizardPage;

function IsServiceInstalled(const Name: String): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\' + Name);
end;

function IsViGEmInstalled: Boolean;
begin
  Result := IsServiceInstalled('ViGEmBus');
end;

function IsHidHideInstalled: Boolean;
begin
  Result := IsServiceInstalled('HidHide');
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), CustomMessage('Downloading'), nil);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  // Upgrade: close the running app cleanly (a killed process leaves a dead tray icon), then the agent.
  if FileExists(ExpandConstant('{app}\PadForge.exe')) then
    ExecAsOriginalUser(ExpandConstant('{app}\PadForge.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  // Stop a running agent (it unhides devices on exit).
  if FileExists(ExpandConstant('{app}\PadForge.Agent.exe')) then
    ExecAsOriginalUser(ExpandConstant('{app}\PadForge.Agent.exe'), '--shutdown', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure RunDriverInstaller(const FileName: String);
var
  ResultCode: Integer;
begin
  // Interactive on purpose: the driver's own setup shows its license and asks for confirmation.
  if not Exec(ExpandConstant('{tmp}\' + FileName), '', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    MsgBox(SysErrorMessage(ResultCode), mbError, MB_OK);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and (WizardIsTaskSelected('vigem') or WizardIsTaskSelected('hidhide')) then
  begin
    DownloadPage.Clear;
    if WizardIsTaskSelected('vigem') then
      DownloadPage.Add('{#ViGEmUrl}', 'ViGEmBus_setup.exe', '{#ViGEmSha256}');
    if WizardIsTaskSelected('hidhide') then
      DownloadPage.Add('{#HidHideUrl}', 'HidHide_setup.exe', '{#HidHideSha256}');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if not DownloadPage.AbortedByUser then
          MsgBox(FmtMessage(CustomMessage('DownloadFailed'), [GetExceptionMessage]), mbError, MB_OK);
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('vigem') and FileExists(ExpandConstant('{tmp}\ViGEmBus_setup.exe')) then
      RunDriverInstaller('ViGEmBus_setup.exe');
    if WizardIsTaskSelected('hidhide') and FileExists(ExpandConstant('{tmp}\HidHide_setup.exe')) then
      RunDriverInstaller('HidHide_setup.exe');
  end;
end;
