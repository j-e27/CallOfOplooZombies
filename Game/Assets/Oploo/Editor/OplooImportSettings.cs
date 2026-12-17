using UnityEditor;
using UnityEngine;

// The first-person weapons are projected onto the gun atlas at runtime (GearView.Mount ->
// OplooGunAtlas.RewriteUv), which needs the mesh's CPU arrays. Imported OBJ meshes are
// non-readable by default and stripped in player builds, so force read/write on every
// model under Resources/Weapons.
public sealed class OplooModelPostprocessor : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if(!assetPath.Replace('\\','/').StartsWith("Assets/Resources/Weapons/")) return;
        var importer=(ModelImporter)assetImporter;
        if(importer.isReadable) return;
        importer.isReadable=true;
    }
}
