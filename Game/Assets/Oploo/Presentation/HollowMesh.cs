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
        for(int d=0;d<detail.Length;d++) detail[d]=Read(file,eyes,bind,path+" "+d,d==0 && glow!=null,d==detail.Length-1?at:null);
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

    // ---- How thick the body is, for lying on the ground ----

    // The points of a dead body in Corpse: both hips, belly, shoulders, neck, head, elbows, wrists, knees,
    // ankles and toes. FleshJoint is the joint each one turns with.
    internal static readonly int[] FleshJoint={Pelvis,Pelvis,Belly,Chest,Chest,Neck,Head,Fore,Fore+Side,Hand,Hand+Side,Calf,Calf+Side,Foot,Foot+Side,Ball,Ball+Side};
    internal static readonly int[] FleshAt={Thigh,Thigh+Side,Belly,Upper,Upper+Side,Neck,Head,Fore,Fore+Side,Hand,Hand+Side,Calf,Calf+Side,Foot,Foot+Side,Ball,Ball+Side};
    static readonly float[] fleshNear={.18f,.18f,.20f,.17f,.17f,.10f,.20f,.07f,.07f,.06f,.06f,.09f,.09f,.10f,.10f,.09f,.09f};
    readonly Vector3[][] flesh=new Vector3[17][];

    // Metres from a point to the skin, in a direction seen from its joint.
    internal float Thickness(int point,Vector3 way)
    {
        float far=0;
        foreach(var v in flesh[point]) far=Mathf.Max(far,Vector3.Dot(v,way));
        return far;
    }

    // Keeps the outermost corners of the skin around every point.
    void Measure(List<Vector3> points,List<BoneWeight> weights,int[] faces,Vector3[] at,Matrix4x4[] bind)
    {
        var skin=new HashSet<int>(faces);
        var extremes=new HashSet<Vector3>();
        var near=new List<Vector3>();
        for(int i=0;i<flesh.Length;i++)
        {
            var centre=at[FleshAt[i]];
            if(FleshAt[i]==Head) centre+=new Vector3(0,.075f,.02f);
            bool trunk=i<7;
            near.Clear();extremes.Clear();
            foreach(int v in skin)
            {
                var off=points[v]-centre;
                if(off.sqrMagnitude>fleshNear[i]*fleshNear[i]) continue;
                // Arms hang beside the trunk, and the other leg stands close by.
                int bone=weights[v].boneIndex0;
                bool limb=bone is Fore or Hand or Fore+Side or Hand+Side || (bone is Upper or Upper+Side) && i!=3 && i!=4 && i<7;
                if(trunk?limb:(bone>=Collar+Side)!=(FleshAt[i]>=Collar+Side)) continue;
                near.Add(bind[FleshJoint[i]].MultiplyVector(off));
            }
            for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) for(int z=-1;z<=1;z++)
            {
                if(x==0 && y==0 && z==0) continue;
                var way=new Vector3(x,y,z);
                float far=0;
                var best=Vector3.zero;
                foreach(var v in near)
                {
                    float d=Vector3.Dot(v,way);
                    if(d>far){far=d;best=v;}
                }
                extremes.Add(best);
            }
            flesh[i]=new Vector3[extremes.Count];
            extremes.CopyTo(flesh[i]);
        }
    }

    Mesh Read(BinaryReader file,Vector3[] eyes,Matrix4x4[] bind,string name,bool limbs,Vector3[] measure)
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
        if(measure!=null) Measure(points,weights,faces[0],measure,bind);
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

// Motion capture clips. Positions are in leg lengths, rotations are local to the parent joint.
internal sealed class HollowMotion
{
    internal enum Kind { Walk,Jog,Sprint,Fall }
    const int Tracks=20,Stride=9+Tracks*4;
    static readonly int[] joint=new int[Tracks];
    // The same track on the other side of the body, for playing a clip mirrored.
    static readonly int[] mirror=new int[Tracks];

    internal readonly Kind kind;
    internal readonly float length; // metres per leg length for a gait, seconds for a fall
    readonly int frames;
    readonly float[] data;

