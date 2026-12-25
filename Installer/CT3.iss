#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif
#define MyAppName "CT3"
#define MyAppExe "CT3.exe"

[Setup]
; AppId identifica a esta aplicación en Windows. No lo cambies una vez publicado.
AppId={{8F3B6A52-4C1E-4D7A-9B0A-5E2C7D91A3F4}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
; Lo que aparece como "Editor" en Programas y características. Cámbialo si quieres.
AppPublisher=Junior Ramos
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Instalación por usuario: no pide administrador.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=CT3-Setup-{#MyAppVersion}
SetupIconFile=..\src\Engine.UI\Assets\icon.ico
UninstallDisplayIcon={app}\{#MyAppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; Flags: unchecked
Name: "autostart"; Description: "Iniciar CT3 con Windows (en la bandeja del sistema)"

[Files]
Source: "..\publish\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Restos de cuando la aplicación se llamaba ControllerEngine.
Type: files; Name: "{app}\ControllerEngine.exe"
Type: files; Name: "{autoprograms}\ControllerEngine.lnk"
Type: files; Name: "{autodesktop}\ControllerEngine.lnk"

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Registry]
; Es la misma entrada que usa la opción "Iniciar con Windows" del menú de la bandeja.
; En una actualización silenciosa no se toca, para respetar lo que hayas elegido.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "CT3"; ValueData: """{app}\{#MyAppExe}"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart; Check: not IsUpdate

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "Abrir CT3"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#MyAppExe}"; Flags: nowait; Check: IsUpdate

[Code]
const
  NL = #13#10;
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

procedure StopRunningApp();
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#MyAppExe} /IM ControllerEngine.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InitializeSetup(): Boolean;
var
  Missing: String;
begin
  Result := True;
  Missing := '';

  if not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\ViGEmBus') then
    Missing := Missing + NL + ' - ViGEmBus (crea el mando virtual Xbox 360)';
  if not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\HidHide') then
    Missing := Missing + NL + ' - HidHide (oculta el mando físico para evitar la doble entrada)';

  if (Missing <> '') and (not WizardSilent) then
    MsgBox('CT3 necesita estos controladores, que no se encontraron en este equipo:' + Missing +
           NL + NL + 'Instala CT3 y abre su pestaña "Componentes": los descarga por ti si aceptas.', mbInformation, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningApp();  // cierra la copia que esté en la bandeja, si la hay
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Con el nombre anterior, el inicio con Windows apuntaba a un .exe que ya no existe.
  if (CurStep = ssPostInstall) and RegValueExists(HKCU, RunKey, 'ControllerEngine') then
  begin
    RegDeleteValue(HKCU, RunKey, 'ControllerEngine');
    if IsUpdate then
      RegWriteStringValue(HKCU, RunKey, 'CT3', '"' + ExpandConstant('{app}\{#MyAppExe}') + '" --minimized');
  end;

  if (CurStep = ssPostInstall) and (not WizardSilent) and
     RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\HidHide') then
    MsgBox('Último paso para evitar la doble entrada:' + NL + NL +
           'abre HidHide Configuration Client, ve a la pestaña "Applications" y agrega esta ruta:' +
           NL + NL + ExpandConstant('{app}\{#MyAppExe}'), mbInformation, MB_OK);
end;

function InitializeUninstall(): Boolean;
begin
  StopRunningApp();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKCU, RunKey, 'CT3');
    if (not UninstallSilent) and
       (MsgBox('¿Quieres borrar también tu configuración (zonas muertas, curvas y remapeos)?',
               mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    begin
      DelTree(ExpandConstant('{userappdata}\CT3'), True, True, True);
      DelTree(ExpandConstant('{userappdata}\ControllerEngine'), True, True, True);
    end;
  end;
end;