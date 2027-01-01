# Call of Oploo Zombies for Windows

## Install and update

For setup screenshots, launcher updates and troubleshooting, see the [Windows installation guide](../../docs/install/README.md). The per-user x64 default is `%LOCALAPPDATA%\Programs\Call of Oploo Zombies`. Desktop shortcut creation is optional. The installed and portable versions share the same local save.

The launcher defaults to the latest GitHub release. To switch feeds, open **Update settings** in the launcher and select **Change source**. Select the provided `latest.oploo` in a stable shared folder, paste a UNC folder path or enter the HTTPS address of the release directory. Clearing the field disables checks. A launcher built without a default feed remembers a manifest beside the installer. A copied folder on a player's PC only sees new releases when its files change.

Close the game before updating. **Update** downloads the verified installer to `%TEMP%\OplooUpdate`, updates the existing installation and opens the game. The launcher removes leftover installers on its next start. Uninstall first to move the game. Close the game before updating. You can play offline or run a newer installer directly. Windows Settings > Apps removes the game and launcher. The game save in `%APPDATA%\CallOfOplooZombies` and update source preference are retained.

## Automated Windows release

From the repository root use Windows PowerShell, Python 3.11+ with `requests`, Git Credential Manager or a `GH_TOKEN` with repository contents write access, and the original signing account. Keep the previous stable installer and manifest under `Build/Installer/<version>`. See the compiler setup below for a clean machine. The script reads the editor version from Unity. Set `OPLOO_UNITY` to override the editor executable path.

| Command | Action |
| --- | --- |
| `python tools/installer/release.py` | Preview the current versions and suggested patch without changing anything. |
| `python tools/installer/release.py --check` | Refresh the Windows player, run smoke and Survival tests and both audits. |
| `python tools/installer/release.py --verify` | Download the public latest installer and manifest and compare them to the local release. |
| `python -B tools/installer/test_release.py` | Run offline tests with simulated uploads. |

After approval, start from clean main with the editor closed. Write player-facing Markdown notes to `Build/notes.md`, then run the following with the approved version.

```powershell
python tools/installer/release.py --publish 0.2.0 --notes Build/notes.md
```

This sets the Unity version, runs the checks, commits the version, packages and signs the update, refreshes the local LAN feed and tests the upgrade. It pushes main, creates a draft at the tested commit, checks both uploaded sizes and SHA-256 digests, publishes as latest and verifies both public downloads. Use the manual procedure below for custom feeds or Authenticode.

If interrupted after packaging, rerun the same command with unchanged notes. The local `candidate.json` records the commit, asset hashes and successful upgrade test. Matching draft uploads are reused. Inspect conflicting drafts or partial staging folders before retrying. If already published, rerunning only verifies the release.

## Manual build

Run the following from the repository root on Windows with .NET Framework 4.8 and Windows PowerShell. Use the same Windows account as the original release. The installer packages the Windows player and the guides and font licences listed in [package_windows.py](package_windows.py). [Rebuild the Unity player](../../Game/README.md) first if the game changed.

Setup artwork is in `tools/installer/art`. The launcher embeds the Barlow fonts, `Title.png` and `MenuMill.png` from the game.

The local compiler is in `Build\SetupTools\compiler\tools`. To restore it on a clean workspace, run these PowerShell commands.

```powershell
New-Item -ItemType Directory -Force Build/SetupTools | Out-Null
Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg -OutFile Build/SetupTools/compiler.zip
if ((Get-FileHash Build/SetupTools/compiler.zip).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4') { throw 'Unexpected compiler archive' }
Expand-Archive Build/SetupTools/compiler.zip Build/SetupTools/compiler
```

Choose a new, increasing three-part release version for each distribution. Set the same version in Unity Player Settings before building the player. Both online and LAN rooms require an exact version match. After building, read the release version from the project and refresh the ZIP.

```powershell
$settings = Get-Content Game/ProjectSettings/ProjectSettings.asset -Raw
if ($settings -notmatch '(?m)^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$') { throw 'Check bundleVersion' }
$version = $Matches[1]
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/installer/Build.ps1 -Version $version -Repackage
if ($LASTEXITCODE) { throw 'Installer build failed' }
```

The installer packages `Build/Windows`. Omit `-Repackage` to reuse `Build/Call of Oploo Zombies.zip`. Add `-Source https://your-host.example/oploo/` to override the built-in GitHub address. Existing user preferences take priority. Failed builds leave their staging folders under Build/SetupTools. Move a stale stage aside before retrying with changed player files.

The versioned installer and signed manifest go into `Build/Installer/<version>`. The build also refreshes `Build/Updates` when the version increases. For LAN use, make this stable directory readable to your players. Keep the exact filenames.

## Release signing

The build signs version, file size and SHA-256 digest with a local RSA key. The launcher checks the manifest signature and installer contents before execution. This does not sign the Windows executable with Authenticode. Windows may show an unknown publisher warning.

