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
[InstallDelete]
; The stripped player cannot load the unused assemblies from 0.1.24.
; Remove only the obsolete files shipped with the game.
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Buffers.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Collections.Immutable.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.ComponentModel.Composition.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Data.DataSetExtensions.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.EnterpriseServices.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.IO.Compression.FileSystem.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.IO.Compression.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Memory.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Net.Http.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Reflection.Metadata.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Security.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.ServiceModel.Internals.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\System.Transactions.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Burst.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Collections.LowLevel.ILSupport.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Collections.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.InternalAPIEngineBridge.004.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Mathematics.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Networking.Transport.NetcodeInterop.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Profiling.Core.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.RenderPipelines.Core.ShaderLibrary.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.RenderPipelines.ShaderGraph.ShaderGraphLibrary.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.RenderPipelines.Universal.Config.Runtime.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.RenderPipelines.Universal.Shaders.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Services.Core.Analytics.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Services.Core.Networking.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.Services.Core.Releases.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\Unity.TextMeshPro.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.AMDModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.ClothModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.ClusterInputModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.ClusterRendererModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.CrashReportingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.DSPGraphModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.GIModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.GameCenterModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.GraphicsStateCollectionSerializerModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.HierarchyModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.HotReloadModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.InsightsModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.LocalizationModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.LocalizationRuntimeModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.MultiplayerModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.NVIDIAModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.PerformanceReportingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.PhysicsBackendPhysXModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.RuntimeInitializeOnLoadManagerInitializerModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.ShaderVariantAnalyticsModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.SmartStringsModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.StreamingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.TerrainPhysicsModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.TetgenModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.TimelineFoundationModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UmbraModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityConnectModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityCurlModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityWebRequestAssetBundleModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityWebRequestAudioModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityWebRequestTextureModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.UnityWebRequestWWWModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.VectorGraphicsModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.VehiclesModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.VirtualTexturingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.WindModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.WindowingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\UnityEngine.WindowsWindowingModule.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\netstandard.dll"
Type: files; Name: "{app}\Call of Oploo Zombies_Data\Managed\websocket-sharp.dll"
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
