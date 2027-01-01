# Rehearse Windows signing without a real certificate. Uses a throwaway certificate that is never trusted
# and is removed afterwards. Signs a tiny program and a tiny installer with the release code paths.
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Signing.ps1"
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$compiler="$root\Build\SetupTools\compiler\tools\ISCC.exe"
if (!(Test-Path $compiler)) {throw 'Extract Tools.InnoSetup 6.7.3 to Build\SetupTools\compiler first. See README.'}
$tool=Find-SignTool $root
Write-Output "Using $tool"
$work="$root\Build\SetupTools\signing-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $work | Out-Null
$cert=New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Oploo signing rehearsal' -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddDays(1)
function Assert-Signer([string]$Path) {
    $signature=Get-AuthenticodeSignature -LiteralPath $Path
    if (!$signature.SignerCertificate -or $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {throw "Not signed: $Path"}
    if ($signature.Status -in 'Valid','NotSigned','HashMismatch') {throw "Unexpected status $($signature.Status) for $Path"}
}
try {
    [IO.File]::WriteAllText("$work\Tiny.cs",'class Tiny {static void Main() {}}')
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$work\Tiny.exe" "$work\Tiny.cs"
    if ($LASTEXITCODE) {throw 'Compile failed'}
    Invoke-PublisherSign $tool $cert.Thumbprint '' "$work\Tiny.exe"
    Assert-Signer "$work\Tiny.exe"
    Write-Output 'Program signed'

    # A release must refuse this certificate, because Windows does not trust it.
    $refused=$false
    try {Confirm-PublisherSignature $cert.Thumbprint "$work\Tiny.exe"} catch {$refused=$true}
    if (!$refused) {throw 'An untrusted signature passed the release check'}
    Write-Output 'Untrusted certificate refused by the release check'

    $bytes=[IO.File]::ReadAllBytes("$work\Tiny.exe")
    $bytes[0x200]=$bytes[0x200] -bxor 1
    [IO.File]::WriteAllBytes("$work\Changed.exe",$bytes)
    if ((Get-AuthenticodeSignature -LiteralPath "$work\Changed.exe").Status -ne 'HashMismatch') {throw 'A changed program was not noticed'}
    Write-Output 'Changed program noticed'

    [IO.File]::WriteAllLines("$work\Tiny.iss",@('[Setup]','AppName=Oploo signing rehearsal','AppVersion=1','PrivilegesRequired=lowest',
        'CreateUninstallRegKey=no',"DefaultDirName=$work\installed","OutputDir=$work",'OutputBaseFilename=TinySetup',
        '#ifdef PublisherSigning','SignTool=Oploo','SignedUninstaller=yes','#endif','[Files]','Source: "Tiny.exe"; DestDir: "{app}"'))
    $signing=Get-InnoSignOptions $tool $cert.Thumbprint ''
    & $compiler /Q @signing "$work\Tiny.iss"
    if ($LASTEXITCODE) {throw 'Installer compile failed'}
    Assert-Signer "$work\TinySetup.exe"
    $setup=Start-Process -FilePath "$work\TinySetup.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -PassThru -Wait
    if ($setup.ExitCode) {throw "Installer exited $($setup.ExitCode)"}
    Assert-Signer "$work\installed\Tiny.exe"
    Assert-Signer "$work\installed\unins000.exe"
    Start-Process -FilePath "$work\installed\unins000.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -Wait
    Write-Output 'Installer and uninstaller signed'
    Write-Output 'signing rehearsal passed=True'
} finally {
    Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
    # Windows also keeps a public copy in the Intermediate store.
    $copy="Cert:\CurrentUser\CA\$($cert.Thumbprint)"
    if (Test-Path -LiteralPath $copy) {Remove-Item -LiteralPath $copy}
}
