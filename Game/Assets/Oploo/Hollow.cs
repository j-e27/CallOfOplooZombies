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
            string[] coats={"B25426","82403D","425968"};
            for(int i=0;i<3;i++)
            {
                var atlas=WeatheredMesh.Finish(source,new[]{
                    "B6A88A","766050","392927","190F10","D0BB90",coats[i],"302C2D","36383A",
                    "5A5146","282121","9E865C","61332C","847E6C","493E39","D1BA85","BCB294"},.13f,1,i);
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
        m?.Loft(5,Vector3.zero,20,new(-.14f,0,0,0),new(-.13f,.209f,.152f,0),
            new(-.07f,.21f,.15f,0),new(.09f,.159f,.12f,0),new(.25f,.19f,.14f,0),
            new(.38f,.226f,.148f,0),new(.48f,.205f,.121f,0),new(.535f,.094f,.095f,0),new(.54f,0,0,0));
        m?.Oval(1,new(0,.534f,.047f),.064f,.122f,.064f);
        m?.Oval(6,new(0,.514f,.018f),.104f,.047f,.101f);
        m?.Oval(6,new(0,.238f,.13f),.048f,.255f,.019f);
        for(int i=0;i<5;i++)
            m?.Oval(10,new(.013f,.04f+i*.078f,.15f),.009f,.009f,.006f);
        for(int i=-1;i<=1;i+=2)
        {
            m?.Oval(8,new(i*.069f,.442f,.113f),.035f,.09f,.016f,-i*23);
            m?.Oval(5,new(i*.122f,.283f,.112f),.062f,.068f,.026f,-6);
            m?.Oval(6,new(i*.122f,.32f,.133f),.061f,.01f,.009f,-6);
            m?.Oval(5,new(i*.122f,-.11f,.083f),.059f,.073f+i*.03f,.025f,i*28);
        }

        if(m!=null)
        {
            // Belt and gathered jacket hem.
            m.Loft(9,Vector3.zero,20,new(-.025f,.202f,.146f,0),new(.018f,.196f,.144f,0));
            m.roundness=.36f;
            m.Oval(10,new(0,-.004f,.148f),.041f,.024f,.008f);
            for(int side=-1;side<=1;side+=2)
            {
                m.Oval(5,new(side*.077f,.454f,.118f),.044f,.093f,.02f,side*27);
                m.Oval(9,new(side*.15f,-.044f,.106f),.049f,.068f,.034f,side*6);
                if(style==0)
                    m.Oval(14,new(side*.13f,.365f,.132f),.024f,.135f,.008f,side*6);
                if(style==2)
                {
                    m.Oval(7,new(side*.106f,.256f,.144f),.028f,.246f,.012f,-side*5);
                    m.Oval(10,new(side*.11f,.312f,.16f),.017f,.022f,.005f);
                }
            }
            if(style==1) m.Oval(8,new(.016f,.446f,.143f),.024f,.071f,.01f,19);
            if(style==2) m.Oval(7,new(0,.141f,.144f),.146f,.128f,.021f);
            m.roundness=1;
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
        jaw=Joint(head,"Jaw",new(0,-.045f,.03f));
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            thigh[i]=Joint(body,"Hip",new(.102f*s,.88f,0));
            m?.Loft(7,Vector3.zero,12,new(-.43f,0,0,0),new(-.41f,.076f,.079f,0),
                new(-.32f,.074f,.074f,0),new(-.19f,.094f,.095f,0),new(-.03f,.105f,.122f,0),new(.04f,0,0,0));
            for(int fold=0;fold<3;fold++)
                m?.Oval(7,new(0,-.294f-.032f*fold,0),.081f,.024f,.083f,s*(fold*9-10));
            if(style!=1) m?.Oval(6,new(s*.088f,-.179f,0),.032f,.097f,.072f);
            shin[i]=Joint(thigh[i],"Knee",new(0,-.394f,0));
            m?.Oval(7,Vector3.zero,.077f,.076f,.08f);
            m?.Oval(8,new(0,-.01f,.067f),.048f,.05f,.015f);
            m?.Loft(7,Vector3.zero,12,new(-.389f,0,0,0),new(-.371f,.069f,.075f,0),
                new(-.29f,.062f,.061f,0),new(-.13f,.073f,.083f,-.015f),new(0,.071f,.073f,0));
            m?.Oval(9,new(0,-.374f,0),.074f,.09f,.084f);
            m?.Oval(9,new(0,-.414f,.05f),.082f,.063f,.15f);
            m?.Oval(6,new(0,-.455f,.05f),.084f,.028f,.154f);
            arm[i]=Joint(spine,"Shoulder",new(.215f*s,.416f,.009f));
            m?.Loft(5,Vector3.zero,12,new(-.336f,0,0,0),new(-.325f,.073f,.079f,0),
                new(-.26f,.071f,.075f,0),new(-.123f,.083f,.09f,0),new(0,.087f,.094f,0),
                new(.058f,.067f,.075f,0),new(.09f,0,0,0));
            m?.Oval(style==0?14:6,new(0,-.189f,0),.084f,.022f,.088f,-s*6);
            m?.Oval(5,new(0,-.26f,0),.078f,.033f,.081f,s*9);
            fore[i]=Joint(arm[i],"Elbow",new(0,-.308f,0));
            m?.Oval(1,new(0,-.106f,0),.054f,.185f,.061f);
            m?.Oval(0,new(0,-.211f,.008f),.038f,.108f,.041f);
            float cuff=style==1?-.033f:i==0?-.184f:-.067f;
            for(int j=0;j<4;j++)
                m?.Oval(5,new((j-1.5f)*.03f,cuff,.065f-.01f*Mathf.Abs(j-1)),.013f,.024f+.012f*((j+i)%3),.007f,j*5-6);
            m?.Loft(5,Vector3.zero,12,new(cuff,0,0,0),new(cuff,.071f,.074f,0),
                new(cuff+.03f,.076f,.08f,0),new(0,.071f,.076f,0),new(.046f,0,0,0));
            m?.Oval(1,new(0,-.316f,0),.049f,.077f,.028f);
            m?.Oval(0,new(-s*.044f,-.324f,.023f),.016f,.056f,.016f,-s*28);
            for(int j=0;j<4;j++)
            {
                float x=(j-1.5f)*.022f;
                float length=.052f-.009f*Mathf.Abs(j-1);
                m?.Oval(0,new(x,-.35f-length*.78f,.006f),.011f,length,.012f,4*j-6,7);
                m?.Oval(1,new(x*1.14f,-.35f-length*1.72f,.022f),.009f,.023f,.015f,0,7);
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
            skin.sharedMesh=clothes.meshes[slot%3];
            skin.sharedMaterials=clothes.sets[slot%3];
            body.localScale=new Vector3(.94f+.06f*(slot%4),.98f+.017f*(slot%3),1);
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
        body.position=e.PoseOrigin+Vector3.up*((.033f+.029f*run)*Mathf.Abs(sway)-.054f*stumble-.225f*vault-rise*1.8f+.17f*down-.57f*sink);
        body.rotation=Quaternion.LookRotation(e.heading)*Quaternion.Euler(-96*down,0,side*14*down);
        spine.localRotation=Quaternion.Euler(12+11*run+19*stumble+37*vault+4*limp+reach*6-flinch*29-13*wind+18*strike,
            -sway*10+side*(wind*24-strike*28),4*sway+3*limp+side*(10*stumble+14*vault)+side*flinch*14);
        head.localRotation=Quaternion.Euler(-15-6*run-29*vault-9*stumble+limp*5-(e.critical?42:15)*flinch,8*sway,5+9*limp);
        jaw.localRotation=Quaternion.Euler(6+3*Mathf.Sin(6*e.age)+reach*8+strike*7,0,0);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float lift=Mathf.Max(0,s*Mathf.Cos(t))*e.gait;
            float limpSide=s==side?stumble:0;
            float hip=-s*sway*(24+16*run)-(14+15*run)*lift-18*limpSide;
            float knee=6+lift*(35+39*run)+limpSide*28;
            thigh[i].localRotation=Quaternion.Euler(Mathf.Lerp(hip,s==side?-103:-59,vault),s*9*vault,s*(3+11*vault));
            shin[i].localRotation=Quaternion.Euler(Mathf.Lerp(knee,s==side?94:77,vault),0,0);
            float drag=i==slot%2?34:0;
            float swipe=s==side?52*wind-42*strike:18*strike;
            float swing=-58+(s*sway*(21+25*run)+drag+32*run)*(1-reach)-reach*32+swipe+down*60;
            arm[i].localRotation=Quaternion.Euler(Mathf.Lerp(swing-21*limpSide,-69+22*s*side,vault),-s*strike*23,s*(12+limp*6+28*down+22*stumble+13*vault));
            fore[i].localRotation=Quaternion.Euler(-23-33*run+8*s*limp-27*wind+18*strike,-s*13,0);
        }
    }
}
