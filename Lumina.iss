#define AppName "LUMINA Engine"
#define AppVersion "0.3.2"

[Setup]
AppId={{D12D4F32-8A1B-4B24-B71E-6D8320A4DA29}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=LUMINA
VersionInfoVersion=0.3.2.0
VersionInfoDescription=LUMINA Engine Windows installer
DefaultDirName={localappdata}\Programs\LUMINA Engine
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=installer
OutputBaseFilename=LUMINA-Engine-Setup-v{#AppVersion}
SetupIconFile=assets\lumina.ico
UninstallDisplayIcon={app}\LUMINA.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\LuminaEngine.Native
CloseApplications=no
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
english.InstallMPV=Install MPV player (optional, internet required)
turkish.InstallMPV=MPV oynatıcısını kur (isteğe bağlı, internet gerekir)
english.Restore=Emergency desktop restore
turkish.Restore=Acil masaüstü geri yükleme
english.MediaHelp=Media dependency help
turkish.MediaHelp=Medya gereksinimleri
english.DepsNote=LUMINA works locally. An existing MPV installation is reused. Install MPV only if needed. FFmpeg is optional for thumbnails and video optimization. Your media and settings remain in LocalAppData when updating or uninstalling.
turkish.DepsNote=LUMINA yerel çalışır. Mevcut MPV kurulumu kullanılır. Yalnızca gerekirse MPV kurun. FFmpeg, küçük ön izlemeler ve video optimizasyonu için isteğe bağlıdır. Güncelleme veya kaldırma sırasında medya ve ayarlarınız LocalAppData klasöründe korunur.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "portable\*"; DestDir: "{app}"; Excludes: "*.pdb,MPV_KUR.bat,INSTALL_HELP.txt"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "MPV_KUR.bat"; DestDir: "{app}"; Flags: ignoreversion
Source: "INSTALL_HELP.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\LUMINA Engine"; Filename: "{app}\LUMINA.exe"; WorkingDir: "{app}"
Name: "{group}\{cm:Restore}"; Filename: "{app}\LUMINA.exe"; Parameters: "--restore"; WorkingDir: "{app}"
Name: "{group}\{cm:InstallMPV}"; Filename: "{cmd}"; Parameters: "/D /C ""{app}\MPV_KUR.bat"""; WorkingDir: "{app}"
Name: "{group}\{cm:MediaHelp}"; Filename: "{app}\INSTALL_HELP.txt"
Name: "{autodesktop}\LUMINA Engine"; Filename: "{app}\LUMINA.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{cmd}"; Parameters: "/D /C ""{app}\MPV_KUR.bat"""; WorkingDir: "{app}"; Description: "{cm:InstallMPV}"; Flags: postinstall unchecked skipifsilent waituntilterminated
Filename: "{app}\LUMINA.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  RunValue: String;
begin
  { Preserve an existing opt-in startup setting, but do not enable it for new installs. }
  if CurStep = ssPostInstall then begin
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
      'LUMINA Engine Native', RunValue) then begin
      if Pos('lumina.exe', Lowercase(RunValue)) > 0 then
        RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
          'LUMINA Engine Native', '"' + ExpandConstant('{app}\LUMINA.exe') + '" --tray');
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunValue: String;
  AppExe: String;
begin
  if CurUninstallStep = usUninstall then begin
    AppExe := ExpandConstant('{app}\LUMINA.exe');
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
      'LUMINA Engine Native', RunValue) then begin
      if Pos(Lowercase('"' + AppExe + '"'), Lowercase(RunValue)) = 1 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'LUMINA Engine Native');
    end;
  end;
end;
