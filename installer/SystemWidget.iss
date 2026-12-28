#define MyAppName "System Monitor"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "System Monitor"
#define MyAppExeName "SystemWidget.exe"

[Setup]
AppId={{8D4F6A2E-1B9C-4E7A-9D31-5A2F8C1E4B09}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=output
OutputBaseFilename=SystemMonitor-Setup-{#MyAppVersion}
SetupIconFile=..\Assets\app-icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
DisableProgramGroupPage=yes

[Languages]
Name: "ukrainian"; MessagesFile: "compiler:Languages\Ukrainian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "installpawnio"; Description: "Встановити драйвер сенсорів PawnIO (потрібен для температур CPU та кулерів)"; GroupDescription: "Компоненти:"; Flags: checkedonce
Name: "autostart"; Description: "Запускати автоматично з Windows (без запиту UAC)"; GroupDescription: "Додатково:"; Flags: unchecked

[Files]
Source: "stage\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "redist\PawnIO_setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: installpawnio

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Видалити {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\PawnIO_setup.exe"; Parameters: "-install -silent"; StatusMsg: "Встановлення драйвера сенсорів PawnIO..."; Flags: waituntilterminated runhidden; Tasks: installpawnio; Check: not IsPawnIOInstalled
Filename: "schtasks.exe"; Parameters: "/Create /TN ""SystemWidgetAutoStart"" /TR ""\""{app}\{#MyAppExeName}\"""" /SC ONLOGON /RL HIGHEST /F"; StatusMsg: "Налаштування автозапуску..."; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent shellexec

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""SystemWidgetAutoStart"" /F"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveAutoStartTask"

[Code]
function IsPawnIOInstalled(): Boolean;
begin
  Result := RegKeyExists(HKEY_LOCAL_MACHINE, 'SYSTEM\CurrentControlSet\Services\PawnIO');
end;
