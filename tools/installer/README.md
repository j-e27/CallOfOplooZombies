# Call of Oploo Zombies for Windows

## Install and update

Download the Windows installer from [GitHub Releases](https://github.com/j-e27/CallOfOplooZombies/releases) and run the matching `Oploo-Setup-<version>.exe` and start **Call of Oploo Zombies** from the Start menu. Choose the installation folder during setup. The per-user x64 default is `%LOCALAPPDATA%\Programs\Call of Oploo Zombies`. Desktop shortcut creation is optional. The installed and portable versions share the same local save.

The launcher defaults to the latest GitHub release. To switch feeds, open **Update settings** in the launcher and select **Change source**. Select the provided `latest.oploo` in a stable shared folder, paste a UNC folder path or enter the HTTPS address of the release directory. Clearing the field disables checks. A launcher built without a default feed remembers a manifest beside the installer. A copied folder on a player's PC only sees new releases when its files change.

On opening, the launcher checks the selected location in the background. Press **Update** to download the verified installer into `%TEMP%\OplooUpdate` and start setup; no folder prompt is shown. From 0.1.10 on, the update installs over the current installation without questions and then opens the game. Launchers newer than 0.1.11 show the installation progress in between. Launchers up to 0.1.9 open the setup wizard instead. The wizard only asks for a folder when the game is not installed yet, and otherwise reuses the current folder. Uninstall first to move the game. Close the game before updating. You can play offline or run a newer installer directly. Windows Settings > Apps removes the game and launcher. The game save in `%APPDATA%\CallOfOplooZombies` and update source preference are retained.

## Build a new release

Run the following from the repository root on Windows with .NET Framework 4.8 and Windows PowerShell. Use the same Windows account as the original release. The installer uses the existing Windows survival package. [Rebuild the Unity player](../../Game/README.md) first if the game changed.

The launcher and setup artwork is in `tools/installer/art`. The launcher also embeds the Barlow and road sign fonts from the game.

The local compiler is in `Build\SetupTools\compiler\tools`. To restore it on a clean workspace, run these PowerShell commands.

```powershell
New-Item -ItemType Directory -Force Build/SetupTools | Out-Null
Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg -OutFile Build/SetupTools/compiler.zip
if ((Get-FileHash Build/SetupTools/compiler.zip).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4') { throw 'Unexpected compiler archive' }
Expand-Archive Build/SetupTools/compiler.zip Build/SetupTools/compiler
```

Choose a new, increasing three-part release version for each distribution. Set the same version in Unity Player Settings before building the player. Both online and LAN rooms require an exact version match. For example, to refresh the ZIP from the built player and create the next release, run

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/installer/Build.ps1 -Version 0.1.4 -Repackage
```

The installer packages `Build/Windows`. Omit `-Repackage` to reuse `Build/Call of Oploo Zombies.zip`. Add `-Source https://your-host.example/oploo/` to override the built-in GitHub address. Existing user preferences take priority. Failed builds leave their staging folders under Build/SetupTools. Move a stale stage aside before retrying with changed player files.

The versioned installer and signed manifest go into `Build/Installer/<version>`. The build also refreshes `Build/Updates` when the version increases. For LAN use, make this stable directory readable to your players. For GitHub, upload both files to a draft release in j-e27/CallOfOplooZombies and publish it as the latest stable release. For other HTTPS hosting, upload the new installer first and then replace `latest.oploo` at a stable HTTPS location. Keep the exact filenames. No website, network share or access permissions are configured by the script.

## Release signing

The build signs version, file size and SHA-256 digest with a local RSA key. The launcher checks the manifest signature and installer contents before execution. This does not sign the Windows executable with Authenticode. Windows may show an unknown publisher warning.

Keep `tools/installer/update-public.xml` in the project. The private key is protected with Windows DPAPI for the original Windows user at `%LOCALAPPDATA%\OplooReleaseSigning\private.dpapi`. Never distribute it. Preserve the signing account and a recoverable system backup. The encrypted file alone is insufficient on a different account. Losing the key requires distributing a replacement launcher manually.

## Test

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/installer/Test.ps1 -Old 0.1.2 -New 0.1.3
```

The test installs two previously built releases into a unique folder under Build/SetupTools. It skips shortcuts and uninstall registration, checks the update, rejects modified files, verifies the installed payload, launches the Unity movement smoke test, uninstalls and compares the existing save hash. Test logs remain under the unique folder.

The in-game **Update now** action requests a version number only. The launcher checks its configured signed feed. It installs automatically only when the latest verified release matches the requested version. A test-only launcher compiled against the older version exercises this path with the local feed and an isolated installation.
