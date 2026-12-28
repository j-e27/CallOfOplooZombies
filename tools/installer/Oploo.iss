#include "release.iss"
[Setup]
#ifdef PublisherSigning
SignTool=Oploo
SignedUninstaller=yes
#endif
AppId={{1A6F720D-3427-4DCF-9F3E-E714CD82E393}
AppName=Call of Oploo Zombies
AppVersion={#Release}
VersionInfoVersion={#Release}.0
AppPublisher=Call of Oploo Zombies
DefaultDirName={localappdata}\Programs\Call of Oploo Zombies
DisableDirPage=auto
UsePreviousAppDir=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\Oploo Launcher.exe
OutputDir={#ReleaseDir}
OutputBaseFilename=Oploo-Setup-{#Release}
SetupIconFile={#Stage}\Game.ico
Compression=zip/6
SolidCompression=no
WizardStyle=modern dark hidebevels
WizardBackColor=#0b1019
WizardImageFile={#Art}\wizard.png
WizardSmallImageFile={#Art}\sign.png
WizardImageBackColor=#06080c
WizardSmallImageBackColor=#0b1019
DisableProgramGroupPage=yes
DisableReadyPage=yes
CloseApplications=yes
RestartApplications=no
CreateUninstallRegKey=not IsProbe
[Messages]
SetupWindowTitle=%1
WizardSelectDir=Choose a folder
SelectDirDesc=Where do you want to install the game?
SelectDirLabel3=The standard folder works for most people. Updates always use the folder you choose here.
SelectDirBrowseLabel=Use Browse to pick another folder.
WizardSelectTasks=Shortcut
SelectTasksDesc=The game is always added to the Start menu.
SelectTasksLabel2=Do you also want an icon on your desktop?
WizardInstalling=Installing version {#Release}
InstallingLabel=Your save and settings stay as they are.
FinishedHeadingLabel=Ready to play
FinishedLabel=[name] is installed. You can start it from the Start menu.
ClickFinish=
[Tasks]
Name: "desktop"; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "{#Stage}\player\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#Stage}\Oploo Launcher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Stage}\version.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\Call of Oploo Zombies"; Filename: "{app}\Oploo Launcher.exe"; Check: not IsProbe
Name: "{autodesktop}\Call of Oploo Zombies"; Filename: "{app}\Oploo Launcher.exe"; Tasks: desktop; Check: not IsProbe
[Run]
Filename: "{app}\Call of Oploo Zombies.exe"; Parameters: "-oplooTest -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile ""{app}\resume-test.log"""; WorkingDir: "{app}"; Flags: runhidden waituntilterminated; Check: ShouldTestResume
Filename: "{app}\Call of Oploo Zombies.exe"; WorkingDir: "{app}"; Flags: nowait; Check: ShouldResumeGame
Filename: "{app}\Oploo Launcher.exe"; Description: "Open the launcher"; Flags: postinstall nowait skipifsilent
[Code]
function IsProbe: Boolean;
begin
  Result := ExpandConstant('{param:OPLOOTEST|0}') = '1';
end;

function ShouldTestResume: Boolean;
begin
  Result := IsProbe and (ExpandConstant('{param:OPLOORESUME|0}') = '1');
end;

function ShouldResumeGame: Boolean;
begin
  Result := (not IsProbe) and (ExpandConstant('{param:OPLOORESUME|0}') = '1');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Current: AnsiString;
  Installed, Incoming: Int64;
begin
  Result := '';
  if LoadStringFromFile(ExpandConstant('{app}\version.txt'), Current) then
    if StrToVersion(Trim(String(Current)), Installed) and StrToVersion('{#Release}', Incoming) then
      if ComparePackedVersion(Installed, Incoming) > 0 then
        Result := 'A newer release is already installed. Open the launcher to check for updates.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Feed: String;
begin
  #if !WithFeed
  if (CurStep = ssPostInstall) and not IsProbe then begin
    Feed := ExpandConstant('{src}\latest.oploo');
    if FileExists(Feed) and not RegValueExists(HKCU, 'Software\CallOfOplooZombies', 'UpdateSource') then
      RegWriteStringValue(HKCU, 'Software\CallOfOplooZombies', 'UpdateSource', Feed);
  end;
  #endif
end;
