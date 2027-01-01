# Makes one video per shot from the pictures in a take, small enough to send over.
param([string]$Out='take1',[int]$Crf=17,[string]$Shots='all')
$dir="D:\Projects\Unity\CallOfOplooZombies-video-work\$Out";New-Item -ItemType Directory -Force "$dir\enc" | Out-Null
$want=$Shots -split ','
Get-ChildItem $dir -Directory | Where-Object{$_.Name -ne 'enc' -and ($Shots -eq 'all' -or $want -contains $_.Name)} | ForEach-Object{
  $first=(Get-ChildItem $_.FullName -Filter *.jpg | Sort-Object Name | Select-Object -First 1).BaseName
  if($first){ffmpeg -v error -y -framerate 60 -start_number ([int]$first) -i "$($_.FullName)\%05d.jpg" -c:v libx264 -preset slow -crf $Crf -pix_fmt yuv420p "$dir\enc\$($_.Name).mp4"}
  if(Test-Path "$dir\$($_.Name).tsv"){Copy-Item "$dir\$($_.Name).tsv" "$dir\enc" -Force}
}
Get-ChildItem "$dir\enc" | ForEach-Object{"$($_.Name) $([math]::Round($_.Length/1MB,1)) MB"}
