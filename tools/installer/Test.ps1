param([string]$Old='0.1.2',[string]$New='0.1.3')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$work="$root\Build\SetupTools\check-$([Guid]::NewGuid().ToString('N'))"
$dir="$work\Chosen game folder"
$source="$root\Build\Installer\$New"
New-Item -ItemType Directory -Path $work | Out-Null
Write-Output $work
function Run-Checked([string]$file,[string]$options,[int]$expected=0) {
    $proc=Start-Process -FilePath $file -ArgumentList $options -WindowStyle Hidden -PassThru -Wait
    if($proc.ExitCode -ne $expected){throw "$file exited $($proc.ExitCode), expected $expected"}
}
function Install-Release([string]$version) {
    Run-Checked "$root\Build\Installer\$version\Oploo-Setup-$version.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /OPLOOTEST=1 /DIR=""$dir"" /LOG=""$work\$version.log"""
    if([IO.File]::ReadAllText("$dir\version.txt") -ne $version){throw 'Version mismatch'}
}
function Save-Hash {
    $path="$env:APPDATA\CallOfOplooZombies\save.json"
    if(Test-Path $path){return (Get-FileHash $path).Hash}
    return 'none'
}
$before=Save-Hash
Install-Release $Old
$launcher="$dir\Oploo Launcher.exe"
Run-Checked $launcher "--verify ""$source\latest.oploo""" 10
Write-Output 'Newer signed update detected and downloaded'
$manifest=[IO.File]::ReadAllText("$source\latest.oploo")
[IO.File]::WriteAllText("$work\latest.oploo","9.9.9"+$manifest.Substring($New.Length))
Run-Checked $launcher "--verify ""$work\latest.oploo""" 1
[IO.File]::WriteAllText("$work\latest.oploo",$manifest)
[IO.File]::WriteAllText("$work\Oploo-Setup-$New.exe","damaged")
Run-Checked $launcher "--verify ""$work\latest.oploo""" 1
Write-Output 'Modified manifest and truncated installer rejected'
# Build a test-only old launcher using the new flow. Isolate its feed, install path
# and shortcut/registry behaviour. The downloaded installer itself is unmodified.
$cs=Get-Content "$PSScriptRoot\Launcher.cs" -Raw
$cs=$cs.Replace('Registry.GetValue(Key, "UpdateSource", Release.Source) as string ?? Release.Source','Release.Source')
$cs=$cs.Replace('Registry.GetValue(Key,"DownloadFolder",null) as string','null')
$cs=$cs.Replace('/SP- /OPLOORESUME=1','/SP- /OPLOOTEST=1 /OPLOORESUME=1')
if (!$cs.Contains('/OPLOOTEST=1')){throw 'Missing installer isolation'}
[IO.File]::WriteAllText("$work\Probe.cs",$cs)
$pub=[IO.File]::ReadAllText("$PSScriptRoot\update-public.xml").Trim()
[IO.File]::WriteAllText("$work\Release.cs","internal static class Release {public const string Number=""$Old"", PublicKey=""$pub"", Source=@""$source"";}")
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 "/out:$dir\Probe.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$work\Release.cs" "$work\Probe.cs"
if ($LASTEXITCODE) {throw 'Probe compile failed'}
$probe=Start-Process -FilePath "$dir\Probe.exe" -ArgumentList "--room-update $New" -WindowStyle Hidden -PassThru
if(!$probe.WaitForExit(90000)){throw 'Automatic room update timed out'}
$until=(Get-Date).AddSeconds(120)
while((Get-Date) -lt $until -and (!(Test-Path "$dir\resume-test.log") -or !(Select-String -Quiet -Path "$dir\resume-test.log" -Pattern 'smoke passed=True' -ErrorAction SilentlyContinue))){Start-Sleep -Seconds 1}
if([IO.File]::ReadAllText("$dir\version.txt") -ne $New -or !(Select-String -Quiet -Path "$dir\resume-test.log" -Pattern 'smoke passed=True')){throw 'Automatic upgrade or restart failed'}
Write-Output 'Room update downloaded, installed and relaunched the game'
$download=New-Item -ItemType Directory -Path "$work\Chosen download folder"
$existing="$download\Oploo-Setup-$New.exe"
[IO.File]::WriteAllText($existing,'keep')
Run-Checked $launcher "--verify ""$source\latest.oploo"" ""$download"""
if ([IO.File]::ReadAllText($existing) -ne 'keep' -or @(Get-ChildItem $download).Count -ne 1) {throw 'Download collision check failed'}
Run-Checked $launcher "--verify ""$source\latest.oploo"""
$stage="$root\Build\SetupTools\stage-$New\player"
$managed='Call of Oploo Zombies_Data\Managed'
Get-ChildItem -LiteralPath "$dir\$managed" -Filter '*.dll' -File | ForEach-Object {
    if (!(Test-Path -LiteralPath "$stage\$managed\$($_.Name)")) {throw "Obsolete assembly after upgrade: $($_.Name)"}
}
Get-ChildItem -LiteralPath $stage -Recurse -File | ForEach-Object {
    $installed=$dir+$_.FullName.Substring($stage.Length)
    if((Get-FileHash -LiteralPath $_.FullName).Hash -ne (Get-FileHash -LiteralPath $installed).Hash){throw "Mismatch $installed"}
}
Run-Checked "$dir\Call of Oploo Zombies.exe" "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -oplooTest -logFile ""$work\game.log"""
if(!(Select-String -Quiet -Path "$work\game.log" -Pattern 'smoke passed=True')){throw 'Smoke test failed'}
Write-Output 'Installed files and game launch passed'
Run-Checked "$dir\unins000.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=""$work\uninstall.log"""
if((Test-Path $launcher) -or (Test-Path "$dir\Call of Oploo Zombies.exe") -or $before -ne (Save-Hash)){throw 'Uninstall or save check failed'}
Write-Output 'Uninstalled, original save unchanged'
