using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Only constructed by the tree comparison or preview. Keep the existing LOD bounds,
// transitions and colliders, and share one projected image per tree shape.
internal sealed class TreeTrial
{
    readonly List<(LODGroup group,Renderer trunk,Renderer leaves,Renderer card)> trees=new();

    internal static System.Collections.IEnumerator Preview()
    {
        // Wait for the temporary tree templates to be destroyed.
        yield return null;
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) yield break;
        var trial=new TreeTrial();
        trial.Set(trial.Valid);
        Debug.Log($"Tree preview cards={trial.Valid}");
    }

    internal TreeTrial()
    {
        var materials=new Dictionary<Mesh,Material>();
        var quad=new Mesh{name="Tree card"};
        quad.vertices=new Vector3[]{new(-4,0,0),new(4,0,0),new(4,8,0),new(-4,8,0)};
        quad.uv=new Vector2[]{new(0,0),new(1,0),new(1,1),new(0,1)};
        quad.triangles=new[]{0,1,2,0,2,3};
        quad.bounds=new Bounds(Vector3.up*4,Vector3.one*8.2f);
        quad.UploadMeshData(true);
        foreach(var group in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include))
        {
            if(!group.name.StartsWith("Village tree ")) continue;
            var levels=group.GetLODs();
            var far=levels[2].renderers;
            var shape=levels[0].renderers[1].GetComponent<MeshFilter>().sharedMesh;
            if(!materials.TryGetValue(shape,out var material))
            {
                material=Bake(levels[0].renderers);
                materials.Add(shape,material);
            }
            var node=new GameObject("Tree card"){layer=far[0].gameObject.layer};
            node.transform.SetParent(group.transform,false);
            node.AddComponent<MeshFilter>().sharedMesh=quad;
            var card=node.AddComponent<MeshRenderer>();
            card.sharedMaterial=material;
            card.shadowCastingMode=ShadowCastingMode.Off;
            levels[2].renderers=new Renderer[]{far[0],far[1],card};
            group.SetLODs(levels);
            trees.Add((group,far[0],far[1],card));
        }
        Valid &= trees.Count>0;
        Debug.Log($"Tree trial trees={trees.Count} shapes={materials.Count} valid={Valid}");
        Set(false);
    }

    internal bool Valid {get; private set;}=true;
    internal void Set(bool cards,bool forceFar=false)
    {
        foreach(var (group,trunk,leaves,card) in trees)
        {
            group.ForceLOD(forceFar?2:-1);
            trunk.forceRenderingOff=leaves.forceRenderingOff=cards;
            card.forceRenderingOff=!cards;
        }
    }

    // Project the unlit bark and leaf clusters onto an eight-metre square.
    // A depth buffer resolves overlapping branches. Light and fog are applied live.
    Material Bake(Renderer[] near)
    {
        var material=new Material(Resources.Load<Shader>("OplooTreeTrial"));
        using var buffer=new CommandBuffer();
        var image=new Texture2D(256,256,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        var target=RenderTexture.GetTemporary(256,256,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        buffer.SetRenderTarget(target);
        buffer.ClearRenderTarget(true,true,Color.clear);
        for(int i=0;i<2;i++)
        {
            var source=near[i].sharedMaterial;
            var properties=new MaterialPropertyBlock();
            properties.SetColor("_Tint",source.GetColor("_BaseColor"));
            properties.SetFloat("_Leaves",i);
            if(i==1)
            {
                properties.SetTexture("_Atlas",source.GetTexture("_MainTex"));
                properties.SetVector("_Tile",source.GetTextureOffset("_MainTex"));
            }
            buffer.DrawMesh(near[i].GetComponent<MeshFilter>().sharedMesh,Matrix4x4.identity,material,0,0,properties);
        }
        try
        {
            Graphics.ExecuteCommandBuffer(buffer);
            RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,256,256),0,0,false);
        }
        finally
        {
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(target);
        }
        // A missing projection pass can otherwise look like a faster route.
        var pixels=image.GetPixelData<Color32>(0);
        int filled=0;
        foreach(var pixel in pixels) if(pixel.a>89) filled++;
        Valid &= filled>0 && filled<pixels.Length;
        image.Apply(true,true);
        material.SetTexture("_Tree",image);
        return material;
    }
}
