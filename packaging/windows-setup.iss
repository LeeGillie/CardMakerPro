; The Windows installer, made with Inno Setup 6 (https://jrsoftware.org/isinfo.php) from an unpacked release zip:
;
;   iscc /DVersion=0.1.1 /DRid=win-x64 /DSource=C:\unzipped\CardMakerPro /O"C:\out" packaging\windows-setup.iss
;
; It installs for the current user only, so there is no administrator prompt and the program can go
; on updating itself in place. AppId must never change: it is how a newer Setup finds this one, and
; FileTypes.cs keeps the version shown in Windows' list of apps right after an in-place update.

#ifndef Version
  #error Version is missing, e.g. /DVersion=0.1.1
#endif
#ifndef Rid
  #define Rid "win-x64"
#endif

[Setup]
AppId={{7D0E6B1C-5B1F-4B0E-9C0A-2F6C1D5A8E43}
AppName=Card Maker Pro
AppVersion={#Version}
AppVerName=Card Maker Pro {#Version}
AppPublisher=Isotope NW
AppPublisherURL=https://github.com/LeeGillie/CardMakerPro
AppSupportURL=https://github.com/LeeGillie/CardMakerPro/issues
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\Card Maker Pro
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableWelcomePage=no
#if Rid == "win-x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif Rid == "win-arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#endif
MinVersion=10.0
SetupIconFile=..\src\CardMakerPro\Assets\cardmakerpro.ico
UninstallDisplayIcon={app}\CardMakerPro.exe
UninstallDisplayName=Card Maker Pro
OutputBaseFilename=CardMakerPro-{#Version}-{#Rid}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Tasks]
Name: desktopicon; Description: "Put a shortcut on the desktop"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Card Maker Pro"; Filename: "{app}\CardMakerPro.exe"; Comment: "Design photo-quality cards for the WeCreat Lumos Ultra"
Name: "{autodesktop}\Card Maker Pro"; Filename: "{app}\CardMakerPro.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\CardMakerPro.exe"; Description: "Start Card Maker Pro"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Windows stops opening .cardtray files with the program.
Filename: "{app}\CardMakerPro.exe"; Parameters: "--unregister"; Flags: runhidden; RunOnceId: "Unregister"

[UninstallDelete]
; What an in-place update can leave. Files the user added to the folder are kept.
Type: files; Name: "{app}\*.cardmaker-old*"
