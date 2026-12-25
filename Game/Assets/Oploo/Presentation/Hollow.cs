using UnityEngine;

// One pooled infected. HollowMesh holds the bodies, HollowAnim moves the joints.
internal sealed class Hollow
{
    const int Looks=HollowMesh.Farmer;
    internal sealed class Wardrobe
    {
        internal readonly HollowMesh[] bodies;
        public Wardrobe(Material eyes)
        {
            eyes.shader=Resources.Load<Shader>("HollowEyes");
            bodies=HollowMesh.All(eyes);
        }
    }

    public readonly Transform body;
    internal readonly Transform[] joints=new Transform[HollowMesh.Count];
    // One renderer per body and detail level. Pooled actors change slots as villagers fall, and a
    // renderer that swaps meshes between two draws of one frame shows the wrong vertices.
    readonly SkinnedMeshRenderer[] skins=new SkinnedMeshRenderer[(Looks+1)*2];
    SkinnedMeshRenderer skin;
    readonly Wardrobe clothes;
    readonly HollowAnim anim;
    HollowMesh worn;
    internal HollowMesh Worn=>worn;
    int slot=-1,level=-1;
    public bool Stepped {get;private set;}

    public Hollow(Transform parent,Wardrobe wardrobe)
    {
        clothes=wardrobe;
        body=new GameObject("Hollow").transform;
        body.SetParent(parent,false);
        var layout=wardrobe.bodies[0];
        for(int i=0;i<joints.Length;i++)
        {
            joints[i]=new GameObject(Names[i]).transform;
            joints[i].SetParent(layout.parent[i]<0?body:joints[layout.parent[i]],false);
        }
        anim=new HollowAnim(body,joints);
    }
    internal static readonly string[] Names={"Pelvis","Waist","Belly","Chest","Neck","Skull","Jaw",
        "Collar L","Shoulder L","Elbow L","Wrist L","Hip L","Knee L","Ankle L","Toes L",
        "Collar R","Shoulder R","Elbow R","Wrist R","Hip R","Knee R","Ankle R","Toes R"};

    void Dress(int look,int detail)
    {
        if(worn!=clothes.bodies[look])
        {
            worn=clothes.bodies[look];
            for(int i=0;i<joints.Length;i++) joints[i].localPosition=worn.local[i];
        }
        ref var next=ref skins[look*2+detail];
        if(!next)
        {
            next=new GameObject("Villager "+look+" "+detail).AddComponent<SkinnedMeshRenderer>();
            next.transform.SetParent(body,false);
            next.sharedMesh=worn.detail[detail];
            next.sharedMaterials=worn.materials;
            next.bones=joints;
            next.rootBone=body;
            next.quality=SkinQuality.Bone4;
            // Room for reaching, falling and lying down without recomputing bounds.
            next.localBounds=new Bounds(Vector3.up*.9f,look==Looks?new Vector3(4,3.4f,4.4f):new Vector3(2.6f,2.4f,3.2f));
        }
        if(skin && skin!=next) skin.enabled=false;
        skin=next;
        skin.enabled=true;
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        body.gameObject.SetActive(true);
        bool same=slot==e.slot;
        if(!same)
        {
            slot=e.slot;
            body.localScale=Vector3.one*(e.farmer?1.08f:.965f+.014f*((slot/Looks*3+slot)%6));
        }
        // A little slack keeps the detail from flickering at the border.
        int wanted=distance>GraphicsLevel.Current.Crowd-(level==1?1:0)?1:0;
        if(!same || level!=wanted) Dress(e.farmer?Looks:slot%Looks,level=wanted);
        anim.Pose(e,worn,round,distance);
        Stepped=same && anim.Stepped && e.vault<.1f;
    }
}
