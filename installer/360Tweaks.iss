#define MyAppName "360 Tweaks"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "360 Tweaks"
#define MyAppExeName "360 Tweaks.exe"

[Setup]
AppId={{7C6B12A4-58E8-4A8B-AE5B-3607A11E2026}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\360 Tweaks
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
OutputDir=..\artifacts\installer
OutputBaseFilename=360-Tweaks-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\artifacts\360Tweaks-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\360 Tweaks"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\360 Tweaks"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch 360 Tweaks"; Flags: postinstall nowait skipifsilent
