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

        head=Joint(spine,"Skull",new(0,.694f,.091f));
        m?.Head(wardrobe.head,style);
        for(int s=-1;s<=1;s+=2)
        {
            float eye=s*(.038f-style*.0016f);
            m?.Oval(3,new(eye,0,.088f),.018f,.012f,.011f);
            m?.Oval(-1,new(eye,.001f,.097f),.011f,.005f,.004f,s*6);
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
        int step=Mathf.FloorToInt(e.travel*(3.45f+e.slot%3*.16f)/Mathf.PI);
        Stepped=slot==e.slot && step>lastStep;
        lastStep=step;
        if(slot!=e.slot)
        {
            slot=e.slot;
            skin.sharedMesh=clothes.meshes[slot%3];
            skin.sharedMaterials=clothes.sets[slot%3];
            body.localScale=new Vector3(.94f+.06f*(slot%4),.98f+.017f*(slot%3),1);
        }
        float run=Mathf.InverseLerp(2,7,round)*e.gait;
        float t=e.travel*(3.45f+slot%3*.16f)+slot*2.7f;
        float stumble=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*.34f+slot)),12)*e.gait;
        float sway=Mathf.Sin(t)*e.gait,limp=Mathf.Sin(e.age*3+slot);
        float reach=1-Mathf.SmoothStep(0,1,(distance-1.05f)/1.6f);
        float flinch=Mathf.Clamp01(e.stagger/.19f);
        float rise=1-Mathf.SmoothStep(0,1,e.age/.65f);
        float wind=Mathf.Sin(Mathf.PI*Mathf.Clamp01((.84f-e.swing)/.38f));
        float strike=Mathf.Sin(Mathf.PI*Mathf.Clamp01((.62f-e.swing)/.49f));
        float down=Mathf.SmoothStep(0,1,e.fall/.52f);
        float sink=Mathf.SmoothStep(0,1,(e.fall-1.25f)/.75f);
        int side=slot%2==0?1:-1;
        body.position=e.position+Vector3.up*(.028f*Mathf.Abs(sway)-rise*1.8f+.17f*down-.57f*sink);
        body.rotation=Quaternion.LookRotation(e.heading)*Quaternion.Euler(-96*down,0,side*14*down);
        spine.localRotation=Quaternion.Euler(12+8*run+12*stumble+4*limp+reach*6-flinch*29-13*wind+18*strike,
            -sway*10+side*(wind*24-strike*28),4*sway+3*limp+side*flinch*14);
        head.localRotation=Quaternion.Euler(-15-6*run+limp*5-(e.critical?42:15)*flinch,8*sway,5+9*limp);
        jaw.localRotation=Quaternion.Euler(6+3*Mathf.Sin(6*e.age)+reach*8+strike*7,0,0);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float lift=Mathf.Max(0,s*Mathf.Cos(t))*e.gait;
            thigh[i].localRotation=Quaternion.Euler(-s*sway*(25+16*run)-(10+12*run)*lift,0,s*3);
            shin[i].localRotation=Quaternion.Euler(4+lift*(39+24*run),0,0);
            float drag=i==slot%2?34:0;
            float swipe=s==side?52*wind-42*strike:18*strike;
            arm[i].localRotation=Quaternion.Euler(-68+(s*sway*(17+22*run)+drag+22*run)*(1-reach)-reach*26+swipe+down*60,-s*strike*23,s*(12+limp*6+28*down));
            fore[i].localRotation=Quaternion.Euler(-23+8*s*limp-27*wind+18*strike,-s*13,0);
        }
    }
}
