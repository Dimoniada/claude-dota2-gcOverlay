;------------------------------------------------------------------------------
;   Dota2 gcOverlay installer (Inno Setup 7)
;   Build with build\build-release.ps1, which passes /DAppVersion from Directory.Build.props.
;------------------------------------------------------------------------------
#ifndef AppVersion
  #define AppVersion "1.0"
#endif

#define APP_ID "{{6F2B8D41-3C7A-4E59-9B1D-2A8E5C7F0D34}"  ;(note, the beginning is '{{' to escape single '{')
#define APP_NAME "gcOverlay"
#define APP_INFO "Dota2 gcOverlay"
#define APP_EXE "gcOverlay.exe"
#define APP_MUTEX "gcOverlay.SingleInstance"
#define APP_INSTALLER_NAME ("gcOverlay-Setup-" + AppVersion)
#define APP_UNINSTALLER_NAME ("Uninstaller_" + APP_NAME)
#define PUBLISHER "Dimoniada"
#define URL "https://github.com/Dimoniada/claude-dota2-gcOverlay"
#define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"
#define HKCU_UNINSTALLER ("Software\Microsoft\Windows\CurrentVersion\Uninstall\" + APP_ID + "_is1")
#define SOURCE_DIR "..\artifacts\app"
#define SETTINGS_DIR "{userappdata}\gcOverlay"
#define LOGS_DIR "{localappdata}\gcOverlay"

