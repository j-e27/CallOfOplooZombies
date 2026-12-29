param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe',
    [string]$Managed = "$PSScriptRoot\..\Build\Windows\Call of Oploo Zombies_Data\Managed"
)

# Run after the Windows build, before another platform replaces the Bee inputs.
$ErrorActionPreference = 'Stop'
$inputDir = "$PSScriptRoot\..\Game\Library\Bee\PlayerScriptAssemblies"
$editor = Split-Path -Parent $Unity
Add-Type -Path "$editor\Data\il2cpp\build\deploy\Mono.Cecil.dll"

function Get-OplooMembers([string]$file) {
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($file)
    try {
        $members = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($type in $assembly.MainModule.GetTypes()) {
            [void]$members.Add("type $($type.FullName) serializable=$($type.IsSerializable)")
            foreach ($field in $type.Fields) { [void]$members.Add("field $($field.FullName)") }
            foreach ($method in $type.Methods) { [void]$members.Add("method $($method.FullName)") }
        }
        return ,$members
    } finally { $assembly.Dispose() }
}

# Minimal should retain all game and network members, including the fields used
# only through JsonUtility for saves and host migration. Never load player code.
foreach ($name in 'Assembly-CSharp','Unity.Services.Authentication','Unity.Services.Multiplayer',
                  'Unity.Netcode.Runtime','Unity.Networking.Transport') {
    $before = Get-OplooMembers "$inputDir\$name.dll"
    $after = Get-OplooMembers "$Managed\$name.dll"
    $before.ExceptWith($after)
    if ($before.Count) {
        $before | Sort-Object | Select-Object -First 5 | Write-Output
        throw "$name lost $($before.Count) entries. Check the build target and managed stripping level."
    }
    Write-Output "$name retained all checked members."
}

# Fill.Find looks this up by name, so direct calls alone cannot verify it.
$urp = Get-OplooMembers "$Managed\Unity.RenderPipelines.Universal.Runtime.dll"
if (!($urp -like 'method * UnityEngine.Rendering.Universal.UniversalResourceData::get_irradianceTexture()')) {
    throw 'Missing reflected URP irradiance getter.'
}
Write-Output 'Reflected URP irradiance getter present.'
