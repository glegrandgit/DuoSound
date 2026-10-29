#define ProductVersion "0.2.0"
[Setup]
AppId={{E7525680-B9AA-4A29-85DA-DA840AA0747C}
AppName=DuoSound
AppVersion={#ProductVersion}
AppPublisher=DuoSound contributors
DefaultDirName={localappdata}\Programs\DuoSound
DefaultGroupName=DuoSound
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible or arm64
ArchitecturesInstallIn64BitMode=x64compatible or arm64
MinVersion=10.0.22000
OutputDir=..\artifacts\installer
OutputBaseFilename=DuoSound-Setup
SetupIconFile=..\src\DuoSound.App\Assets\DuoSound.ico
UninstallDisplayIcon={app}\DuoSound.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
LicenseFile=..\LICENSE
InfoBeforeFile=..\docs\INSTALLATION.txt
[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; Flags: checkedonce
[Files]
Source: "..\artifacts\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: not IsArm64
Source: "..\artifacts\publish\win-arm64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: IsArm64
Source: "..\docs\*"; DestDir: "{app}\Documentation"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\DuoSound"; Filename: "{app}\DuoSound.exe"
Name: "{autodesktop}\DuoSound"; Filename: "{app}\DuoSound.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\DuoSound.exe"; Description: "Ouvrir DuoSound"; Flags: nowait postinstall skipifsilent
[UninstallRun]
Filename: "{app}\DuoSound.exe"; Parameters: "--shutdown"; Flags: runhidden waituntilterminated; RunOnceId: "ShutdownDuoSound"
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "DuoSound"; Flags: uninsdeletevalue
[UninstallDelete]
Type: files; Name: "{localappdata}\DuoSound\settings.json"
Type: files; Name: "{localappdata}\DuoSound\settings.json.tmp"
Type: dirifempty; Name: "{localappdata}\DuoSound"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\DuoSound.exe')) then
  begin
    Exec(ExpandConstant('{app}\DuoSound.exe'), '--shutdown', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(1500);
  end;
end;
