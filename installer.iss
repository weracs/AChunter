; ACHunter kurulum betigi (Inno Setup 6)
; Derleme: "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer.iss

[Setup]
AppId={{A3B8F5E2-9C41-4D6A-8B21-7E5D0F3A6C91}
AppName=ACHunter
AppVersion=1.0.0
AppVerName=ACHunter 1.0.0
AppPublisher=scarew
AppPublisherURL=https://github.com/weracs/ACHunter
AppSupportURL=https://github.com/weracs/ACHunter
DefaultDirName={autopf}\ACHunter
DefaultGroupName=ACHunter
DisableProgramGroupPage=yes
OutputDir=dist
OutputBaseFilename=ACHunter-Setup-1.0.0
SetupIconFile=assets\icon.ico
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
UninstallDisplayIcon={app}\ACHunter.exe

[Files]
Source: "build\ACHunter.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\achunter-cli.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\Achunter.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "assets\icon.ico"; DestDir: "{app}"; Flags: ignoreversion

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Icons]
Name: "{group}\ACHunter"; Filename: "{app}\ACHunter.exe"
Name: "{group}\{cm:UninstallProgram,ACHunter}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\ACHunter"; Filename: "{app}\ACHunter.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ACHunter.exe"; Description: "{cm:LaunchProgram,ACHunter}"; Flags: nowait postinstall skipifsilent
