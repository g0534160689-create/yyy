#define MyAppName "SaferKiosk"
#define MyAppVersion "0.1.1"
#define MyAppPublisher "SaferKiosk"
#define MyAppExeName "SaferKiosk.exe"

[Setup]
AppId={{B4B7A3D8-7D8D-4A8D-A81E-CC7F8E4C1A29}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\SaferKiosk
DefaultGroupName={#MyAppName}
OutputDir=..\publish\installer
OutputBaseFilename=SaferKiosk-Setup-win-x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "יצירת קיצור דרך בשולחן העבודה"; GroupDescription: "קיצורי דרך:"; Flags: unchecked

[Files]
Source: "..\publish\client\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Check-KioskSupport.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SaferKiosk"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\SaferKiosk"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
Name: "{autoprograms}\SaferKiosk - בדיקת תאימות Windows"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Check-KioskSupport.ps1"""

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "הפעלת SaferKiosk"; Flags: postinstall nowait skipifsilent