;------------------------------------------------------------------------------
;   Setup parameters
;------------------------------------------------------------------------------
[Setup]
AppId={#APP_ID}
AppName={#APP_INFO}
AppVersion={#AppVersion}
AppVerName={#APP_INFO} {#AppVersion}
VersionInfoVersion={#AppVersion}.0.0
VersionInfoDescription={#APP_INFO} Setup
VersionInfoProductName={#APP_INFO}
VersionInfoProductTextVersion={#AppVersion}
AppPublisher={#PUBLISHER}
AppCopyright={#PUBLISHER}
AppPublisherURL={#URL}
AppSupportURL={#URL}
AppUpdatesURL={#URL}/releases
; Per user, no admin rights: installs into %LocalAppData%\Programs\gcOverlay
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#APP_NAME}
DisableProgramGroupPage=yes
DefaultGroupName={#APP_INFO}
; Windows 10/11, 64-bit only
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Code signing: build-release.ps1 passes /DSIGN and the "certum" sign tool when a certificate is given
#ifdef SIGN
SignTool=certum
SignedUninstaller=yes
#endif
; Same dark look as the app: forced dark mode, Polar style, the options window's background color
WizardStyle=modern dark polar
WizardBackColor=#161b21
; The directory where the compiled setup is written
OutputDir=..\artifacts\installer
OutputBaseFilename={#APP_INSTALLER_NAME}
SetupIconFile=..\src\GcOverlay.App\Assets\app.ico
UninstallDisplayIcon={app}\{#APP_EXE}
UninstallDisplayName={#APP_INFO} {#AppVersion}
; A running copy is closed through Restart Manager before its files are replaced
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no
SetupLogging=yes
UninstallLogging=yes
Compression=lzma2/max
SolidCompression=yes

[Languages]
; English only in v1.0; more languages come in v1.1
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
TaskStartup=Start {#APP_INFO} with Windows
TaskDesktopIcon=Create a desktop shortcut
LaunchAfterInstall=Start {#APP_INFO} now
AskDeleteSettings=Also delete your {#APP_INFO} settings and logs?%n%nChoose No if you plan to install it again and want to keep your keys and options.

[Tasks]
Name: "startup"; Description: "{cm:TaskStartup}"
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; Flags: unchecked

[Files]
; The self-contained app: exe plus score weights, UI strings and support links next to it
Source: "{#SOURCE_DIR}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#APP_INFO}"; Filename: "{app}\{#APP_EXE}"
Name: "{autodesktop}\{#APP_INFO}"; Filename: "{app}\{#APP_EXE}"; Tasks: desktopicon

[Registry]
; "Start with Windows": the same per-user Run entry the options checkbox controls
Root: HKCU; Subkey: "{#RUN_KEY}"; ValueType: string; ValueName: "{#APP_NAME}"; ValueData: """{app}\{#APP_EXE}"" --autostart"; Flags: uninsdeletevalue; Tasks: startup
Root: HKCU; Subkey: "{#RUN_KEY}"; ValueType: none; ValueName: "{#APP_NAME}"; Flags: deletevalue; Tasks: not startup

[Run]
; Renaming uninstaller (default uninstaller name related to AppID); a signed uninstaller keeps its texts in unins000.msg, which must be renamed with it
Filename: {cmd}; Parameters: "/c move /Y ""{app}\unins000.exe"" ""{app}\{#APP_UNINSTALLER_NAME}.exe"" & move /Y ""{app}\unins000.dat"" ""{app}\{#APP_UNINSTALLER_NAME}.dat"" & if exist ""{app}\unins000.msg"" move /Y ""{app}\unins000.msg"" ""{app}\{#APP_UNINSTALLER_NAME}.msg"""; Flags: runhidden
; Run after successful installation
Filename: "{app}\{#APP_EXE}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; The install log is copied in after setup, so the uninstaller does not know it
Type: files; Name: "{app}\install_log.txt"
Type: dirifempty; Name: "{app}"

[UninstallRun]
; Remove the game data feed (GSI config) from Dota's folder
Filename: "{app}\{#APP_EXE}"; Parameters: "--remove-feed"; RunOnceId: "RemoveFeed"; Flags: runhidden waituntilterminated

[Code]
var
  deleteSettings: Boolean;

procedure curStepChanged(curStep: TSetupStep);
begin
  if curStep = ssPostInstall then begin
    // The uninstaller was renamed in [Run]; point Windows' "Installed apps" entry at it
    regWriteStringValue(HKEY_CURRENT_USER, expandConstant('{#HKCU_UNINSTALLER}'), 'UninstallString', '"' + expandConstant('{app}\{#APP_UNINSTALLER_NAME}.exe') + '"');
    regWriteStringValue(HKEY_CURRENT_USER, expandConstant('{#HKCU_UNINSTALLER}'), 'QuietUninstallString', '"' + expandConstant('{app}\{#APP_UNINSTALLER_NAME}.exe') + '" /SILENT');
  end;
end;

procedure deinitializeSetup();
begin
  try
    copyFile(expandConstant('{log}'), expandConstant('{app}\install_log.txt'), false);
  except
  end;
end;

//Uninstall section
function initializeUninstall(): Boolean;
var
  resultCode: Integer;
begin
  // Close the running tray app (it keeps no unsaved data) so its files can be removed
  if checkForMutexes('{#APP_MUTEX}') then begin
    exec(expandConstant('{sys}\taskkill.exe'), '/IM {#APP_EXE} /F', '', SW_HIDE, ewWaitUntilTerminated, resultCode);
    sleep(500);
  end;
  result := true;
end;

procedure curUninstallStepChanged(curUninstallStep: TUninstallStep);
begin
  if curUninstallStep = usUninstall then begin
    // "Start with Windows" may have been turned on later in Options, which writes the same value
    regDeleteValue(HKEY_CURRENT_USER, '{#RUN_KEY}', '{#APP_NAME}');
    deleteSettings := (not uninstallSilent()) and
      (msgBox(expandConstant('{cm:AskDeleteSettings}'), mbConfirmation, MB_YESNO) = IDYES);
  end
  else if curUninstallStep = usPostUninstall then begin
    if deleteSettings then begin
      delTree(expandConstant('{#SETTINGS_DIR}'), true, true, true);
      delTree(expandConstant('{#LOGS_DIR}'), true, true, true);
    end;
  end;
end;
