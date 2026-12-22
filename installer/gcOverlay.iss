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
#define LANGUAGE_FILE "{app}\install_language.txt"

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
; Asks for the language first, with Windows' display language (or the previous install's) preselected; silent installs don't ask
ShowLanguageDialog=yes
SetupLogging=yes
UninstallLogging=yes
Compression=lzma2/max
SolidCompression=yes

[Languages]
; Same order as the Language list in Options; the first one is used when Windows' language isn't here
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "ptBR"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"
Name: "zhCN"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Messages]
; The language window: the choice is also the app's first language
en.SelectLanguageLabel=Select the language for the installation and for the first start of {#APP_NAME}. You can change it later in Options.
es.SelectLanguageLabel=Selecciona el idioma para la instalación y el primer inicio de {#APP_NAME}. Puedes cambiarlo más tarde en Opciones.
ptBR.SelectLanguageLabel=Selecione o idioma da instalação e do primeiro início do {#APP_NAME}. Você pode mudá-lo depois nas Opções.
ru.SelectLanguageLabel=Выберите язык для установки и первого запуска {#APP_NAME}. Позже его можно изменить в настройках.
uk.SelectLanguageLabel=Виберіть мову для встановлення та першого запуску {#APP_NAME}. Пізніше її можна змінити в налаштуваннях.
zhCN.SelectLanguageLabel=选择安装和首次启动 {#APP_NAME} 时使用的语言。之后可以在选项中更改。

[CustomMessages]
; The app's own code of each language, saved for its first start (UiLanguage.InstallerChoiceFile)
en.AppLanguage=en
es.AppLanguage=es
ptBR.AppLanguage=pt-BR
ru.AppLanguage=ru
uk.AppLanguage=uk
zhCN.AppLanguage=zh-CN
en.TaskStartup=Start {#APP_INFO} with Windows
en.TaskDesktopIcon=Create a desktop shortcut
en.LaunchAfterInstall=Start {#APP_INFO} now
en.AskDeleteSettings=Also delete your {#APP_INFO} settings and logs?%n%nChoose No if you plan to install it again and want to keep your keys and options.
ru.TaskStartup=Запускать {#APP_INFO} вместе с Windows
ru.TaskDesktopIcon=Создать ярлык на рабочем столе
ru.LaunchAfterInstall=Запустить {#APP_INFO} сейчас
ru.AskDeleteSettings=Удалить также настройки и журналы {#APP_INFO}?%n%nВыберите «Нет», если собираетесь установить его снова и хотите сохранить ключи и настройки.
uk.TaskStartup=Запускати {#APP_INFO} разом із Windows
uk.TaskDesktopIcon=Створити ярлик на робочому столі
uk.LaunchAfterInstall=Запустити {#APP_INFO} зараз
uk.AskDeleteSettings=Видалити також налаштування та журнали {#APP_INFO}?%n%nОберіть «Ні», якщо плануєте встановити його знову й хочете зберегти ключі та налаштування.
es.TaskStartup=Iniciar {#APP_INFO} con Windows
es.TaskDesktopIcon=Crear un acceso directo en el escritorio
es.LaunchAfterInstall=Iniciar {#APP_INFO} ahora
es.AskDeleteSettings=¿Borrar también la configuración y los registros de {#APP_INFO}?%n%nElige No si piensas instalarlo de nuevo y quieres conservar tus claves y opciones.
ptBR.TaskStartup=Iniciar o {#APP_INFO} com o Windows
ptBR.TaskDesktopIcon=Criar um atalho na área de trabalho
ptBR.LaunchAfterInstall=Iniciar o {#APP_INFO} agora
ptBR.AskDeleteSettings=Apagar também as configurações e os registros do {#APP_INFO}?%n%nEscolha Não se pretende instalá-lo de novo e quer manter suas chaves e opções.
zhCN.TaskStartup=开机时启动 {#APP_INFO}
zhCN.TaskDesktopIcon=创建桌面快捷方式
zhCN.LaunchAfterInstall=立即启动 {#APP_INFO}
zhCN.AskDeleteSettings=同时删除 {#APP_INFO} 的设置和日志吗？%n%n如果打算重新安装并保留密钥和选项，请选择“否”。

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
; "Start with Windows": the same per-user Run entry the options checkbox controls. An automatic update leaves it
; alone, so a choice made later in Options is kept.
Root: HKCU; Subkey: "{#RUN_KEY}"; ValueType: string; ValueName: "{#APP_NAME}"; ValueData: """{app}\{#APP_EXE}"" --autostart"; Flags: uninsdeletevalue; Tasks: startup; Check: not IsUpdate
Root: HKCU; Subkey: "{#RUN_KEY}"; ValueType: none; ValueName: "{#APP_NAME}"; Flags: deletevalue; Tasks: not startup; Check: not IsUpdate

[Run]
; Renaming uninstaller (default uninstaller name related to AppID); a signed uninstaller keeps its texts in unins000.msg, which must be renamed with it
Filename: {cmd}; Parameters: "/c move /Y ""{app}\unins000.exe"" ""{app}\{#APP_UNINSTALLER_NAME}.exe"" & move /Y ""{app}\unins000.dat"" ""{app}\{#APP_UNINSTALLER_NAME}.dat"" & if exist ""{app}\unins000.msg"" move /Y ""{app}\unins000.msg"" ""{app}\{#APP_UNINSTALLER_NAME}.msg"""; Flags: runhidden
; Run after successful installation
Filename: "{app}\{#APP_EXE}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent
; After an automatic update (silent, /UPDATE=1): start the new version, which says "Updated to X"
Filename: "{app}\{#APP_EXE}"; Parameters: "--updated"; Flags: nowait; Check: IsUpdate

[UninstallDelete]
; The install log is copied in after setup, so the uninstaller does not know it
Type: files; Name: "{app}\install_log.txt"
Type: files; Name: "{#LANGUAGE_FILE}"
Type: dirifempty; Name: "{app}"

[UninstallRun]
; Remove the game data feed (GSI config) from Dota 2's folder
Filename: "{app}\{#APP_EXE}"; Parameters: "--remove-feed"; RunOnceId: "RemoveFeed"; Flags: runhidden waituntilterminated

[Code]
var
  deleteSettings: Boolean;

// Started by the app's automatic update: gcOverlay-Setup-X.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1
function isUpdate(): Boolean;
begin
  result := expandConstant('{param:UPDATE|0}') = '1';
end;

function initializeSetup(): Boolean;
var
  waited, resultCode: Integer;
begin
  // The app quits right after starting an update; give it up to 15 s, then close it so its files can be replaced
  if isUpdate() then begin
    waited := 0;
    while checkForMutexes('{#APP_MUTEX}') and (waited < 15000) do begin
      sleep(250);
      waited := waited + 250;
    end;
    if checkForMutexes('{#APP_MUTEX}') then
      exec(expandConstant('{sys}\taskkill.exe'), '/IM {#APP_EXE} /F', '', SW_HIDE, ewWaitUntilTerminated, resultCode);
  end;
  result := true;
end;

procedure curStepChanged(curStep: TSetupStep);
begin
  if curStep = ssPostInstall then begin
    // The uninstaller was renamed in [Run]; point Windows' "Installed apps" entry at it
    regWriteStringValue(HKEY_CURRENT_USER, expandConstant('{#HKCU_UNINSTALLER}'), 'UninstallString', '"' + expandConstant('{app}\{#APP_UNINSTALLER_NAME}.exe') + '"');
    regWriteStringValue(HKEY_CURRENT_USER, expandConstant('{#HKCU_UNINSTALLER}'), 'QuietUninstallString', '"' + expandConstant('{app}\{#APP_UNINSTALLER_NAME}.exe') + '" /SILENT');
    // The app starts in this language the first time; later the language set in Options counts
    if not isUpdate() then
      saveStringToFile(expandConstant('{#LANGUAGE_FILE}'), expandConstant('{cm:AppLanguage}'), false);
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
    delTree(expandConstant('{#LOGS_DIR}\ranks'), true, true, true);
  end;
end;
