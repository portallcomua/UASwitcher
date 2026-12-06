#define MyAppName "UASwitcher"
#ifndef AppVersion
  #define AppVersion "2.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\portable"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif
[Setup]
AppId={{B3D6F4B2-3D2A-4A7D-91A4-6A8A6C4C20B1}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppPublisher=UAServer
AppPublisherURL=https://uaserver.pp.ua/
DefaultDirName={localappdata}\Programs\UAServer\UASwitcher
DefaultGroupName=UASwitcher
OutputDir={#OutputDir}
OutputBaseFilename=UASwitcher-Setup-{#AppVersion}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\UASwitcher.exe
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=lowest
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=force
RestartApplications=no
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional options:"; Flags: unchecked
Name: "startup"; Description: "Start UASwitcher when I sign in to Windows"; GroupDescription: "Additional options:"; Flags: unchecked
[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\UASwitcher"; Filename: "{app}\UASwitcher.exe"
Name: "{autodesktop}\UASwitcher"; Filename: "{app}\UASwitcher.exe"; Tasks: desktopicon
Name: "{userstartup}\UASwitcher"; Filename: "{app}\UASwitcher.exe"; Tasks: startup
[Run]
Filename: "{app}\UASwitcher.exe"; Description: "Launch UASwitcher"; Flags: nowait postinstall skipifsilent
