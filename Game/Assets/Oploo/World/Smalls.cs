using UnityEngine;

// Small things far away are a few pixels, yet each costs a draw in the picture, in the shade and in every
// part of the shadow map. They get layers of their own, which the camera and the sun stop drawing sooner.
internal static class Smalls
{
    // Layers without a name, that nothing else uses. Largest half size in metres, and how far their shadows are drawn.
    internal const int First=28;
    static readonly float[] sizes={.28f,.6f,1.2f},shadows={13,24,38};

    internal static void Sort()
    {
        int found=0;
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            var node=renderer.gameObject;
            // The layer also decides what bullets and people bump into.
            if(node.layer!=0 || renderer.TryGetComponent<Collider>(out _)) continue;
            // Hidden ones have no place in the world yet.
            if(!node.activeInHierarchy || !renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
            float half=renderer.bounds.extents.magnitude;
            int kind=System.Array.FindIndex(sizes,size=>half<size);
            if(kind<0 || half<=0) continue;
            node.layer=First+kind;
            found++;
        }
        if(found>0) Debug.Log($"Small things sorted={found}");
    }

    internal static void Fit(Camera camera,float detail)
    {
        var reach=new float[32];
        reach[First]=Thin.On?Thin.Reach:30+20*detail;
        reach[First+1]=45+32*detail;
        camera.layerCullDistances=reach;
        camera.layerCullSpherical=true;
        var shade=new float[32];
        for(int i=0;i<shadows.Length;i++) shade[First+i]=shadows[i];
        foreach(var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if(light.type==LightType.Directional) light.layerShadowCullDistances=shade;
    }
}
