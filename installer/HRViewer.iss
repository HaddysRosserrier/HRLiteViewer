; Inno Setup script for HR-Viewer.
; Build with installer\build-installer.ps1 (publishes the app, then compiles this script).

#define AppName "HR-Viewer"
#define AppVersion "1.0.0"
#define AppExe "Core.exe"
#define ProgId "HRViewer.File"
#define PublishDir "..\publish"

[Setup]
AppId={{6F3B2C41-8E7A-4D5B-9A1C-2E4F7B8D9C10}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppName}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-user install by default (no admin prompt); user may choose all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=HR-Viewer-Setup-{#AppVersion}
SetupIconFile=..\WpfApp1\WpfApp1\Resource\sad_amiyi.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; ProgID used to open files with HR-Viewer.
Root: HKA; Subkey: "Software\Classes\{#ProgId}"; ValueType: string; ValueData: "{#AppName} file"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\{#ProgId}\DefaultIcon"; ValueType: string; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""
; "Open with" entry.
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "{#AppName}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""
; Offer HR-Viewer for each supported type (keep in sync with Utils\SupportedFormats.cs).
#define Ext(e) 'Root: HKA; Subkey: "Software\Classes\' + e + '\OpenWithProgids"; ValueType: none; ValueName: "' + ProgId + '"; Flags: uninsdeletevalue' + NewLine + 'Root: HKA; Subkey: "Software\Classes\Applications\' + AppExe + '\SupportedTypes"; ValueType: string; ValueName: "' + e + '"; ValueData: ""'
#emit Ext(".jpg")
#emit Ext(".jpeg")
#emit Ext(".jfif")
#emit Ext(".png")
#emit Ext(".bmp")
#emit Ext(".tif")
#emit Ext(".tiff")
#emit Ext(".avif")
#emit Ext(".webp")
#emit Ext(".webm")
#emit Ext(".gif")
#emit Ext(".pdf")

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
