; 静屏 Inno Setup 安装脚本
; 需要 Inno Setup 6.3 或更高版本；脚本按 UTF-8 保存。
;
; 一般通过仓库根目录的 build-installer.ps1 调用，并传入：
;   /DAppVersion=<版本>
;   /DVersionInfoVersion=<四段版本>
;   /DInstallerSource=<build.ps1 生成的 QuietScreen 目录>
;   /DOutputDir=<安装程序输出目录>

#define AppName "静屏"

#ifndef AppVersion
  #define AppVersion "0.2.0.preview"
#endif

#ifndef VersionInfoVersion
  #define VersionInfoVersion "0.2.0.61128"
#endif

#ifndef InstallerSource
  #define InstallerSource "..\outputs\QuietScreen"
#endif

#ifndef OutputDir
  #define OutputDir "..\outputs"
#endif

[Setup]
; AppId 一旦发布就不能修改，否则新版本无法识别为同一应用的升级。
AppId={{C10DEE10-80C3-4020-A043-0CD6ED9DB7AB}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=静屏
DefaultDirName={autopf}\QuietScreen
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
OutputDir={#OutputDir}
OutputBaseFilename=静屏-安装程序-{#AppVersion}
SetupIconFile=..\assets\AppIcon.ico
UninstallDisplayIcon={app}\静屏.exe
UninstallDisplayName={#AppName} {#AppVersion}
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
WizardSizePercent=110
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
VersionInfoVersion={#VersionInfoVersion}
VersionInfoCompany=静屏
VersionInfoDescription={#AppName} 安装程序
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#VersionInfoVersion}
VersionInfoProductTextVersion={#AppVersion}
CloseApplications=no
RestartApplications=no
SetupLogging=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes
ShowLanguageDialog=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#InstallerSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\静屏"; Filename: "{app}\静屏.exe"; WorkingDir: "{app}"; Comment: "打开静屏设置和后台服务"
Name: "{group}\静屏设置"; Filename: "{app}\Settings\静屏设置.exe"; WorkingDir: "{app}\Settings"; Comment: "管理场景库和静屏设置"
Name: "{autodesktop}\静屏"; Filename: "{app}\静屏.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\静屏.exe"; Description: "运行静屏"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: dirifempty; Name: "{app}\Settings"
Type: dirifempty; Name: "{app}"

[Code]
const
  RunKeyPath = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValueName = 'QuietScreen';

function InitializeSetup(): Boolean;
var
  Installed: Cardinal;
  ErrorCode: Integer;
begin
  Result := True;
  { 设置端是未打包的 WinUI 3 应用，需要系统 VC++ 2015-2022 x64 运行库。 }
  if (not RegQueryDWordValue(
      HKLM64,
      'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64',
      'Installed',
      Installed)) or (Installed <> 1) then
  begin
    if MsgBox(
      '静屏设置需要 Microsoft Visual C++ 2015-2022 运行库（x64）。' + #13#10#13#10 +
      '是否打开官方下载页面？安装运行库后请重新运行本安装程序。',
      mbConfirmation, MB_YESNO) = IDYES then
      ShellExec(
        'open',
        'https://aka.ms/vs/17/release/vc_redist.x64.exe',
        '', '',
        SW_SHOW, ewNoWait, ErrorCode);
    Result := False;
  end;
end;

procedure StopRunningApps;
var
  ResultCode: Integer;
begin
  { 先请求正常关闭，再强制结束仍驻留托盘的进程。 }
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM "静屏设置.exe" /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM "静屏.exe" /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(800);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM "静屏设置.exe" /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM "静屏.exe" /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningApps;
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunValue: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    StopRunningApps;
    Exit;
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    { 只删除指向本安装目录的登录启动项，避免误删用户自行设置的项。 }
    if RegQueryStringValue(HKCU, RunKeyPath, RunValueName, RunValue) and
       (Pos(LowerCase(ExpandConstant('{app}')), LowerCase(RunValue)) > 0) then
      RegDeleteValue(HKCU, RunKeyPath, RunValueName);

    if not UninstallSilent then
    begin
      if MsgBox(
        '是否同时删除场景库、日志和本地设置？' + #13#10 +
        ExpandConstant('{localappdata}\QuietScreen') + #13#10#13#10 +
        '选择“否”将保留这些数据，方便以后重新安装时继续使用。',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(ExpandConstant('{localappdata}\QuietScreen'), True, True, True);
    end;
  end;
end;
