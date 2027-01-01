# Films shots of the film version (see build.ps1) into files. Hidden window, no sound on the speakers.
# Stops only its own game process, and does so as soon as someone uses the keyboard or mouse.
param([string]$Shots='all',[string]$Out='take1',[int]$Step=1,[int]$Scale=2,[int]$Minutes=25,[string]$Part="none")
$ErrorActionPreference='Stop'
$work='D:\Projects\Unity\CallOfOplooZombies-video-work'
$game=Join-Path $work 'game'
$key='HKCU\Software\DefaultCompany\Call of Oploo Zombies'
$save=Join-Path $env:APPDATA 'CallOfOplooZombies'
$backup=Join-Path $work "backup"
if(!(Test-Path "$backup\done.txt")){
  New-Item -ItemType Directory -Force $backup | Out-Null
  reg export $key "$backup\prefs.reg" /y | Out-Null
  if($LASTEXITCODE){throw 'Could not export the settings key'}
  if(Test-Path $save){Copy-Item $save "$backup\save" -Recurse -Force}
  Set-Content "$backup\done.txt" (Get-Date)
}
Add-Type @'
using System;using System.Runtime.InteropServices;
public static class Idle{[StructLayout(LayoutKind.Sequential)]struct L{public uint s;public uint t;}
[DllImport("user32.dll")]static extern bool GetLastInputInfo(ref L i);
public static uint Tick(){var i=new L();i.s=8;GetLastInputInfo(ref i);return i.t;}}
'@
$first=[Idle]::Tick()
$dir=Join-Path $work $Out
New-Item -ItemType Directory -Force $dir | Out-Null
$list="-batchmode -oplooSurvivalTest -oplooTrailer -oplooQuality 5 -shots $Shots -part $Part -step $Step -ss $Scale -out `"$dir`" -logFile `"$dir\game.log`""
$p=Start-Process "$game\Call of Oploo Zombies.exe" -PassThru -WindowStyle Hidden -WorkingDirectory $work -ArgumentList $list
try{$p.PriorityClass='BelowNormal'}catch{}
$end=(Get-Date).AddMinutes($Minutes);$why='finished'
while(!$p.HasExited){
  Start-Sleep 2
  if([Idle]::Tick() -ne $first){$why='someone is using the PC';Stop-Process -Id $p.Id -Force;break}
  if((Get-Date) -gt $end){$why='time limit';Stop-Process -Id $p.Id -Force;break}
}
"result: $why"
Select-String -Path "$dir\game.log" -Pattern '^Film|Exception|error' | Select-Object -Last 60 | ForEach-Object Line
