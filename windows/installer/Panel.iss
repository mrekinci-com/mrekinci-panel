; Mrekinci Panel — Windows installer (Inno Setup 6).
; CI builds it with:  ISCC /DAppVersion=<VERSION> /DBuildDir=<folder with Panel.exe, VERSION, panel-rootfs.tar.gz> Panel.iss
; Per-user install (no administrator rights), except installing WSL itself when it is missing.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef BuildDir
  #define BuildDir "..\..\build"
#endif
#define AppName "Mrekinci Panel"

[Setup]
AppId={{6C1B7F2E-4B8D-4C5A-9E3F-2A7D1B0C9E41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=mrekinci
AppPublisherURL=https://github.com/mrekinci-com/mrekinci-panel
AppSupportURL=https://github.com/mrekinci-com/mrekinci-panel/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Mrekinci Panel
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#BuildDir}
OutputBaseFilename=Mrekinci-Panel-Kurulum-{#AppVersion}
SetupIconFile=..\Panel\panel.ico
UninstallDisplayIcon={app}\Panel.exe
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/normal
SolidCompression=no
ShowLanguageDialog=auto
CloseApplications=no
ExtraDiskSpaceRequired=2000000000
SetupLogging=yes

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
tr.WelcomeLabel2=Bu sihirbaz [name/ver] uygulamasını bilgisayarınıza kuracak.%n%nPanel; görevleri, projeleri, notları ve Claude terminalini tek yerde toplar ve Windows'un Linux altyapısı (WSL) üzerinde çalışır.%n%nKurulumun son adımında Claude Code internetten indirilir; bağlantınızın açık olduğundan emin olun.
en.WelcomeLabel2=This will install [name/ver] on your computer.%n%nThe panel brings tasks, projects, notes and the Claude terminal together and runs on Windows Subsystem for Linux (WSL).%n%nThe last step downloads Claude Code, so keep the internet connection on.

[CustomMessages]
tr.AutoStart=Windows açılınca paneli arka planda başlat
en.AutoStart=Start the panel in the background when Windows starts
tr.WslNeeded=Panel, Windows'un Linux altyapısı (WSL) üzerinde çalışır ve bu bilgisayarda WSL kurulu değil.%n%nŞimdi kurulacak: yönetici izni istenecek, ardından bilgisayarın bir kez yeniden başlaması gerekecek. Panel kurulumu açılışta kendiliğinden devam eder.
en.WslNeeded=The panel runs on Windows Subsystem for Linux (WSL), which is not installed.%n%nIt will be installed now: Windows asks for administrator permission, then one restart is needed. The panel setup continues by itself after the restart.
tr.WslFailed=WSL kurulamadı. Panel ilk açıldığında WSL'i yeniden kurmayı önerecek.
en.WslFailed=WSL could not be installed. The panel will offer to install it again when it starts.
tr.Launch=Panel kurulumunu tamamla ve aç
en.Launch=Finish the panel setup and open it

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "{cm:AutoStart}"

[Files]
Source: "{#BuildDir}\Panel.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\Panel.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\VERSION"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\panel-rootfs.tar.gz"; DestDir: "{app}\distro"; Flags: ignoreversion nocompression

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\Panel.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\Panel.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MrekinciPanel"; ValueData: """{app}\Panel.exe"" --background"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Panel.exe"; Parameters: "--first-run"; Description: "{cm:Launch}"; Flags: nowait postinstall; Check: not WslRestartPending

[UninstallRun]
Filename: "{app}\Panel.exe"; Parameters: "--uninstall"; Flags: waituntilterminated; RunOnceId: "PanelUninstall"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\distro"

[Code]
var
  WslRestart: Boolean;

function WslExe(): String;
begin
  Result := ExpandConstant('{sysnative}\wsl.exe');
end;

function WslReady(): Boolean;
var
  Code: Integer;
begin
  Result := FileExists(WslExe()) and Exec(WslExe(), '--version', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

// Close a running Panel.exe before its files are replaced (an update).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  Exe: String;
begin
  Result := '';
  Exe := ExpandConstant('{app}\Panel.exe');
  if FileExists(Exe) then
    Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if (CurStep = ssPostInstall) and not WslReady() then
  begin
    if WizardSilent() or (MsgBox(CustomMessage('WslNeeded'), mbInformation, MB_OKCANCEL) = IDOK) then
    begin
      if ShellExec('runas', WslExe(), '--install --no-distribution', '', SW_HIDE, ewWaitUntilTerminated, Code) then
      begin
        WslRestart := True;
        RegWriteStringValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\RunOnce',
          'MrekinciPanelSetup', '"' + ExpandConstant('{app}\Panel.exe') + '" --first-run');
      end
      else
        MsgBox(CustomMessage('WslFailed'), mbError, MB_OK);
    end;
  end;
end;

function NeedRestart(): Boolean;
begin
  Result := WslRestart;
end;

function WslRestartPending(): Boolean;
begin
  Result := WslRestart;
end;
