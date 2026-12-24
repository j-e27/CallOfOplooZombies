using System.IO;
using UnityEngine;

// A gloved hand with its sleeve, skinned to a forearm and fifteen finger joints.
// Built by tools/weapons/build_hands.py: every joint has a zero rotation in the modelled pose.
internal sealed class GloveRig
{
    const int Joints=17;
    static Mesh[] meshes;
    static Vector3[][] pivots;
    static Material leather;

    internal readonly Transform hand,forearm;
    readonly Transform[] fingers=new Transform[15];

    internal GloveRig(Transform parent,bool right)
    {
        if(meshes==null || !meshes[0] || !leather) Load();
        int side=right?1:0;
        var pivot=pivots[side];
        var bones=new Transform[Joints];
        hand=bones[0]=Joint(parent,right?"Right hand":"Left hand",Vector3.zero);
        forearm=bones[1]=Joint(hand,"Forearm",Vector3.zero);
        for(int i=0;i<15;i++)
        {
            int up=i%3==0?0:i+1;
            fingers[i]=bones[i+2]=Joint(bones[up],"Finger "+i,pivot[i+2]-pivot[up]);
        }
        var skin=new GameObject("Glove").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(hand,false);
        skin.sharedMesh=meshes[side];
        skin.bones=bones;
        skin.rootBone=hand;
        skin.sharedMaterial=leather;
        skin.updateWhenOffscreen=true;
        // Pictures of several moments in one frame need the pose of each moment.
        skin.forceMatrixRecalculationPerRender=true;
        skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Transform Joint(Transform parent,string name,Vector3 at)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=at;
        return t;
    }

    internal void Pose(HandPose pose)
    {
        hand.SetLocalPositionAndRotation(pose.at,pose.turn);
        for(int i=0;i<15;i++) fingers[i].localRotation=pose.fingers[i];
    }

    // Lays the forearm between the wrist and an elbow. It keeps the roll of the hand as far as it can.
    internal void Reach(Vector3 elbow)
    {
        var along=hand.position-elbow;
        if(along.sqrMagnitude>1e-8f) forearm.rotation=Quaternion.LookRotation(along,hand.up);
    }

    static void Load()
    {
        leather=GunMesh.Surface("glove");
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Arms/glove").bytes));
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        if(new string(file.ReadChars(4))!="OPG1" || file.ReadInt32()!=Joints) throw new InvalidDataException("glove");
        int count=file.ReadInt32();
        var index=new int[file.ReadInt32()];
        var pivot=new Vector3[Joints];
        for(int i=0;i<Joints;i++) pivot[i]=V();
        var points=new Vector3[count];
        var normals=new Vector3[count];
        var uv=new Vector2[count];
        var weights=new BoneWeight[count];
        for(int i=0;i<count;i++){points[i]=V();normals[i]=V();uv[i]=new(file.ReadSingle(),file.ReadSingle());}
        for(int i=0;i<count;i++)
        {
            var b=file.ReadBytes(8);
            weights[i]=new BoneWeight{boneIndex0=b[0],boneIndex1=b[1],boneIndex2=b[2],boneIndex3=b[3],
                weight0=b[4]/255f,weight1=b[5]/255f,weight2=b[6]/255f,weight3=b[7]/255f};
        }
        for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
        meshes=new Mesh[2];
        pivots=new Vector3[2][];
        // The left hand is in the file. The right hand is its mirror image.
        for(int side=0;side<2;side++)
        {
            if(side==1)
            {
                for(int i=0;i<count;i++){points[i].x=-points[i].x;normals[i].x=-normals[i].x;}
                for(int i=0;i<index.Length;i+=3) (index[i+1],index[i+2])=(index[i+2],index[i+1]);
            }
            var at=pivots[side]=new Vector3[Joints];
            var bind=new Matrix4x4[Joints];
            for(int i=0;i<Joints;i++)
            {
                at[i]=side==0?pivot[i]:new(-pivot[i].x,pivot[i].y,pivot[i].z);
                bind[i]=Matrix4x4.Translate(-at[i]);
            }
            var mesh=meshes[side]=new Mesh{name=side==0?"Left glove":"Right glove"};
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.boneWeights=weights;
            mesh.bindposes=bind;
            mesh.SetTriangles(index,0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
        }
    }
}
