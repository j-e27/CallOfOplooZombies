using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The infected as built by tools/characters/build_zombies.py and build_motion.py.
// Every body shares one skeleton layout but has its own joint positions, so a pooled actor can
// change into another villager by swapping the mesh and moving its joints.
internal sealed class HollowMesh
{
    // Joint order in the files. A zero rotation on every joint is standing with arms at the sides.
    internal const int Pelvis=0,Waist=1,Belly=2,Chest=3,Neck=4,Head=5,Jaw=6;
    internal const int Collar=7,Upper=8,Fore=9,Hand=10,Thigh=11,Calf=12,Foot=13,Ball=14,Side=8,Count=23;

    internal readonly int[] parent=new int[Count];
    internal readonly Vector3[] local=new Vector3[Count];
    internal readonly Mesh[] detail;
    internal readonly Material[] materials,lifeless;
    // Loose limbs as meshes of their own, seen from the joint where they came off.
    readonly Mesh[] loose=new Mesh[Count];
    internal Mesh Loose(int joint)=>loose[joint];
    static readonly int[] Limbs={Upper,Upper+Side,Fore,Fore+Side,Calf,Calf+Side};
    internal readonly float leg,ankle,ball,hipWidth,top;
    internal readonly Vector3 hips; // hip centre seen from the pelvis joint

    // Six villagers, and after them the farmer from build_farmer.py with the pitchfork in his right hand.
    internal const int Farmer=6;
    static HollowMesh[] all;
    internal static HollowMesh[] All(Material eyes)
    {
        if(all!=null && all[0].detail[0]) return all;
        all=new HollowMesh[Farmer+1];
        for(int i=0;i<Farmer;i++) all[i]=new HollowMesh("Hollow/infected"+i,eyes);
        all[Farmer]=new HollowMesh("Hollow/farmer",eyes,"Hollow/infected1");
        return all;
    }

    // The body team mates see. It has no shining eyes: draw it with the first two materials only.
    static HollowMesh survivor;
    internal static HollowMesh Survivor=>survivor!=null && survivor.detail[0]?survivor:survivor=new HollowMesh("Hollow/survivor",null);