    static List<HollowMotion>[] library;
    internal static List<HollowMotion> Of(Kind kind)
    {
        if(library==null) Load();
        return library[(int)kind];
    }
    static void Load()
    {
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Hollow/motion").bytes));
        if(new string(file.ReadChars(4))!="OPM1" || file.ReadInt32()!=Tracks) throw new InvalidDataException("motion");
        int clips=file.ReadInt32();
        for(int i=0;i<Tracks;i++) joint[i]=file.ReadInt32();
        for(int i=0;i<Tracks;i++)
        {
            int j=joint[i];
            int other=j<HollowMesh.Collar?j:j<HollowMesh.Collar+HollowMesh.Side?j+HollowMesh.Side:j-HollowMesh.Side;
            mirror[i]=System.Array.IndexOf(joint,other);
        }
        library=new List<HollowMotion>[4];
        for(int i=0;i<library.Length;i++) library[i]=new List<HollowMotion>();
        for(int i=0;i<clips;i++)
        {
            var clip=new HollowMotion(file);
            library[(int)clip.kind].Add(clip);
        }
    }
    HollowMotion(BinaryReader file)
    {
        kind=(Kind)file.ReadInt32();
        length=file.ReadSingle();
        frames=file.ReadInt32();
        data=new float[frames*Stride];
        for(int i=0;i<data.Length;i++) data[i]=file.ReadSingle();
    }

    // time runs 0..1. A gait wraps around, a fall stops at its last frame.
    internal void Sample(float time,bool mirrored,HollowPose pose)
    {
        float f=kind==Kind.Fall?Mathf.Clamp01(time)*(frames-1):(time-Mathf.Floor(time))*frames;
        int a=Mathf.Min((int)f,frames-1);
        int b=kind==Kind.Fall?Mathf.Min(a+1,frames-1):(a+1)%frames;
        f-=a;
        a*=Stride;b*=Stride;
        Vector3 Point(int k)
        {
            var p=new Vector3(Mathf.Lerp(data[a+k],data[b+k],f),Mathf.Lerp(data[a+k+1],data[b+k+1],f),Mathf.Lerp(data[a+k+2],data[b+k+2],f));
            if(mirrored) p.x=-p.x;
            return p;
        }
        pose.hips=Point(0);
        pose.foot[0]=Point(mirrored?6:3);
        pose.foot[1]=Point(mirrored?3:6);
        for(int i=0;i<Tracks;i++)
        {
            int k=9+(mirrored?mirror[i]:i)*4;
            float dot=0;
            for(int c=0;c<4;c++) dot+=data[a+k+c]*data[b+k+c];
            float g=dot<0?-f:f,h=1-f;
            var q=new Quaternion(data[a+k]*h+data[b+k]*g,data[a+k+1]*h+data[b+k+1]*g,
                data[a+k+2]*h+data[b+k+2]*g,data[a+k+3]*h+data[b+k+3]*g).normalized;
            if(mirrored){q.y=-q.y;q.z=-q.z;}
            pose.turn[joint[i]]=q;
        }
    }
}

internal sealed class HollowPose
{
    internal Vector3 hips;
    internal readonly Vector3[] foot=new Vector3[2];
    internal readonly Quaternion[] turn=new Quaternion[HollowMesh.Count];
    internal HollowPose(){for(int i=0;i<turn.Length;i++) turn[i]=Quaternion.identity;}
    internal void Toward(HollowPose other,float amount)
    {
        if(amount<=0) return;
        hips=Vector3.Lerp(hips,other.hips,amount);
        for(int i=0;i<2;i++) foot[i]=Vector3.Lerp(foot[i],other.foot[i],amount);
        // Straight through instead of along the arc: no difference to see, and far quicker.
        for(int i=0;i<turn.Length;i++)
        {
            Quaternion a=turn[i],b=other.turn[i];
            float u=1-amount,v=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w<0?-amount:amount;
            turn[i]=new Quaternion(a.x*u+b.x*v,a.y*u+b.y*v,a.z*u+b.z*v,a.w*u+b.w*v).normalized;
        }
    }
}
