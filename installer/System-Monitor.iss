[Setup]
AppName=System Monitor
AppVersion=1.0.0
AppPublisher=Mahdi Koushki
DefaultDirName={autopf}\System Monitor
DefaultGroupName=System Monitor
SetupIconFile=..\SystemMonitor\Assets\app.ico
UninstallDisplayIcon={app}\System-Monitor.exe
OutputDir=Output
OutputBaseFilename=System-Monitor-Setup-1.0.0
Compression=lzma
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\SystemMonitor\bin\Release\System-Monitor.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\SystemMonitor\bin\Release\System-Monitor.exe.config"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\System Monitor"; Filename: "{app}\System-Monitor.exe"
Name: "{autodesktop}\System Monitor"; Filename: "{app}\System-Monitor.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\System-Monitor.exe"; Description: "Launch System Monitor"; Flags: nowait postinstall skipifsilent