using UnityEngine;
using System.Collections.Generic;

internal sealed class Hollow
{
    const int Looks=6;
    internal sealed class Wardrobe
    {
        public readonly Material[][] sets=new Material[Looks][];
        public readonly Mesh[] meshes=new Mesh[Looks];
        public readonly TextAsset head=Resources.Load<TextAsset>("HollowHead");
        public Wardrobe(Material source,Material eyes)
        {
            eyes.shader=Resources.Load<Shader>("HollowEyes");
            // Decayed townsfolk cloth: muted greys, browns and olive with dried blood and grime tiles.
            // Tile roles: 5 coat/shirt, 7 trousers/apron, 14 trim, 15 face skin base (WeatheredMesh paints the face here).
            string[] coats={"5F664E","795748","465A64"};
            string[] trousers={"34312B","3B342B","2F302A"};
            string[] trims={"6A6048","786C55","5F5A47"};
            string[] skins={"8F9585","8C8A7E","869184"};
            for(int i=0;i<3;i++)
            {
                var atlas=WeatheredMesh.Finish(source,new[]{
                    "8A8F7F","6C5F62","211C1A","130E0F","B4A67F",coats[i],"2A2724",trousers[i],
                    "55503F","211B18","74653F","47211B","6B6759","332B24",trims[i],skins[i]},.13f,1,i);
                sets[i]=new[]{atlas,eyes};
                sets[i+3]=new[]{atlas,eyes};
            }
        }
    }

    public readonly Transform body;
    readonly Transform spine,head,jaw;
    readonly Transform[] thigh=new Transform[2],shin=new Transform[2],arm=new Transform[2],fore=new Transform[2];
    readonly SkinnedMeshRenderer[] outfits=new SkinnedMeshRenderer[Looks];
    readonly Transform[] joints;
    SkinnedMeshRenderer skin;
    readonly Wardrobe clothes;
    readonly HollowAnim anim;
    int slot=-1,lastStep;
    public bool Stepped {get;private set;}

