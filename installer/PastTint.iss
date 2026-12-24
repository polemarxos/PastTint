; Inno Setup for PastTint.
; At the start it asks: install only for me (no administrator, in %LOCALAPPDATA%\Programs, the default)
; or for all users (administrator, in Program Files). Command line: /CURRENTUSER or /ALLUSERS.
; The app updates itself by replacing its files in this folder (it downloads the portable release file
; by its exact name, never the Setup), so in an all-users install the folder is made writable for users.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

[Setup]
AppId={{9783A09F-E8ED-48EA-85D4-2A9717F18E88}
AppName=PastTint
AppVersion={#AppVersion}
AppVerName=PastTint {#AppVersion}
AppPublisher=polemarxos
AppPublisherURL=https://polemarxos.github.io/app/pasttint/
AppSupportURL=https://github.com/polemarxos/PastTint/issues
DefaultDirName={autopf}\PastTint
DefaultGroupName=PastTint
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
UsePreviousPrivileges=yes
OutputDir=..\dist
OutputBaseFilename=PastTint-Setup-{#AppVersion}
SetupIconFile=..\PastTint\app.ico
UninstallDisplayIcon={app}\PastTint.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
#if FileExists(CompilerPath + "Languages\Unofficial\Greek.isl")
Name: "greek"; MessagesFile: "compiler:Languages\Unofficial\Greek.isl"
#elif FileExists(CompilerPath + "Languages\Greek.isl")
Name: "greek"; MessagesFile: "compiler:Languages\Greek.isl"
#endif
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Self-update writes here, also in an all-users install.
Name: "{app}"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[UninstallDelete]
; Files the app made itself.
Type: files; Name: "{app}\PastTint*.old*"
Type: files; Name: "{app}\*.old.exe"
Type: filesandordirs; Name: "{app}\tools"

[Icons]
Name: "{group}\PastTint"; Filename: "{app}\PastTint.exe"
Name: "{group}\{cm:UninstallProgram,PastTint}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\PastTint"; Filename: "{app}\PastTint.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PastTint.exe"; Description: "{cm:LaunchProgram,PastTint}"; Flags: nowait postinstall skipifsilent
