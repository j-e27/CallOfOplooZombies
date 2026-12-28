param(
 [Parameter(Mandatory=$true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Version,
 [string]$Source = 'https://github.com/j-e27/CallOfOplooZombies/releases/latest/download/',[switch]$Repackage,
 [ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$PublisherThumbprint,
 [ValidatePattern('^https://[a-zA-Z0-9.-]+(/[a-zA-Z0-9._/-]*)?$')][string]$TimestampUrl
)
$ErrorActionPreference='Stop'
$signing=@()
if ($PublisherThumbprint -or $TimestampUrl) {
    if (!$PublisherThumbprint -or !$TimestampUrl) {throw 'Provide both PublisherThumbprint and TimestampUrl for Windows signing.'}
    $cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object Thumbprint -eq $PublisherThumbprint
    if (!$cert -or !$cert.HasPrivateKey -or !$cert.Verify()) {throw 'A trusted, valid Windows code signing certificate with private key is required.'}
    $tool=(Get-Command signtool.exe -CommandType Application -ErrorAction Stop).Source
    $signing=@('/DPublisherSigning',('/SOploo=$q'+$tool+'$q sign /fd SHA256 /sha1 '+$PublisherThumbprint+' /tr '+$TimestampUrl+' /td SHA256 $f'))
}
function Confirm-PublisherSignature([string]$Path) {
    $verified=Get-AuthenticodeSignature -LiteralPath $Path
    if ($verified.Status -ne 'Valid' -or $verified.SignerCertificate.Thumbprint -ne $PublisherThumbprint -or !$verified.TimeStamperCertificate) {
        throw "Publisher signature or timestamp verification failed for $Path"
    }
}
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$settings=Get-Content "$root\Game\ProjectSettings\ProjectSettings.asset" -Raw
if ($settings -notmatch '(?m)^\s*bundleVersion:\s*([0-9.]+)\s*$' -or $Matches[1] -ne $Version) {
    throw 'Set the Unity bundleVersion to the release version and rebuild the game first.'
}
$stage="$root\Build\SetupTools\stage-$Version"
$out="$root\Build\Installer\$Version"
$compiler="$root\Build\SetupTools\compiler\tools\ISCC.exe"
$public="$PSScriptRoot\update-public.xml"
$keyDir="$env:LOCALAPPDATA\OplooReleaseSigning"
$key="$keyDir\private.dpapi"
if ($Source -and ($Source -notmatch '^https://[^"?#\s]+$' -or $Source.Contains('\'))) {throw 'Use an HTTPS folder URL without query parameters.'}
if (Test-Path "$out\latest.oploo") {throw 'Use a new version for each release.'}
if ($Repackage) {
    python "$root\package_windows.py"
    if ($LASTEXITCODE) {throw 'Packaging failed'}
}
if (!(Test-Path $compiler)) {throw 'Extract Tools.InnoSetup 6.7.3 to Build\SetupTools\compiler first. See README.'}
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Force $out,$stage,$keyDir | Out-Null
$rsa=New-Object System.Security.Cryptography.RSACryptoServiceProvider(3072)
$rsa.PersistKeyInCsp=$false
$scope=[Security.Cryptography.DataProtectionScope]::CurrentUser
if (Test-Path $key) {
    $rsa.ImportCspBlob([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($key),$null,$scope))
} else {
    if (Test-Path $public) {throw 'Signing key missing for this Windows user. Restore the original key.'}
    [IO.File]::WriteAllBytes($key,[Security.Cryptography.ProtectedData]::Protect($rsa.ExportCspBlob($true),$null,$scope))
}
$xml=$rsa.ToXmlString($false)
if ((Test-Path $public) -and [IO.File]::ReadAllText($public).Trim() -ne $xml) {throw 'Release key mismatch'}
[IO.File]::WriteAllText($public,$xml)
# A fresh directory avoids carrying obsolete player files into a release.
$player="$stage\player"
if (!(Test-Path $player)) {
    [IO.Compression.ZipFile]::ExtractToDirectory("$root\Build\Call of Oploo Zombies.zip",$player)
} elseif ($Repackage) {throw 'Staging directory exists. Use a fresh release number.'}
$icon=[Drawing.Icon]::ExtractAssociatedIcon("$player\Call of Oploo Zombies.exe")
$stream=[IO.File]::Create("$stage\Game.ico")
try {$icon.Save($stream)} finally {$stream.Dispose();$icon.Dispose()}
[IO.File]::WriteAllText("$stage\version.txt",$Version)
[IO.File]::WriteAllText("$stage\Release.cs","internal static class Release {public const string Number=""$Version"", PublicKey=""$xml"", Source=""$Source"";}")
$fonts="$root\Game\Assets\Oploo\Resources"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/win32icon:$stage\Game.ico" "/out:$stage\Oploo Launcher.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/resource:$PSScriptRoot\art\backdrop.jpg,backdrop.jpg" "/resource:$fonts\BarlowCondensed-Bold.ttf,head.ttf" "/resource:$fonts\Barlow-SemiBold.ttf,body.ttf" "/resource:$fonts\SignLettering.ttf,sign.ttf" "/resource:$fonts\VillageSign.png,village.png" "$stage\Release.cs" "$PSScriptRoot\Launcher.cs"
if ($LASTEXITCODE) {throw 'Launcher compile failed'}
if ($signing.Count) {
    # Work on the isolated stage. Keep existing valid vendor signatures intact.
    $code=@(Get-ChildItem -LiteralPath $player -Recurse -File | Where-Object Extension -in '.dll','.exe')
    $code+=Get-Item "$stage\Oploo Launcher.exe"
    foreach ($binary in $code) {
        $status=(Get-AuthenticodeSignature -LiteralPath $binary.FullName).Status
        if ($status -eq 'Valid') {continue}
        if ($status -ne 'NotSigned') {throw "Review existing signature on $($binary.FullName)"}
        & $tool sign /fd SHA256 /sha1 $PublisherThumbprint /tr $TimestampUrl /td SHA256 $binary.FullName
        if ($LASTEXITCODE) {throw "Signing failed for $($binary.FullName)"}
        Confirm-PublisherSignature $binary.FullName
    }
}
[IO.File]::WriteAllLines("$stage\release.iss",@("#define WithFeed $([int][bool]$Source)","#define Release ""$Version""","#define Stage ""$stage""","#define ReleaseDir ""$out""","#define Art ""$PSScriptRoot\art"""))
Copy-Item "$PSScriptRoot\Oploo.iss" "$stage\Oploo.iss"
& $compiler /Q @signing "$stage\Oploo.iss"
if ($LASTEXITCODE) {throw 'Installer compile failed'}
$setup=Get-Item "$out\Oploo-Setup-$Version.exe"
if ($signing.Count) {Confirm-PublisherSignature $setup.FullName}
$payload="$Version|$($setup.Length)|$((Get-FileHash $setup.FullName -Algorithm SHA256).Hash)"
$sig=[Convert]::ToBase64String($rsa.SignData([Text.Encoding]::ASCII.GetBytes($payload),'SHA256'))
$rsa.Dispose()
[IO.File]::WriteAllText("$out\latest.oploo","$payload|$sig")
# Keep a stable feed path. Advertise the new version only after copying the installer.
$feed="$root\Build\Updates"
New-Item -ItemType Directory -Force $feed | Out-Null
$live="$feed\latest.oploo"
if (!(Test-Path $live) -or [version]$Version -gt [version]([IO.File]::ReadAllText($live).Split('|')[0])) {
    Copy-Item -LiteralPath $setup.FullName -Destination $feed
    Copy-Item -LiteralPath "$out\latest.oploo" -Destination "$live.tmp"
    if (Test-Path $live) { [IO.File]::Replace("$live.tmp",$live,"$live.bak") }
    else { [IO.File]::Move("$live.tmp",$live) }
}
Write-Output $setup.FullName
