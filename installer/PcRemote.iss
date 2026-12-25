#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppName "PC távirányító"
#define AppExe "PcRemote.Agent.exe"
#define PublishDir "..\agent\PcRemote.Agent\bin\publish\win-x64"
#define FirewallRule "PcRemote Agent (TCP 47800)"
#define FirewallBlockRule "PcRemote Agent (block public, domain)"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
AppId={{6A1F2B7C-3D4E-4F50-9A61-7B8C9D0E1F23}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Horzse Krisztián
DefaultDirName={autopf}\PcRemote
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; A 22000-es buildszám a Windows 11 első kiadásának felel meg. Régebbi rendszeren a telepítő nem indul el.
MinVersion=10.0.22000
OutputDir=Output
OutputBaseFilename=PcRemoteSetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\agent\PcRemote.Agent\Resources\app.ico
; A telepítő és az ügynök ugyanazt a PcRemoteAgent mutexnevet használja. Ha fut az ügynök, a telepítő a felhasználótól
; kéri annak bezárását.
AppMutex=PcRemoteAgent
CloseApplications=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
; Az automatikus indítás a telepítést jóváhagyó felhasználó HKCU Run kulcsába kerül. Ha másik rendszergazda hagyja jóvá
; az UAC-t, a saját fiókban külön be kell kapcsolni.
UsedUserAreasWarning=no

[Languages]
Name: "hungarian"; MessagesFile: "compiler:Languages\Hungarian.isl"

[Tasks]
Name: "autostart"; Description: "Indítás a Windows-zal (bejelentkezéskor)"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{#AppName} eltávolítása"; Filename: "{uninstallexe}"

[Registry]
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "PcRemote"; ValueData: """{app}\{#AppExe}"""; Tasks: autostart

[Run]
; Telepítéskor töröljük az esetleges régi szabályt, majd csak Magánhálózatra engedélyezzük a 47800-as TCP-portot, és a
; szabályt az ügynök exe-jéhez kötjük.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallRule}"""; Flags: runhidden; StatusMsg: "Tűzfal-szabály beállítása…"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""{#FirewallRule}"" dir=in action=allow protocol=TCP localport=47800 profile=private program=""{app}\{#AppExe}"" enable=yes"; Flags: runhidden; StatusMsg: "Tűzfal-szabály beállítása…"
; A Nyilvános és Tartományi profilokon külön tiltó szabály zárja le az ügynököt. Ez akkor is erősebb marad, ha a Windows
; később általános engedélyező szabályt hozna létre.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallBlockRule}"""; Flags: runhidden; StatusMsg: "Tűzfal-szabály beállítása…"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""{#FirewallBlockRule}"" dir=in action=block profile=public,domain program=""{app}\{#AppExe}"" enable=yes"; Flags: runhidden; StatusMsg: "Tűzfal-szabály beállítása…"
Filename: "{app}\{#AppExe}"; Description: "A PC távirányító indítása"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallRule}"""; Flags: runhidden; RunOnceId: "DeleteFirewallRule"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallBlockRule}"""; Flags: runhidden; RunOnceId: "DeleteFirewallBlockRule"

[Code]
// Eltávolításkor csak akkor töröljük a Run-bejegyzést, ha az erre a telepítési mappára mutat. Egy másik, például
// fejlesztői példány bejegyzését nem bántjuk.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usPostUninstall then
    if RegQueryStringValue(HKEY_CURRENT_USER, '{#RunKey}', 'PcRemote', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKEY_CURRENT_USER, '{#RunKey}', 'PcRemote');
end;
