# Publish in the Microsoft Store

A plan for later, written on 1 January 2027. Nothing here has been built or submitted yet. Store rules change, so open the linked pages again before starting.

## Why

Microsoft signs Store packages itself. Players [never see the blue Windows warning](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation), and no certificate is needed. The GitHub download can stay next to it, but keeps its warning.

## What only the account owner can do

1. **Open an individual account** through [storedeveloper.microsoft.com](https://storedeveloper.microsoft.com). It is [free when started there](https://learn.microsoft.com/en-us/windows/apps/publish/whats-new-individual-developer) and asks for a government ID and a selfie. The country can't be changed later. An individual account can't become a company account.
2. **Pick the publisher name.** Customers see it in the Store. It must [not sound like a business](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies) (policy 10.14), or Microsoft can ask for a company account. Before the first submission, check in Partner Center whether the legal name is shown anywhere. Microsoft's pages don't say.
3. **Reserve the game's name** in Partner Center. Reserve early, because it also gives the identity values needed for the package.
4. **Decide about the title and real places.** "Call of" resembles a well-known series, and the village shows real buildings and businesses. Policy 11.2 requires permission or another legal right for names and logos. A different Store title is the safe choice if Microsoft or a rights holder objects.
5. **Answer the age rating questions** and approve the listing text and pictures.

## What has to change in the game

Games [must use a Store package](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies) (policy 10.2.5). Use MSIX. The current installer can't be submitted, and the Store must do all installing and updating.

| Part | Now | Store version |
| --- | --- | --- |
| Start | `Oploo Launcher.exe` opens the game | Start `Call of Oploo Zombies.exe` directly and leave the launcher out |
| Updates | The launcher downloads from GitHub | The Store updates the game |
| **Update now** in an online room | [PartyUpdate.cs](../Game/Assets/Oploo/Multiplayer/PartyUpdate.cs) starts the launcher | Open the game's Store page. Without the launcher it now tells players to install the Windows release |
| Version number | 0.2.1 | [The first number can't be 0 and the fourth must be 0](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements). Release as 1.0.0 or higher, or give the package its own increasing number |
| Save | `%APPDATA%\CallOfOplooZombies` | An existing save there keeps working. A new save goes to [a private folder that is deleted with the game](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes). Test both |
| Install folder | Writable | Read-only. Check that the game never writes there |

Online rooms need the exact same version. Store checks take time, so Store and GitHub players can't play together until both have the update. Submit to the Store first and publish on GitHub once it is approved.

## Build the package

1. Build and test the Windows player as usual with `python tools/installer/release.py --check`.
2. Copy `Build/Windows` to a fresh folder under `Build/`. Add square logos of 44 and 150 pixels, a Store logo and the font licences.
3. Write `AppxManifest.xml` following [Microsoft's manual packaging guide](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion). Copy `Name`, `Publisher` and the publisher display name exactly from **Product management > View app identity details** in Partner Center. Set x64, the `runFullTrust` capability, and the game as a `packagedClassicApp` with trust level `mediumIL`. These last two need Windows 10 version 2004 or newer.
4. Test it unpacked with Developer Mode on: `Add-AppxPackage -Register AppxManifest.xml`.
5. Pack it with `makeappx.exe pack /d <folder> /p Oploo.msix`. It comes in the same download as `signtool.exe`, described in the [installer guide](../tools/installer/README.md#windows-smart-app-control). Leave the package unsigned for the Store.
6. Run the Windows App Certification Kit on it.

Put these steps in a script under `tools/installer/` once they work.

## Test before submitting

- Start, play a round, close and start again. The save, settings and career are still there.
- Repeat with an existing save from the GitHub version, and after an update of the package.
- Host and join an online and a LAN room, also with a GitHub player on the same version. Check the Windows Firewall question for LAN.
- Press **Update now** with an older version.

## Submit

Create a [submission](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/create-app-submission) in Partner Center with:

- Price free, markets and audience. Look for a limited audience or package flight to let friends test first.
- Category games, and a privacy policy address. The policy is required if the game sends personal information. Online profiles, messages and rooms use Unity's services, so plan on writing one.
- The age rating answers: blood, violence, online play and messages between players.
- The MSIX package, and a reason for `runFullTrust`: this is a normal Unity desktop game.
- A description and at least one screenshot. Four or more are recommended.

After approval, install it from the Store on another PC and add the Store link to the [install guide](install/README.md).