    HollowMesh(string path,Material glow,string hairOf=null)
    {
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(path).bytes));
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        if(new string(file.ReadChars(4))!="OPH2" || file.ReadInt32()!=Count) throw new InvalidDataException(path);
        var at=new Vector3[Count];
        var bind=new Matrix4x4[Count];
        for(int i=0;i<Count;i++)
        {
            parent[i]=file.ReadInt32();
            at[i]=V();
            local[i]=V();
            var frame=Matrix4x4.identity;
            for(int r=0;r<3;r++) for(int c=0;c<3;c++) frame[r,c]=file.ReadSingle();
            for(int r=0;r<3;r++) frame[r,3]=at[i][r];
            bind[i]=frame.inverse;
        }
        var eyes=new[]{V(),V()};
        leg=(at[Thigh]-at[Calf]).magnitude+(at[Calf]-at[Foot]).magnitude;
        ankle=at[Foot].y;
        ball=at[Ball].y;
        hipWidth=(at[Thigh+Side].x-at[Thigh].x)*.5f;
        hips=(local[Thigh]+local[Thigh+Side])*.5f;
        detail=new Mesh[file.ReadInt32()];
        for(int d=0;d<detail.Length;d++) detail[d]=Read(file,eyes,bind,path+" "+d,d==0 && glow!=null);
        top=detail[0].bounds.max.y;

        var skin=new Material(Resources.Load<Material>("Hollow/Infected"));
        var map=Resources.Load<Texture2D>(path+"_albedo");
        skin.SetTexture("_BaseMap",map);
        skin.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_normal"));
        var mask=Resources.Load<Texture2D>(path+"_mask");
        skin.SetTexture("_MetallicGlossMap",mask);
        skin.SetTexture("_OcclusionMap",mask);
        var hair=new Material(Resources.Load<Material>("Hollow/InfectedHair"));
        hair.SetTexture("_BaseMap",Resources.Load<Texture2D>((hairOf??path)+"_hair"));
        materials=new[]{skin,hair,glow};
        lifeless=new[]{skin,hair};
    }

    Mesh Read(BinaryReader file,Vector3[] eyes,Matrix4x4[] bind,string name,bool limbs)
    {
        int count=file.ReadInt32(),sets=file.ReadInt32();
        var points=new List<Vector3>(count+8);
        var normals=new List<Vector3>(count+8);
        var uv=new List<Vector2>(count+8);
        var weights=new List<BoneWeight>(count+8);
        for(int i=0;i<count;i++)
        {
            points.Add(new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle()));
            normals.Add(new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle()));
            uv.Add(new(file.ReadSingle(),file.ReadSingle()));
        }
        for(int i=0;i<count;i++)
        {
            var b=file.ReadBytes(8);
            weights.Add(new BoneWeight{boneIndex0=b[0],boneIndex1=b[1],boneIndex2=b[2],boneIndex3=b[3],
                weight0=b[4]/255f,weight1=b[5]/255f,weight2=b[6]/255f,weight3=b[7]/255f});
        }
        var faces=new List<int[]>();
        for(int s=0;s<sets;s++)
        {
            var index=new int[file.ReadInt32()];
            for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
            faces.Add(index);
        }
        if(limbs) foreach(int joint in Limbs) loose[joint]=Cut(joint,points,normals,uv,weights,faces[0],bind[joint],name);
        // A faint shine over each eyeball, drawn by the additive eye shader.
        var shine=new int[12];
        for(int e=0;e<2;e++)
        {
            int start=points.Count;
            for(int c=0;c<4;c++)
            {
                float x=c%2,y=c/2;
                points.Add(eyes[e]+new Vector3((x-.5f)*.052f,(y-.5f)*.036f,.021f));
                normals.Add(Vector3.forward);
                uv.Add(new(x,y));
                weights.Add(new BoneWeight{boneIndex0=Head,weight0=1});
            }
            int k=e*6;
            // Clockwise as seen from the front.
            shine[k]=start;shine[k+1]=start+1;shine[k+2]=start+3;
            shine[k+3]=start;shine[k+4]=start+3;shine[k+5]=start+2;
        }
        faces.Add(shine);
        var mesh=new Mesh{name=name,subMeshCount=faces.Count};
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.boneWeights=weights.ToArray();
        mesh.bindposes=bind;
        for(int s=0;s<faces.Count;s++) mesh.SetTriangles(faces[s],s,false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }

    // The skin that mostly follows a joint or one below it.
    Mesh Cut(int joint,List<Vector3> points,List<Vector3> normals,List<Vector2> uv,List<BoneWeight> weights,int[] faces,Matrix4x4 bind,string name)
    {
        bool Below(int j){while(j>=0 && j!=joint) j=parent[j];return j==joint;}
        var follows=new bool[Count];
        for(int j=0;j<Count;j++) follows[j]=Below(j);
        var place=new Dictionary<int,int>();
        var at=new List<Vector3>();var up=new List<Vector3>();var paint=new List<Vector2>();var index=new List<int>();
        bool Mine(int v)
        {
            var w=weights[v];
            return (follows[w.boneIndex0]?w.weight0:0)+(follows[w.boneIndex1]?w.weight1:0)+
                (follows[w.boneIndex2]?w.weight2:0)+(follows[w.boneIndex3]?w.weight3:0)>.5f;
        }
        for(int i=0;i<faces.Length;i+=3)
        {
            if(!Mine(faces[i]) || !Mine(faces[i+1]) || !Mine(faces[i+2])) continue;
            for(int k=0;k<3;k++)
            {
                int v=faces[i+k];
                if(!place.TryGetValue(v,out int to))
                {
                    place[v]=to=at.Count;
                    at.Add(bind.MultiplyPoint3x4(points[v]));up.Add(bind.MultiplyVector(normals[v]).normalized);paint.Add(uv[v]);
                }
                index.Add(to);
            }
        }
        var mesh=new Mesh{name=name+" loose "+joint};
        mesh.SetVertices(at);mesh.SetNormals(up);mesh.SetUVs(0,paint);
        mesh.SetTriangles(index,0);
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }
}
