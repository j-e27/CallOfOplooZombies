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
    internal int Slot=>slot;
    internal float Drift=>anim.Drift();
    public bool Stepped {get;private set;}
    // What has come off, and the wound at each place. A joint without size takes its flesh with it.
    readonly bool[] off=new bool[HollowMesh.Count];
    readonly GameObject[] wounds=new GameObject[HollowMesh.Count];
    bool dark,hurt;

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
        anim=new HollowAnim(body,joints,layout.parent);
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
            // Only reduce vertex blending on the distant mesh. Keep all pose and hit bones live.
            next.quality=detail==0?SkinQuality.Bone4:SkinQuality.Bone2;
            // Room for reaching, falling and lying down without recomputing bounds.
            next.localBounds=new Bounds(Vector3.up*.9f,look==Looks?new Vector3(4,3.4f,4.4f):new Vector3(2.6f,2.4f,3.2f));
        }
        if(skin && skin!=next) skin.enabled=false;
        skin=next;
        skin.enabled=true;
        Shine();
    }

    // The last material is the shine of the eyes. It goes out when they die.
    void Shine()
    {
        if(!skin) return;
        ref bool closed=ref eyesOut[System.Array.IndexOf(skins,skin)];
        if(closed==dark) return;
        closed=dark;
        skin.sharedMaterials=dark?worn.lifeless:worn.materials;
    }
    readonly bool[] eyesOut=new bool[(Looks+1)*2];
    internal void Darken(bool value){dark=value;Shine();}

    internal bool Lacks(int joint)=>off[joint];
    internal void Sever(int joint,bool value)
    {
        if(off[joint]==value) return;
        off[joint]=value;
        hurt|=value;
        // Not quite zero, which would leave the skin without a direction.
        joints[joint].localScale=value?Vector3.one*.001f:Vector3.one;
        ref var wound=ref wounds[joint];
        if(value && !wound) wound=Gore.Stump(joints[worn.parent[joint]],joint);
        if(!wound) return;
        wound.SetActive(value);
        wound.transform.localPosition=joints[joint].localPosition;
    }
    // Whole again, for the next villager.
    internal void Restore()
    {
        slot=-1;
        if(dark) Darken(false);
        body.gameObject.SetActive(false);
        if(!hurt) return;
        for(int i=0;i<off.Length;i++) Sever(i,false);
        hurt=false;
    }
    // A body on the ground only changes its detail.
    internal void Redress(float distance)
    {
        int wanted=distance>GraphicsLevel.Current.Crowd-(level==1?1:0)?1:0;
        if(level!=wanted) Dress(System.Array.IndexOf(clothes.bodies,worn),level=wanted);
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        body.gameObject.SetActive(true);
        bool same=slot==e.slot;
        if(!same)
        {
            if(hurt || dark){Restore();body.gameObject.SetActive(true);}
            slot=e.slot;
            body.localScale=Vector3.one*(e.farmer?1.08f:.965f+.014f*((slot/Looks*3+slot)%6));
        }
        // A little slack keeps the detail from flickering at the border.
        int wanted=distance>GraphicsLevel.Current.Crowd-(level==1?1:0)?1:0;
        if(!same || level!=wanted) Dress(e.farmer?Looks:slot%Looks,level=wanted);
        using(Spent.Poses.Auto()) anim.Pose(e,worn,round,distance);
        // Some crawl on two injured legs, others drag the remaining leg.
        if(e.crawler)
        {
            Sever(HollowMesh.Calf,e.MissingCalf(0));
            Sever(HollowMesh.Calf+HollowMesh.Side,e.MissingCalf(1));
        }
        Stepped=same && anim.Stepped && e.vault<.1f;
    }
}