    public Hollow(Transform parent,Wardrobe wardrobe,int look=0)
    {
        int style=look%3;
        clothes=wardrobe;
        body=new GameObject("Hollow").transform;
        body.SetParent(parent,false);
        var ankles=new Transform[2];
        var wrists=new Transform[2];
        var bones=new List<Transform>();
        var bind=new List<Matrix4x4>();
        var m=wardrobe.meshes[look]==null?new WeatheredMesh():null;
        // Style silhouettes: 0 lean and narrow, 1 heavier build, 2 broad-shouldered. Bone pivots stay
        // identical across styles so the baked meshes share one skeleton/bind pose.
        float sw=style==0 ? 0.90f : style==1 ? 1.0f : 1.10f;
        float belly=style==0 ? 0.95f : style==1 ? 1.08f : 1.0f;
        float legW=style==0 ? 0.93f : style==1 ? 1.05f : 1.0f;
        float armW=style==0 ? 0.92f : style==1 ? 1.06f : 1.02f;
        float armLen=style==0 ? 1.12f : style==1 ? 1.05f : 1.02f;
        float palm=style==2?1.03f:1f;
        Transform Joint(Transform root,string label,Vector3 pos)
        {
            Transform joint=new GameObject(label).transform;
            joint.SetParent(root,false);
            joint.localPosition=pos;
            if(m!=null)
            {
                m.bone=bones.Count;
                m.pivot=body.InverseTransformPoint(joint.position);
                bind.Add(joint.worldToLocalMatrix*body.localToWorldMatrix);
            }
            bones.Add(joint);
            return joint;
        }

        spine=Joint(body,"Spine",new(0,.88f,0));
        if(m!=null)
        {
            if(style==2) Workman.Jacket(m);
            else Coat(m,style,sw,belly);
            if(look>=3) Workwear(m,look);
        }
        head=Joint(spine,"Skull",new(0,.694f,.091f));
        m?.Head(wardrobe.head,style);
        for(int s=-1;s<=1;s+=2)
        {
            float eye=s*(.038f-style*.0016f);
            m?.Oval(3,new(eye,0,.088f),.018f,.012f,.011f);
            m?.Eye(new(eye,.001f,.105f),s,style==2?.69f:1);
        }
        for(int s=-1;s<=1;s+=2)
        {
            m?.Oval(1,new(.091f*s,-.013f,-.005f),.017f,.035f,.023f,s*9);
            if(style==2) continue;
            m?.Oval(2,new(s*.044f,.024f,.087f),.035f,.008f,.009f,s*14);
            // Recessed sockets, exposed cheek ridge and asymmetric torn cheek.
            m?.Oval(1,new(s*(.038f-style*.0016f),-.017f,.089f),.027f,.009f,.009f,-s*12);
            m?.Oval(0,new(s*.061f,-.034f,.077f),.024f,.011f,.013f,s*27);
            if(s==(style==1?-1:1))
            {
                m?.Oval(11,new(s*.052f,-.05f,.083f),.014f,.031f,.009f,-s*21);
                for(int cut=0;cut<3;cut++)
                    m?.Oval(12,new(s*.051f,-.04f-cut*.009f,.091f),.012f,.002f,.003f,s*18,7);
            }
        }
        if(look==0)
        {
            m?.Oval(9,new(0,.094f,.002f),.104f,.076f,.124f);
            m?.Oval(6,new(0,.06f,0),.104f,.025f,.123f);
            m?.Oval(9,new(0,.05f,.097f),.094f,.008f,.088f);
        }
        if(look==2 && m!=null) Workman.Cap(m);
        if(look==3 || look==5)
        {
            int wool=look==3?7:14;
            m?.Loft(wool,Vector3.zero,20,new(.045f,.111f,.123f,0),new(.091f,.107f,.119f,-.004f),
                new(.139f,.083f,.092f,-.013f),new(.172f,.043f,.05f,-.028f),new(.183f,0,0,-.035f));
            m?.Loft(6,Vector3.zero,20,new(.037f,.113f,.124f,0),new(.045f,.119f,.13f,0),new(.073f,.116f,.129f,0));
        }
        m?.Oval(3,new(0,-.078f,.087f),.031f,.013f,.009f);
        for(int j=-3;j<=3;j++)
            if(j!=style-1) m?.Oval(4,new(j*.007f,-.072f,(style==2?.108f:.104f)-j*j*.0007f),.0035f,.005f,.003f);
        // Dried blood running from the mouth.
        m?.Oval(11,new(-.006f,-.099f,.082f),.016f,.028f,.008f,7);
        jaw=Joint(head,"Jaw",new(0,-.045f,.03f));
        m?.Oval(1,new(0,-.065f,.052f),.038f,.017f,.021f);
        m?.Oval(11,new(0,-.054f,.065f),.027f,.007f,.009f);
        for(int j=-2;j<=2;j++)
            if(j!=style-2) m?.Oval(4,new(j*.008f,-.047f,.071f-j*j*.001f),.0035f,.006f,.003f,5*j,7);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            thigh[i]=Joint(body,"Hip",new(.102f*s,.88f,0));
            m?.Loft(7,Vector3.zero,12,new(-.43f,0,0,0),new(-.41f,.076f*legW,.079f*legW,0),
                new(-.32f,.074f*legW,.074f*legW,0),new(-.19f,.094f*legW,.095f*legW,0),new(-.03f,.105f*legW,.122f*legW,0),new(.04f,0,0,0));
            for(int fold=0;fold<3;fold++)
                m?.Oval(7,new(0,-.294f-.032f*fold,0),.081f*legW,.024f,.083f*legW,s*(fold*9-10));
            if(style!=1) m?.Oval(6,new(s*.088f*legW,-.179f,0),.032f,.097f,.072f*legW);
            if(style!=1) m?.Oval(1,new(s*.034f,-.235f,.076f*legW),.018f,.034f,.009f,-10);
            shin[i]=Joint(thigh[i],"Knee",new(0,-.394f,0));
            m?.Oval(7,Vector3.zero,.077f*legW,.076f,.08f*legW);
            m?.Oval(8,new(0,-.01f,.067f*legW),.048f,.05f,.015f);
            m?.Loft(7,Vector3.zero,12,new(-.389f,0,0,0),new(-.371f,.069f*legW,.075f*legW,0),
                new(-.29f,.062f*legW,.061f*legW,0),new(-.13f,.073f*legW,.083f*legW,-.015f),new(0,.071f*legW,.073f*legW,0));
            if(style!=2)
            {
                m?.Oval(9,new(0,-.374f,0),.074f*legW,.09f,.084f*legW);
                m?.Oval(9,new(0,-.414f,.05f),.082f*legW,.063f,.15f);
                m?.Oval(6,new(0,-.455f,.05f),.084f*legW,.028f,.154f);
                m?.Oval(13,new(0,-.392f,.088f*legW),.042f,.02f,.012f,6);
            }
            // All three shared meshes must have the same bind order for pooled actors.
            ankles[i]=Joint(shin[i],"Ankle",new(0,-.379f,0));
            if(style==2 && m!=null) Workman.Boot(m);
            arm[i]=Joint(spine,"Shoulder",new(.215f*s,.416f,.009f));
            m?.Loft(5,Vector3.zero,12,new(-.336f,0,0,0),new(-.325f,.073f*armW,.079f*armW,0),
                new(-.26f,.071f*armW,.075f*armW,0),new(-.123f,.083f*armW,.09f*armW,0),new(0,.087f*armW,.094f*armW,0),
                new(.058f,.067f*armW,.075f*armW,0),new(.09f,0,0,0));
            m?.Oval(style==0?14:6,new(0,-.189f,0),.084f*armW,.022f,.088f*armW,-s*6);
            m?.Oval(5,new(0,-.26f,0),.078f*armW,.033f,.081f*armW,s*9);
            if(style==2) m?.Loft(12,Vector3.zero,16,new(-.211f,.083f,.089f,0),new(-.176f,.085f,.092f,0));
            fore[i]=Joint(arm[i],"Elbow",new(0,-.308f,0));
            // Torn sleeve above an exposed forearm and a human hand.
            m?.Oval(1,new(0,-.112f*armLen,0),.055f*armW,.195f*armLen,.063f*armW);
            m?.Oval(0,new(0,-.215f*armLen,.006f),.041f*palm,.115f*armLen,.044f*palm);
            float cuff=style==1?-.033f:i==0?-.184f:-.067f;
            for(int j=0;j<4;j++)
                m?.Oval(5,new((j-1.5f)*.03f,cuff,.065f-.01f*Mathf.Abs(j-1)),.013f,.024f+.012f*((j+i)%3),.007f,j*5-6);
            m?.Loft(5,Vector3.zero,12,new(cuff,0,0,0),new(cuff,.071f*armW,.074f*armW,0),
                new(cuff+.03f,.076f*armW,.08f*armW,0),new(0,.071f*armW,.076f*armW,0),new(.046f,0,0,0));
            if(style!=1) m?.Oval(1,new(s*.018f,cuff+.06f,.07f*armW),.02f,.026f,.009f,s*12);
            wrists[i]=Joint(fore[i],"Wrist",new(0,-.292f,0));
            float handY=-.043f-.06f*(armLen-1f);
            m?.Loft(0,new(0,handY,0),10,new(-.055f,.036f,.014f,0),
                new(-.034f,.044f*palm,.019f,0),new(.012f,.038f,.022f,0),new(.055f,.029f,.024f,0));
            m?.Oval(0,new(-s*.041f,handY-.009f,.013f),.014f,.033f,.014f,-s*35);
            m?.Oval(0,new(-s*.055f,handY-.033f,.029f),.011f,.022f,.012f,0,8);
            for(int j=0;j<4;j++)
            {
                float x=s*(j-1.5f)*.020f;
                float length=j==3?.052f:j==1?.079f:.071f;
                float start=handY-.047f;
                m?.Oval(0,new(x,start-length*.23f,0),.010f,length*.35f,.010f,0,8);
                m?.Oval(1,new(x,start-length*.67f,.006f),.009f,length*.23f,.010f,0,8);
                m?.Oval(0,new(x,start-length*.89f,.016f),.008f,length*.15f,.011f,0,8);
            }
        }
        if(m!=null) wardrobe.meshes[look]=m.FinishMesh("Hollow",bind.ToArray());
        joints=bones.ToArray();
        if(look==0 && wardrobe.meshes[1]==null)
        {
            // Bake the other outfits once with identical bone order.
            for(int k=1;k<Looks;k++) Object.Destroy(new Hollow(parent,wardrobe,k).body.gameObject);
        }
        anim=new HollowAnim(body,spine,head,jaw,thigh,shin,arm,fore,ankles,wrists);
    }

    // Pooled actors change slots as villagers fall. Keep each vertex buffer
    // paired with its mesh, even across multiple draws in a single frame.
    void Dress(int look)
    {
        if(skin!=null && skin==outfits[look]) return;
        if(skin!=null) skin.enabled=false;
        skin=outfits[look];
        if(skin==null)
        {
            var garment=new GameObject("Outfit "+look);
            garment.transform.SetParent(body,false);
            skin=outfits[look]=garment.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=clothes.meshes[look];
            skin.sharedMaterials=clothes.sets[look];
            skin.rootBone=body;
            skin.bones=joints;
            skin.localBounds=new Bounds(Vector3.up*.92f,new Vector3(2,2.2f,2.6f));
        }
        skin.enabled=true;
    }

    static void Workwear(WeatheredMesh m,int look)
    {
        if(look==3)
        {
            // Short rain cape, gathered collar and worn edging.
            m.Loft(7,Vector3.zero,24,new(.245f,.246f,.187f,0),new(.4f,.272f,.197f,-.009f),
                new(.48f,.256f,.171f,-.012f),new(.54f,.136f,.12f,0));
            m.Loft(14,Vector3.zero,24,new(.235f,.249f,.19f,0),new(.26f,.251f,.191f,0));
            m.Oval(7,new(0,.52f,-.104f),.174f,.112f,.118f);
        }
        else if(look==4)
        {
            // Shop apron, neck tapes and a sagging waist pocket.
            m.roundness=.3f;
            m.Oval(8,new(0,.105f,.173f),.182f,.304f,.033f,-3);
            foreach(float sign in new[]{-1f,1f})
                m.Oval(8,new(sign*.096f,.438f,.145f),.017f,.103f,.014f,sign*11);
            m.Oval(14,new(-.02f,.026f,.205f),.116f,.07f,.012f,4);
            m.Oval(13,new(.054f,.225f,.206f),.043f,.071f,.007f,18);
        }
        else
        {
            // Canvas shoulder bag, leather strap and two brass studs.
            m.roundness=.32f;
            m.Oval(9,new(.034f,.256f,.198f),.03f,.343f,.013f,-32);
            m.Oval(7,new(.173f,.017f,.167f),.144f,.137f,.066f,-8);
            m.Oval(9,new(.174f,.079f,.224f),.147f,.065f,.02f,-8);
            foreach(float sign in new[]{-1f,1f})
                m.Oval(10,new(.175f+sign*.085f,.046f-sign*.012f,.244f),.009f,.009f,.005f);
        }
        m.roundness=1;
    }

    static void Coat(WeatheredMesh m,int style,float sw,float belly)
    {
        m.Loft(5,Vector3.zero,20,new(-.14f,0,0,0),new(-.13f,.209f*sw,.152f*belly,0),
            new(-.07f,.21f*sw,.15f*belly,0),new(.09f,.159f*sw,.12f*belly,0),new(.25f,.19f*sw,.14f*belly,0),
            new(.38f,.226f*sw,.148f*belly,0),new(.48f,.205f*sw,.121f*belly,0),new(.535f,.094f,.095f,0),new(.54f,0,0,0));
        m.Oval(1,new(0,.534f,.047f),.064f,.122f,.064f);
        m.Oval(6,new(0,.514f,.018f),.104f,.047f,.101f);
        m.Oval(6,new(0,.238f,.13f),.048f,.255f,.019f);
        for(int i=0;i<5;i++)
            m.Oval(10,new(.013f,.04f+i*.078f,.15f),.009f,.009f,.006f);
        for(int i=-1;i<=1;i+=2)
        {
            m.Oval(8,new(i*.069f*sw,.442f,.113f),.035f,.09f,.016f,-i*23);
            m.Oval(5,new(i*.122f*sw,.283f,.112f),.062f,.068f,.026f,-6);
            m.Oval(6,new(i*.122f*sw,.32f,.133f),.061f,.01f,.009f,-6);
            m.Oval(5,new(i*.122f*sw,-.11f,.083f),.059f,.073f+i*.03f,.025f,i*28);
        }

        // Belt and gathered jacket hem.
        m.Loft(9,Vector3.zero,20,new(-.025f,.202f,.146f,0),new(.018f,.196f,.144f,0));
        m.roundness=.36f;
        m.Oval(10,new(0,-.004f,.148f),.041f,.024f,.008f);
        for(int side=-1;side<=1;side+=2)
        {
            m.Oval(5,new(side*.077f*sw,.454f,.118f),.044f,.093f,.02f,side*27);
            m.Oval(9,new(side*.15f,-.044f,.106f),.049f,.068f,.034f,side*6);
            if(style==0)
                m.Oval(14,new(side*.13f*sw,.365f,.132f),.024f,.135f,.008f,side*6);
        }
        if(style==1) m.Oval(8,new(.016f,.446f,.143f),.024f,.071f,.01f,19);
        m.roundness=1;

        // Hunched upper back and deltoid caps: forward head and uneven shoulders live in Pose too.
        m.Oval(5,new(0,.40f,-.105f),.15f*sw,.13f,.07f);
        for(int side=-1;side<=1;side+=2)
        {
            m.Oval(5,new(side*(.19f*sw+.012f),.424f,.012f),.072f*sw+.02f,.075f+.006f*style,.09f);
            // Ragged hem flaps, torn side vents and grime gathered at the coat bottom.
            float hem=side>0 ? .046f+.01f*style : .062f-.008f*style;
            m.Oval(5,new(side*.085f,-.105f,.116f*belly),.036f,hem,.015f,side*13);
            m.Oval(5,new(side*.152f*sw,-.09f,.052f*belly),.022f,.052f,.016f,side*7);
            m.Oval(13,new(side*.095f,-.06f,.126f*belly),.042f,.022f,.011f,-side*16);
        }
        // Dried blood on chest and belly, mud at the waist.
        m.Oval(11,new(.022f,.315f,.142f*belly),.046f,.075f,.012f,14);
        m.Oval(11,new(-.058f,.135f,.122f*belly),.026f,.04f,.01f,-22);
        m.Oval(13,new(.04f,.03f,.142f*belly),.05f,.03f,.011f,8);
        if(style==0)
        {
            m.Oval(12,new(.055f,.30f,.142f*belly),.03f,.042f,.009f,-14);
            m.Oval(14,new(-.04f,.468f,.105f),.052f,.028f,.02f,-18);
        }
        if(style==1)
        {
            m.Oval(12,new(-.075f,.24f,.142f*belly),.036f,.045f,.01f,12);
            m.Oval(11,new(.02f,.12f,.148f*belly),.04f,.05f,.011f,-8);
        }
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        body.gameObject.SetActive(true);
        int step=Mathf.FloorToInt(e.Stride(round)/Mathf.PI);
        Stepped=slot==e.slot && step>lastStep && e.vault<.1f;
        lastStep=step;
        if(slot!=e.slot)
        {
            slot=e.slot;
            Dress(slot%Looks);
            float width=.93f+.05f*(slot%4);
            float height=.975f+.017f*(slot%3)+.012f*(slot%5==4?1:0);
            body.localScale=new Vector3(width,height,width*.6f+.4f);
        }
        anim.Pose(e,round,distance);
    }
}
