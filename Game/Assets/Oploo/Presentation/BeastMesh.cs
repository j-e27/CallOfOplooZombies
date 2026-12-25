using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The body of a beast from tools/characters (build_sparrow.py, build_pig.py): a skinned mesh with a
// detailed and a far level. Every joint rests unrotated, so a pose is just one angle per joint.
// "Sparrow" stands for the files sparrow.bytes, sparrow_albedo and so on in Resources/Sparrow.
internal sealed class BeastMesh
{
    static readonly Dictionary<string,BeastMesh> loaded=new();
    internal static BeastMesh Get(string name)=>
        loaded.TryGetValue(name,out var mesh) && mesh.detail[0]?mesh:loaded[name]=new BeastMesh(name);

    internal readonly int[] parent;
    internal readonly Vector3[] at;
    internal readonly Mesh[] detail;
    internal readonly Material skin;

    BeastMesh(string name)
    {
        string path=name+"/"+name.ToLowerInvariant();
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(path).bytes));
        if(new string(file.ReadChars(4))!="OPD1") throw new InvalidDataException(path);
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        int count=file.ReadInt32();
        parent=new int[count];
        at=new Vector3[count];
        var bind=new Matrix4x4[count];
        for(int i=0;i<count;i++)
        {
            parent[i]=file.ReadInt32();
            at[i]=V();
            bind[i]=Matrix4x4.Translate(-at[i]);
        }
        detail=new Mesh[file.ReadInt32()];
        for(int d=0;d<detail.Length;d++)
        {
            int points=file.ReadInt32(),corners=file.ReadInt32();
            var position=new Vector3[points];
            var normal=new Vector3[points];
            var uv=new Vector2[points];
            var weight=new BoneWeight[points];
            for(int i=0;i<points;i++)
            {
                position[i]=V();
                normal[i]=V();
                uv[i]=new(file.ReadSingle(),file.ReadSingle());
            }
            for(int i=0;i<points;i++)
            {
                var b=file.ReadBytes(8);
                weight[i]=new BoneWeight{boneIndex0=b[0],boneIndex1=b[1],boneIndex2=b[2],boneIndex3=b[3],
                    weight0=b[4]/255f,weight1=b[5]/255f,weight2=b[6]/255f,weight3=b[7]/255f};
            }
            var index=new int[corners];
            for(int i=0;i<corners;i++) index[i]=file.ReadUInt16();
            var mesh=new Mesh{name=name+" "+d,vertices=position,normals=normal,uv=uv,boneWeights=weight,bindposes=bind,triangles=index};
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            detail[d]=mesh;
        }
        skin=new Material(Resources.Load<Material>(name+"/"+name));
        skin.SetTexture("_BaseMap",Resources.Load<Texture2D>(path+"_albedo"));
        skin.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_normal"));
        var mask=Resources.Load<Texture2D>(path+"_mask");
        skin.SetTexture("_MetallicGlossMap",mask);
        skin.SetTexture("_OcclusionMap",mask);
        skin.SetTexture("_EmissionMap",Resources.Load<Texture2D>(path+"_glow"));
    }
}

// A pooled body that remembers how its walker was moving.
internal interface IBeast
{
    NightWatch.Walker Owner {get;}
    void Deactivate();
}
