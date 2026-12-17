using UnityEngine;
using System.Collections.Generic;

internal sealed class Hollow
{
    internal sealed class Wardrobe
    {
        public readonly Material[][] sets=new Material[3][];
        public readonly Mesh[] meshes=new Mesh[3];
        public readonly TextAsset head=Resources.Load<TextAsset>("HollowHead");
        public Wardrobe(Material source,Material eyes)
        {
            eyes.shader=Resources.Load<Shader>("HollowEyes");
            // Decayed townsfolk cloth: muted greys, browns and olive with dried blood and grime tiles.
            // Tile roles: 5 coat/shirt, 7 trousers/apron, 14 trim, 15 face skin base (WeatheredMesh paints the face here).
            string[] coats={"575243","514E46","474B45"};
            string[] trousers={"34312B","3B342B","2F302A"};
            string[] trims={"6A6048","786C55","5F5A47"};
            string[] skins={"8F9585","8C8A7E","869184"};
            for(int i=0;i<3;i++)
            {
                var atlas=WeatheredMesh.Finish(source,new[]{
                    "8A8F7F","6C5F62","211C1A","130E0F","B4A67F",coats[i],"2A2724",trousers[i],
                    "55503F","211B18","74653F","47211B","6B6759","332B24",trims[i],skins[i]},.13f,1,i);
                sets[i]=new[]{atlas,eyes};
            }
        }
    }

    public readonly Transform body;
    readonly Transform spine,head,jaw;
    readonly Transform[] thigh=new Transform[2],shin=new Transform[2],arm=new Transform[2],fore=new Transform[2];
    readonly SkinnedMeshRenderer skin;
    readonly Wardrobe clothes;
    int slot=-1,lastStep;
    public bool Stepped {get;private set;}