Keep `tools/installer/update-public.xml` in the project. The private key is protected with Windows DPAPI for the original Windows user at `%LOCALAPPDATA%\OplooReleaseSigning\private.dpapi`. Never distribute it. Preserve the signing account and a recoverable system backup. The encrypted file alone is insufficient on a different account. Losing the key requires distributing a replacement launcher manually.

### Windows Smart App Control

The launcher verifies the update manifest. Windows separately checks publisher signatures on executable code. For releases with [trusted code signing](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/code-signing-for-smart-app-control), use Microsoft Artifact Signing or a code-signing certificate from a trusted provider.

Signing stays off until a certificate is set. The steps below need a trusted code signing certificate that Windows lists in the current user's Personal store. Cards and cloud signing apps such as Certum SimplySign add it there while they are connected. A SimplySign session ends after about two hours, so connect it shortly before the build. The certificate shows the holder's name to everyone who opens the installer's signature.

1. Restore `signtool.exe` if neither PATH nor the Windows SDK has it.

   ```powershell
   Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.buildtools/10.0.28000.3231/microsoft.windows.sdk.buildtools.10.0.28000.3231.nupkg -OutFile Build/SetupTools/signtool.zip
   if ((Get-FileHash Build/SetupTools/signtool.zip).Hash -ne '8A4264AE5B6294FBE74718F954FE276A5EE88C0DF2B2483A6E5F53CE2BE963D0') { throw 'Unexpected signtool archive' }
   Expand-Archive Build/SetupTools/signtool.zip Build/SetupTools/signtool
   ```

2. Rehearse without a real certificate. This signs a tiny program and installer with a throwaway certificate, checks them and removes the certificate. Windows never trusts it.

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/installer/Test-Signing.ps1
   ```

3. Find the thumbprint with `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert`. Set both values for the release script. Use the certificate provider's timestamp address. Certum's is `http://time.certum.pl`. Plain HTTP is normal here because the timestamp itself is signed.

   ```powershell
   $env:OPLOO_SIGN_THUMBPRINT = '<40-hex-digit-thumbprint>'
   $env:OPLOO_SIGN_TIMESTAMP = 'http://time.certum.pl'
   ```

`release.py --publish` then signs the release. For a manual build, add `-PublisherThumbprint <thumbprint> -TimestampUrl <address>` to the build command. The build signs staged unsigned DLLs, executables, launcher, installer and uninstaller. Existing valid signatures are retained. The portable ZIP is unchanged. Omitting both options keeps the original manifest-only workflow.

A signature names the publisher but does not remove the SmartScreen warning at once. Keep the same certificate identity so [its reputation can build](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation).

Check these points for the first signed release:

1. Audit the Windows player and libraries. Preserve valid vendor signatures and sign the project's binaries before packaging.
2. Sign the launcher after compilation. Configure Inno Setup to sign its installer and uninstaller. Check temporary executables and bundled scripts too, following [Microsoft's packaging guidance](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/smart-app-control).
3. Verify signatures with `Get-AuthenticodeSignature`. Generate the update manifest only after the final installer is signed. Changing the installer later invalidates the advertised hash.
4. Test setup, game launch, update and uninstall on a Windows machine with Smart App Control enabled.

## Test before publishing

Use the previous stable release as `-Old` and the candidate as `-New`. Both versions need local installers under `Build/Installer`. Use `$version` from the build step.

```powershell
$previous = Read-Host "Previous stable version (without v)"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools/installer/Test.ps1 -Old $previous -New $version
```

The test installs two previously built releases into a unique folder under Build/SetupTools. It skips shortcuts and uninstall registration, checks the update, rejects modified files, verifies the installed payload, launches the Unity movement smoke test, uninstalls and compares the existing save hash. Test logs remain under the unique folder.

The in-game **Update now** action requests a version number only. The launcher checks its configured signed feed. It installs automatically only when the latest verified release matches the requested version. A test-only launcher compiled against the older version exercises this path with the local feed and an isolated installation.

## Publish and verify

1. After approval, create a draft [GitHub release](https://github.com/j-e27/CallOfOplooZombies/releases) tagged `v<version>` at the commit used for the build.
2. Upload `Oploo-Setup-<version>.exe` and `latest.oploo` from the same version directory. Confirm both uploaded files match the local sizes and SHA-256 hashes.
3. Publish as the latest stable release. Download the [public manifest](https://github.com/j-e27/CallOfOplooZombies/releases/latest/download/latest.oploo) and the installer from the same feed.
4. Compare the downloaded manifest with the locally tested copy. Check the version, installer byte count and SHA-256 against its first three pipe-separated fields. The launcher verifies the signature using the embedded public key.

For a separate HTTPS feed, upload the installer before replacing the manifest so players can download the advertised file immediately.
