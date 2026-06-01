; Inno Setup script for MoveToVirtualDesktop.

#define MyAppName "Move To Virtual Desktop"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Ken Warner"
#define MyAppURL "https://www.kenwarner.com/"
#define MyAppExeName "MoveToVirtualDesktop.exe"
#define MyAppIconName "Assets\MoveToVirtualDesktop.ico"
#define MyAppUserModelID "MoveToVirtualDesktop"

[Setup]
AppId={{1F949D27-36E0-4535-A56C-6AE206472423}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DisableDirPage=yes
UninstallDisplayIcon={app}\{#MyAppIconName}
SetupIconFile=MoveToVirtualDesktop\Assets\MoveToVirtualDesktop.ico
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=installer
OutputBaseFilename=MoveToVirtualDesktopSetup
Compression=lzma
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "MoveToVirtualDesktop\bin\Release\net10.0-windows10.0.22000.0\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Tasks]
Name: startup; Description: "Automatically start on login"; GroupDescription: "{cm:AdditionalIcons}"

[Icons]
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppIconName}"; AppUserModelID: "{#MyAppUserModelID}"; Tasks: startup
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppIconName}"; AppUserModelID: "{#MyAppUserModelID}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
