; PassSecure2 - instalador Windows (Inno Setup 6)
; Gerar: build-installer.bat  (ou: ISCC.exe installer\PassSecure2.iss)
; Entrada: publish\PassSecure2.exe (self-contained, single-file, win-x64)

#define AppName      "PassSecure"
#define AppExeName   "PassSecure2.exe"
#define AppVersion   "0.9.2-beta"
#define AppNumVer    "0.9.2.0"
#define AppPublisher "ElChefZ"

[Setup]
; AppId fixo: NUNCA mudar, senão o Windows trata como outro programa e as atualizações duplicam.
AppId={{6F3C2A41-8E5B-4D7A-9C1F-2B7E5A9D3C10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppNumVer}
VersionInfoProductName={#AppName}
VersionInfoCopyright=Copyright 2026 {#AppPublisher}
; Instala só para o usuário atual (sem pedir administrador); o usuário pode escolher "todos os usuários".
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\PassSecure
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\release
OutputBaseFilename=PassSecure-Setup-{#AppVersion}-win-x64
SetupIconFile=..\src\PassSecure2.App\Assets\passsecure.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
LicenseFile=..\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; O app (bandeja) é fechado pelo [Code] abaixo antes de instalar/atualizar/desinstalar.
CloseApplications=no
RestartApplications=no

[Languages]
Name: "en";   MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "es";   MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
ptbr.AutoStart=Iniciar o PassSecure com o Windows (ícone na bandeja)
en.AutoStart=Start PassSecure with Windows (tray icon)
es.AutoStart=Iniciar PassSecure con Windows (icono en la bandeja)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart";   Description: "{cm:AutoStart}";         GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\{#AppExeName}";        DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE";                      DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md";       DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*";                   DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#AppName}";                   Filename: "{app}\{#AppExeName}"
Name: "{autoprograms}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}";                    Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; Mesmo valor que o app usa no menu "Iniciar com o Windows" (TrayController.RunValue).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PassSecure2"; ValueData: """{app}\{#AppExeName}"" --tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Só remove a pasta do programa. NÃO apaga %LOCALAPPDATA%\PassSecure2 (identidade do aparelho
; e log de auditoria) nem toca nas pastas protegidas pelo usuário.
Type: dirifempty; Name: "{app}"

[Code]
const
  AppMutexName = 'Local\PassSecure2.SingleInstance';

// Fecha o PassSecure que estiver aberto (fica na bandeja). Pergunta antes, exceto em modo silencioso.
// Arquivos temporários de uma operação interrompida (*.pss.tmp) são limpos pelo próprio app.
function CloseRunningApp(Silent: Boolean): Boolean;
var
  RC, I: Integer;
begin
  Result := True;
  if not CheckForMutexes(AppMutexName) then Exit;
  if not Silent then
    if MsgBox('O PassSecure está aberto (ícone de escudo na bandeja). Ele será fechado para continuar.' + #13#10 +
              'Se estiver protegendo ou abrindo uma pasta agora, clique em Cancelar e espere terminar.',
              mbConfirmation, MB_OKCANCEL) <> IDOK then
    begin
      Result := False;
      Exit;
    end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM PassSecure2.exe', '', SW_HIDE, ewWaitUntilTerminated, RC);
  for I := 1 to 15 do
  begin
    if not CheckForMutexes(AppMutexName) then Exit;
    Sleep(200);
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM PassSecure2.exe', '', SW_HIDE, ewWaitUntilTerminated, RC);
  Sleep(800);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseRunningApp(WizardSilent) then
    Result := 'Feche o PassSecure e rode o instalador de novo.';
end;

function InitializeUninstall(): Boolean;
begin
  Result := CloseRunningApp(UninstallSilent);
end;
// Remove o "Iniciar com o Windows" também quando foi ligado pelo próprio app (não pela tarefa do instalador).
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PassSecure2');
end;
