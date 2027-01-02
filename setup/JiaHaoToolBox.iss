; 嘉豪工具箱 安装包脚本（Inno Setup 6）
; 编译："%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" setup\JiaHaoToolBox.iss
; 与 WiX 版 MSI 的区别：PrivilegesRequired=lowest，全程不碰 C:\WINDOWS\Installer，
; 在本机这种受限的管理员令牌下也能直接双击安装。
#define MyAppName "嘉豪工具箱"
#define MyAppVersion "2.0.1"
#define MyAppExeName "JiaHaoToolBox.exe"
#ifndef MyOutName
#define MyOutName "JiaHaoToolBox-Setup-1.9.2"
#endif

[Setup]
AppId={{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} 正式版 V2.0.1 (V3.7-260814-R56)
AppPublisher={#MyAppName}
AppPublisherURL=https://github.com/Smart-Paocai/VioletToolBox
AppSupportURL=https://github.com/Smart-Paocai/VioletToolBox
AppUpdatesURL=https://github.com/xiejiahao111227/JiaHaoToolBox/releases
DefaultDirName={localappdata}\Programs\JiaHaoToolBox
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ShowLanguageDialog=no
LicenseFile=license.rtf
OutputDir=..\out
OutputBaseFilename={#MyOutName}
SetupIconFile=..\JiaHaoToolBox\JiaHaoToolBox.ico
VersionInfoVersion=2.0.1
VersionInfoProductVersion=2.0.1
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
MinVersion=6.1sp1
; 静默升级时安装目录里的 adb.exe / fastboot.exe 往往还在后台跑（设备检测会起 adb server）。
; 交给 RestartManager 会在静默模式下直接 Abort 回滚，所以改由 [Code] 主动结束目录内进程。
CloseApplications=no
RestartApplications=no

[Languages]
; 安装向导必须是中文：Inno Setup 只自带英文 Default.isl，简体中文是官方翻译（6.5.0+ 消息集），
; 随仓库一起放进来，免得换台机器打包就得去 jrsoftware.org 现下。
; 只挂一种语言时 Inno 不会再弹语言选择框，ShowLanguageDialog=no 只是把这件事写死。
Name: "chinesesimplified"; MessagesFile: "languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "正式版 V2.0.1 / V3.7-260814-R56"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
const
  SYNCHRONIZE = $00100000;

function OpenProcess(dwDesiredAccess: DWORD; bInheritHandle: BOOL; dwProcessId: DWORD): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(hHandle: THandle; dwMilliseconds: DWORD): DWORD;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(hObject: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

// 应用内更新启动本核心时传入 /updatefrom=<旧进程 PID>；先等它退出（最多 20 秒）
function UpdatingAppPid: Integer;
begin
  Result := StrToIntDef(ExpandConstant('{param:updatefrom|0}'), 0);
end;

// 结束所有从安装目录启动的进程（主程序、platform-tools 的 adb/fastboot、scrcpy 等），
// 只结束路径位于 {app} 下的，别的目录里的同名进程不动。
procedure KillInstalledProcesses;
var
  AppDir: String;
  ResultCode: Integer;
begin
  AppDir := AddBackslash(ExpandConstant('{app}'));
  StringChangeEx(AppDir, '''', '''''', True);
  Exec('powershell.exe',
    '-NoProfile -NonInteractive -Command "Get-CimInstance Win32_Process | ' +
    'Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith(''' + AppDir + ''', [StringComparison]::OrdinalIgnoreCase) } | ' +
    'ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Handle: THandle;
begin
  if CurStep <> ssInstall then Exit;
  if UpdatingAppPid > 0 then
  begin
    Handle := OpenProcess(SYNCHRONIZE, False, UpdatingAppPid);
    if Handle <> 0 then
    begin
      WaitForSingleObject(Handle, 20000);
      CloseHandle(Handle);
    end;
  end;
  KillInstalledProcesses;
end;
