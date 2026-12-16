using UnityEngine;
using System.Collections.Generic;

internal sealed class Hollow
{
    internal sealed class Wardrobe
    {
        public readonly Material[][] sets=new Material[3][];
        public Mesh mesh;
        public Wardrobe(Material source,Material eyes)
        {
            string[] coats={"793E32","40515A","746849"};
            for(int i=0;i<3;i++)
            {
                var atlas=WeatheredMesh.Finish(source,new[]{
                    "B6A88A","766050","392927","190F10","D0BB90",coats[i],"302C2D","36383A",
                    "5A5146","282121","9E865C","61332C","847E6C","493E39","D1BA85","938771"},.13f);
                sets[i]=new[]{atlas,eyes};
            }
        }
    }

    public readonly Transform body;
    readonly Transform spine,head,jaw;
    readonly Transform[] thigh=new Transform[2],shin=new Transform[2],arm=new Transform[2],fore=new Transform[2];
    readonly SkinnedMeshRenderer skin;
    readonly Wardrobe clothes;
    int slot=-1;

    public Hollow(Transform parent,Wardrobe wardrobe)
    {
        clothes=wardrobe;
        body=new GameObject("Hollow").transform;
        body.SetParent(parent,false);
        var bones=new List<Transform>();
        var bind=new List<Matrix4x4>();
        var m=wardrobe.mesh==null?new WeatheredMesh():null;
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
        m?.Oval(1,new(0,.54f,.04f),.078f,.16f,.083f);
        m?.Oval(6,new(0,.238f,.13f),.048f,.255f,.019f);
        for(int i=0;i<5;i++)
            m?.Oval(10,new(.013f,.04f+i*.078f,.15f),.009f,.009f,.006f);
        for(int i=-1;i<=1;i+=2)
        {
            m?.Oval(8,new(i*.069f,.394f,.124f),.042f,.153f,.024f,-i*23);
            m?.Oval(5,new(i*.122f,.283f,.112f),.062f,.068f,.026f,-6);
            m?.Oval(6,new(i*.122f,.32f,.133f),.061f,.01f,.009f,-6);
            m?.Oval(5,new(i*.122f,-.11f,.083f),.059f,.073f+i*.03f,.025f,i*28);
        }

        head=Joint(spine,"Skull",new(0,.694f,.091f));
        m?.Loft(0,Vector3.zero,20,new(-.105f,.052f,.05f,.015f),new(-.055f,.079f,.082f,.014f),
            new(-.026f,.095f,.097f,.007f),new(.015f,.088f,.094f,.003f),
            new(.065f,.099f,.114f,0),new(.105f,.087f,.093f,-.008f),
            new(.133f,.057f,.069f,-.016f),new(.146f,0,0,-.018f));
        m?.Oval(13,new(0,.077f,-.056f),.099f,.07f,.072f);
        m?.Oval(1,new(0,-.015f,.102f),.017f,.046f,.024f);
        m?.Oval(3,new(0,-.046f,.121f),.015f,.01f,.008f);
        m?.Oval(3,new(0,-.084f,.089f),.05f,.041f,.018f);
        for(int i=-1;i<=1;i+=2)
        {
            m?.Oval(1,new(i*.096f,-.012f,-.009f),.018f,.035f,.022f,i*9);
            m?.Oval(1,new(i*.061f,-.045f,.069f),.032f,.037f,.024f,i*17);
            m?.Oval(12,new(i*.055f,-.024f,.085f),.037f,.016f,.016f,i*20);
            m?.Oval(2,new(i*.041f,.009f,.09f),.038f,.027f,.017f,i*11);
            m?.Oval(3,new(i*.04f,.008f,.104f),.026f,.013f,.008f,i*12);
            m?.Oval(-1,new(i*.04f,.008f,.111f),.015f,.006f,.005f,i*12);
            m?.Oval(12,new(i*.04f,.033f,.095f),.044f,.012f,.012f,i*12);
            m?.Oval(11,new(i*.042f,-.074f,.091f),.013f,.023f,.009f,i*24);
        }
        for(int i=-3;i<=3;i++)
            if(i!=2) m?.Oval(4,new(i*.01f,-.063f,.105f-i*i*.0008f),.005f,.009f,.005f);
        jaw=Joint(head,"Jaw",new(0,-.052f,.005f));
        m?.Oval(1,new(0,-.057f,.057f),.061f,.035f,.053f);
        m?.Oval(11,new(0,-.039f,.089f),.044f,.012f,.014f);
        for(int i=-2;i<=2;i++) m?.Oval(4,new(i*.011f,-.028f,.093f),.005f,.008f,.005f);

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
            float cuff=i==0?-.184f:-.067f;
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
        if(m!=null) wardrobe.mesh=m.FinishMesh("Hollow",bind.ToArray());
        skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=wardrobe.mesh;
        skin.rootBone=body;
        skin.bones=bones.ToArray();
        skin.localBounds=new Bounds(Vector3.up*.92f,new Vector3(2,2.2f,2.6f));
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        body.gameObject.SetActive(true);
        if(slot!=e.slot)
        {
            slot=e.slot;
            skin.sharedMaterials=clothes.sets[slot%3];
            body.localScale=new Vector3(.94f+.06f*(slot%4),.98f+.017f*(slot%3),1);
        }
        float t=e.travel*(3.45f+slot%3*.16f)+slot*2.7f;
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
        spine.localRotation=Quaternion.Euler(12+4*limp+reach*6-flinch*29-13*wind+18*strike,
            -sway*10+side*(wind*24-strike*28),4*sway+3*limp+side*flinch*14);
        head.localRotation=Quaternion.Euler(-10+limp*5-(e.critical?42:15)*flinch,8*sway,5+9*limp);
        jaw.localRotation=Quaternion.Euler(-3+6*Mathf.Sin(6*e.age)+reach*18+strike*14,0,0);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float lift=Mathf.Max(0,s*Mathf.Cos(t))*e.gait;
            thigh[i].localRotation=Quaternion.Euler(-s*sway*25-10*lift,0,s*3);
            shin[i].localRotation=Quaternion.Euler(4+lift*39,0,0);
            float drag=i==slot%2?34:0;
            float swipe=s==side?52*wind-42*strike:18*strike;
            arm[i].localRotation=Quaternion.Euler(-68+(s*sway*17+drag)*(1-reach)-reach*26+swipe+down*60,-s*strike*23,s*(12+limp*6+28*down));
            fore[i].localRotation=Quaternion.Euler(-23+8*s*limp-27*wind+18*strike,-s*13,0);
        }
    }
}
