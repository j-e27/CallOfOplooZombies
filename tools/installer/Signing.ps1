# Windows publisher signing, shared by Build.ps1 and Test-Signing.ps1. Dot-source this file.
function Find-SignTool([string]$Root) {
    $onPath=Get-Command signtool.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($onPath) {return $onPath.Source}
    $places=@("$Root\Build\SetupTools\signtool\bin","${env:ProgramFiles(x86)}\Windows Kits\10\bin") | Where-Object {Test-Path -LiteralPath $_}
    $found=$places | ForEach-Object {Get-ChildItem -Path "$_\10.*\x64\signtool.exe" -ErrorAction SilentlyContinue | Sort-Object {[version]$_.Directory.Parent.Name} -Descending} | Select-Object -First 1
    if (!$found) {throw 'signtool.exe is missing. Restore it as described in the installer README.'}
    return $found.FullName
}
function Get-SignArguments([string]$Thumbprint,[string]$TimestampUrl) {
    $options=@('sign','/fd','SHA256','/sha1',$Thumbprint)
    # Without a timestamp, signatures stop working when the certificate expires. Only Test-Signing.ps1 leaves it out.
    if ($TimestampUrl) {$options+=@('/tr',$TimestampUrl,'/td','SHA256')}
    return $options
}
function Get-InnoSignOptions([string]$Tool,[string]$Thumbprint,[string]$TimestampUrl) {
    return @('/DPublisherSigning',('/SOploo=$q'+$Tool+'$q '+((Get-SignArguments $Thumbprint $TimestampUrl) -join ' ')+' $f'))
}
function Invoke-PublisherSign([string]$Tool,[string]$Thumbprint,[string]$TimestampUrl,[string]$Path) {
    $options=Get-SignArguments $Thumbprint $TimestampUrl
    # Timestamp servers sometimes refuse a request. Anything else fails all three times.
    foreach ($attempt in 1..3) {
        & $Tool @options $Path | Out-Host
        if (!$LASTEXITCODE) {return}
        if ($attempt -lt 3) {Start-Sleep -Seconds (5*$attempt)}
    }
    throw "Signing failed for $Path"
}
function Confirm-PublisherSignature([string]$Thumbprint,[string]$Path) {
    $verified=Get-AuthenticodeSignature -LiteralPath $Path
    if ($verified.Status -ne 'Valid' -or $verified.SignerCertificate.Thumbprint -ne $Thumbprint -or !$verified.TimeStamperCertificate) {
        throw "Publisher signature or timestamp verification failed for $Path"
    }
}
