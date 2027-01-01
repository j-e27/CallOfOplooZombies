# Puts the save and settings back exactly as they were and reports whether anything had changed.
$work='D:\Projects\Unity\CallOfOplooZombies-video-work';$backup="$work\backup"
$key='HKCU\Software\DefaultCompany\Call of Oploo Zombies'
$save=Join-Path $env:APPDATA 'CallOfOplooZombies'
if(!(Test-Path "$backup\done.txt")){throw 'No backup'}
reg export $key "$work\prefs-after.reg" /y | Out-Null
$same=(Get-FileHash "$backup\prefs.reg").Hash -eq (Get-FileHash "$work\prefs-after.reg").Hash
"settings unchanged by filming: $same"
if(!$same){
  reg delete $key /f | Out-Null; reg import "$backup\prefs.reg"
  reg export $key "$work\prefs-after.reg" /y | Out-Null
  "settings restored: $((Get-FileHash "$backup\prefs.reg").Hash -eq (Get-FileHash "$work\prefs-after.reg").Hash)"
}
function Sum($d){if(Test-Path $d){(Get-ChildItem $d -Recurse -File | Sort-Object FullName | ForEach-Object{$_.FullName.Substring($d.Length)+(Get-FileHash $_.FullName).Hash}) -join '|'}else{''}}
"save unchanged by filming: $((Sum $save) -eq (Sum "$backup\save"))"