    public Hollow(Transform parent,Wardrobe wardrobe,int style=0)
    {
        clothes=wardrobe;
        body=new GameObject("Hollow").transform;
        body.SetParent(parent,false);
        var bones=new List<Transform>();
        var bind=new List<Matrix4x4>();
        var m=wardrobe.meshes[style]==null?new WeatheredMesh():null;
        // Style silhouettes: 0 lean and narrow, 1 heavier build, 2 broad-shouldered. Bone pivots stay
        // identical across styles so the baked meshes share one skeleton/bind pose.
        float sw=style==0 ? 0.90f : style==1 ? 1.0f : 1.10f;
        float belly=style==0 ? 0.95f : style==1 ? 1.08f : 1.0f;
        float legW=style==0 ? 0.93f : style==1 ? 1.05f : 1.0f;
        float armW=style==0 ? 0.92f : style==1 ? 1.06f : 1.02f;
        float armLen=style==0 ? 1.12f : style==1 ? 1.05f : 1.02f;
        float palm=style==0 ? 1.15f : style==1 ? 1.24f : 1.10f;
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
        m?.Loft(5,Vector3.zero,20,new(-.14f,0,0,0),new(-.13f,.209f*sw,.152f*belly,0),
            new(-.07f,.21f*sw,.15f*belly,0),new(.09f,.159f*sw,.12f*belly,0),new(.25f,.19f*sw,.14f*belly,0),
            new(.38f,.226f*sw,.148f*belly,0),new(.48f,.205f*sw,.121f*belly,0),new(.535f,.094f,.095f,0),new(.54f,0,0,0));
        m?.Oval(1,new(0,.534f,.047f),.064f,.122f,.064f);
        m?.Oval(6,new(0,.514f,.018f),.104f,.047f,.101f);
        m?.Oval(6,new(0,.238f,.13f),.048f,.255f,.019f);
        for(int i=0;i<5;i++)
            m?.Oval(10,new(.013f,.04f+i*.078f,.15f),.009f,.009f,.006f);
        for(int i=-1;i<=1;i+=2)
        {
            m?.Oval(8,new(i*.069f*sw,.442f,.113f),.035f,.09f,.016f,-i*23);
            m?.Oval(5,new(i*.122f*sw,.283f,.112f),.062f,.068f,.026f,-6);
            m?.Oval(6,new(i*.122f*sw,.32f,.133f),.061f,.01f,.009f,-6);
            m?.Oval(5,new(i*.122f*sw,-.11f,.083f),.059f,.073f+i*.03f,.025f,i*28);
        }

        if(m!=null)
        {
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
                if(style==2)
                {
                    m.Oval(7,new(side*.106f*sw,.256f,.144f),.028f,.246f,.012f,-side*5);
                    m.Oval(10,new(side*.11f*sw,.312f,.16f),.017f,.022f,.005f);
                }
            }
            if(style==1) m.Oval(8,new(.016f,.446f,.143f),.024f,.071f,.01f,19);
            if(style==2) m.Oval(7,new(0,.141f,.144f),.146f*sw,.128f,.021f);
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
            if(style==2)
            {
                m.Oval(11,new(.03f,.19f,.158f),.04f,.055f,.011f,10);
                m.Oval(13,new(-.03f,.045f,.152f),.055f,.026f,.012f,-12);
                m.Oval(7,new(.096f*sw,-.005f,.13f),.02f,.04f,.012f,18);
            }
        }
        head=Joint(spine,"Skull",new(0,.694f,.091f));
        m?.Head(wardrobe.head,style);
        for(int s=-1;s<=1;s+=2)
        {
            float eye=s*(.038f-style*.0016f);
            m?.Oval(3,new(eye,0,.088f),.018f,.012f,.011f);
            m?.Eye(new(eye,.001f,.105f),s);
        }
        for(int s=-1;s<=1;s+=2)
        {
            m?.Oval(1,new(.091f*s,-.013f,-.005f),.017f,.035f,.023f,s*9);
            m?.Oval(2,new(s*.044f,.024f,.087f),.035f,.008f,.009f,s*14);
        }
        if(style==0)
        {
            m?.Oval(9,new(0,.094f,.002f),.104f,.076f,.124f);
            m?.Oval(6,new(0,.06f,0),.104f,.025f,.123f);
            m?.Oval(9,new(0,.05f,.097f),.094f,.008f,.088f);
        }
        if(style==2)
        {
            m?.Oval(7,new(0,.088f,-.004f),.096f,.078f,.114f);
            m?.Oval(6,new(0,.052f,-.003f),.1f,.027f,.119f);
        }
        m?.Oval(3,new(0,-.078f,.087f),.031f,.013f,.009f);
        for(int j=-3;j<=3;j++)
            if(j!=style-1) m?.Oval(4,new(j*.007f,-.072f,.104f-j*j*.0007f),.0035f,.005f,.003f);
        // Dried blood running from the mouth.
        m?.Oval(11,new(-.006f,-.099f,.082f),.016f,.028f,.008f,7);
        jaw=Joint(head,"Jaw",new(0,-.045f,.03f));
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
            m?.Oval(9,new(0,-.374f,0),.074f*legW,.09f,.084f*legW);
            m?.Oval(9,new(0,-.414f,.05f),.082f*legW,.063f,.15f);
            m?.Oval(6,new(0,-.455f,.05f),.084f*legW,.028f,.154f);
            m?.Oval(13,new(0,-.392f,.088f*legW),.042f,.02f,.012f,6);
            arm[i]=Joint(spine,"Shoulder",new(.215f*s,.416f,.009f));
            m?.Loft(5,Vector3.zero,12,new(-.336f,0,0,0),new(-.325f,.073f*armW,.079f*armW,0),
                new(-.26f,.071f*armW,.075f*armW,0),new(-.123f,.083f*armW,.09f*armW,0),new(0,.087f*armW,.094f*armW,0),
                new(.058f,.067f*armW,.075f*armW,0),new(.09f,0,0,0));
            m?.Oval(style==0?14:6,new(0,-.189f,0),.084f*armW,.022f,.088f*armW,-s*6);
            m?.Oval(5,new(0,-.26f,0),.078f*armW,.033f,.081f*armW,s*9);
            fore[i]=Joint(arm[i],"Elbow",new(0,-.308f,0));
            // Longer, fuller forearm and a larger, knuckled hand.
            m?.Oval(1,new(0,-.112f*armLen,0),.055f*armW,.195f*armLen,.063f*armW);
            m?.Oval(0,new(0,-.215f*armLen,.006f),.041f*palm,.115f*armLen,.044f*palm);
            float cuff=style==1?-.033f:i==0?-.184f:-.067f;
            for(int j=0;j<4;j++)
                m?.Oval(5,new((j-1.5f)*.03f,cuff,.065f-.01f*Mathf.Abs(j-1)),.013f,.024f+.012f*((j+i)%3),.007f,j*5-6);
            m?.Loft(5,Vector3.zero,12,new(cuff,0,0,0),new(cuff,.071f*armW,.074f*armW,0),
                new(cuff+.03f,.076f*armW,.08f*armW,0),new(0,.071f*armW,.076f*armW,0),new(.046f,0,0,0));
            if(style!=1) m?.Oval(1,new(s*.018f,cuff+.06f,.07f*armW),.02f,.026f,.009f,s*12);
            float handY=-.335f-.06f*(armLen-1f);
            m?.Oval(1,new(0,handY,0),.053f*palm,.072f*palm,.03f*palm);
            m?.Oval(0,new(-s*.048f*palm,handY-.008f,.026f*palm),.017f*palm,.058f*palm,.017f*palm,-s*30);
            m?.Oval(11,new(0,handY-.024f,.028f*palm),.028f*palm,.03f*palm,.008f);
            for(int j=0;j<4;j++)
            {
                float x=(j-1.5f)*.024f*palm;
                float length=(.046f-.006f*Mathf.Abs(j-1.5f))*palm;
                float start=handY-.03f*palm;
                m?.Oval(0,new(x,start-length*.78f,.006f),.012f*palm,length,.013f*palm,4*j-6,8);
                m?.Oval(1,new(x*1.08f,start-length*1.66f,.024f),.010f*palm,.024f*palm,.016f*palm,0,8);
            }
        }
        if(m!=null) wardrobe.meshes[style]=m.FinishMesh("Hollow",bind.ToArray());
        skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=wardrobe.meshes[style];
        if(style==0 && wardrobe.meshes[1]==null)
        {
            // Bake the other two outfits once with identical bone order.
            for(int k=1;k<3;k++) Object.Destroy(new Hollow(parent,wardrobe,k).body.gameObject);
        }
        skin.rootBone=body;
        skin.bones=bones.ToArray();
        skin.localBounds=new Bounds(Vector3.up*.92f,new Vector3(2,2.2f,2.6f));
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        body.gameObject.SetActive(true);
        int step=Mathf.FloorToInt(e.Stride/Mathf.PI);
        Stepped=slot==e.slot && step>lastStep && e.vault<.1f;
        lastStep=step;
        if(slot!=e.slot)
        {
            slot=e.slot;
            int look=slot%3;
            skin.sharedMesh=clothes.meshes[look];
            skin.sharedMaterials=clothes.sets[look];
            float width=.93f+.05f*(slot%4);
            float height=.975f+.017f*(slot%3)+.012f*(slot%5==4?1:0);
            body.localScale=new Vector3(width,height,width*.6f+.4f);
        }
        float vault=e.vault;
        float run=e.runner?e.gait:0;
        float t=e.Stride;
        float stumble=e.Stumble*e.gait;
        float sway=Mathf.Sin(t)*e.gait,limp=Mathf.Sin(e.age*3+slot);
        float reach=1-Mathf.SmoothStep(0,1,(distance-1.05f)/1.6f);
        float flinch=Mathf.Clamp01(e.stagger/.19f);
        float rise=1-Mathf.SmoothStep(0,1,e.age/.65f);
        float wind=Mathf.Sin(Mathf.PI*Mathf.Clamp01((.84f-e.swing)/.38f));
        float strike=Mathf.Sin(Mathf.PI*Mathf.Clamp01((.62f-e.swing)/.49f));
        float down=Mathf.SmoothStep(0,1,e.fall/.52f);
        float sink=Mathf.SmoothStep(0,1,(e.fall-1.25f)/.75f);
        int side=slot%2==0?1:-1;
        // Per-slot infirmity: one sagging shoulder, a permanently bent back, a crooked neck and a dragging leg.
        float live=1-.75f*down;
        float droopSide=slot%2==0?-1f:1f;
        float droopAmt=(.42f+.24f*((slot/2)%3))*live;
        float hunch=1.5f+2.6f*((slot/5)%4);
        float neckTilt=(slot%3==0?1f:slot%3==1?-1f:.5f)*(5f+2.5f*((slot/4)%4))*live;
        int bad=(slot/2)%2;
        float sb=bad==0?-1f:1f;
        float lame=(.38f+.16f*((slot/3)%3))*live;
        float loll=Mathf.Sin(t*.92f+slot*1.7f)*e.gait;
        float lollRoll=Mathf.Cos(t*.73f+slot*1.1f)*e.gait;
        float twitch=Mathf.Sin(e.age*(.8f+.37f*(slot%4))+slot)*live;
        float badLoad=Mathf.Max(0,-sb*Mathf.Cos(t))*e.gait*lame;
        Quaternion facing=Quaternion.LookRotation(e.heading);
        float bob=(.033f+.029f*run)*Mathf.Abs(sway);
        Vector3 right=facing*Vector3.right;
        body.position=e.PoseOrigin+Vector3.up*(bob-.054f*stumble-.225f*vault-rise*1.8f+.17f*down-.57f*sink-(.014f+.01f*run)*badLoad)
            +right*(sb*.02f*badLoad+(.02f+.016f*run)*sway);
        body.rotation=facing*Quaternion.Euler(-96*down,0,side*14*down);
        spine.localRotation=Quaternion.Euler(
            14+1.3f*hunch+12*run+19*stumble+37*vault+4*limp+reach*6-flinch*29-13*wind+18*strike+twitch*1.5f,
            -sway*13+side*(wind*24-strike*28)+Mathf.Sin(t*.5f+slot*2.1f)*4*e.gait,
            9*sway+3*limp+side*(10*stumble+14*vault)+side*flinch*14+droopSide*droopAmt*5f-sb*badLoad*(6f+4f*run));
        head.localRotation=Quaternion.Euler(
            -8-5*twitch-4*run-29*vault-9*stumble+limp*4-(e.critical?42:15)*flinch-reach*6+loll*3+Mathf.Abs(lollRoll)*2,
            9*sway+loll*13+twitch*6,
            neckTilt+lollRoll*8+9*limp+droopSide*droopAmt*3);
        jaw.localRotation=Quaternion.Euler(6+3*Mathf.Sin(6*e.age)+reach*8+strike*7+(e.runner?2:0)+Mathf.Max(0,Mathf.Sin(e.age*2.1f+slot))*3*e.gait,0,0);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float lift=Mathf.Max(0,s*Mathf.Cos(t))*e.gait;
            float limpSide=s==side?stumble:0;
            bool badLeg=i==bad;
            float liftLeg=badLeg?lift*(1-.55f*lame):lift;
            float hitch=badLeg?lame:0f;
            float hip=-s*sway*(24+15*run)*(badLeg?1-.4f*lame:1f)-(14+15*run)*liftLeg-18*limpSide+hitch*(6+5*run);
            float knee=6+liftLeg*(badLeg?18+20*run:34+36*run)+limpSide*28+hitch*9;
            thigh[i].localRotation=Quaternion.Euler(Mathf.Lerp(hip,s==side?-103:-59,vault),s*9*vault,s*(3+11*vault));
            shin[i].localRotation=Quaternion.Euler(Mathf.Lerp(knee,s==side?94:77,vault),0,0);
            float drag=i==slot%2?34:0;
            float drop=s==droopSide?droopAmt:0;
            float swipe=s==side?52*wind-42*strike:18*strike;
            float swing=-60+(s*sway*(21+40*run)+drag*(1+.3f*lame)+40*run)*(1-reach)-reach*34+swipe+down*60+drop*9;
            arm[i].localRotation=Quaternion.Euler(Mathf.Lerp(swing-21*limpSide,-69+22*s*side,vault),
                -s*strike*23-s*(reach*5+run*4),
                s*(12+limp*6+28*down+22*stumble+13*vault+run*4)-drop*7);
            fore[i].localRotation=Quaternion.Euler(
                -25-30*run+8*s*limp-27*wind+18*strike+drag*.35f-24*run*Mathf.Max(0,-s*sway)+drop*8+s*droopSide*droopAmt*3,
                -s*13,0);
        }
    }
}
