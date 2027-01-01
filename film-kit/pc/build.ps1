# Builds the film version of one commit. Checkout is a spare worktree with a warm Library, never the main checkout.
# It must be clean before, and is put back afterwards.
param([Parameter(Mandatory)][string]$Checkout,[Parameter(Mandatory)][string]$Commit,[Parameter(Mandatory)][string]$Kit)
$ErrorActionPreference='Stop'
if((Resolve-Path $Checkout).Path.TrimEnd('\') -eq 'D:\Projects\Unity\CallOfOplooZombies'){throw 'This is the main checkout'}
if(git -C $Checkout status --porcelain --untracked-files=no){throw 'The worktree has changes of its own'}
$work='D:\Projects\Unity\CallOfOplooZombies-video-work'
New-Item -ItemType Directory -Force $work | Out-Null
$was=git -C $Checkout rev-parse HEAD
git -C $Checkout checkout --detach $Commit;if($LASTEXITCODE){throw 'Checkout failed'}
try{
  python "$Kit\prepare.py" $Checkout;if($LASTEXITCODE){throw 'prepare.py found places that changed'}
  $env:OPLOO_BUILD_DIR="$work\game"
  $unity='C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
  $p=Start-Process $unity -Wait -PassThru -WindowStyle Hidden -ArgumentList "-batchmode -nographics -quit -projectPath `"$Checkout\Game`" -executeMethod OplooBuild.Build -logFile `"$work\build.log`""
  "build exit: $($p.ExitCode)"
  Select-String "$work\build.log" -Pattern 'error CS\d+|Shader error|Build succeeded|Build Finished' | Select-Object -First 30 | ForEach-Object Line
}finally{
  Remove-Item Env:OPLOO_BUILD_DIR -ErrorAction SilentlyContinue
  foreach($f in 'Trailer.cs','TrailerNew.cs','FilmSound.cs'){Remove-Item "$Checkout\Game\Assets\Oploo\Diagnostics\$f","$Checkout\Game\Assets\Oploo\Diagnostics\$f.meta" -ErrorAction SilentlyContinue}
  git -C $Checkout checkout -- .
  git -C $Checkout checkout --detach $was
}
