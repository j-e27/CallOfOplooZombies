using UnityEngine;

public sealed partial class WatchView
{
    // Give fabric a small ambient floor so unlit interiors still show the silhouette.
    Material uniform,armour,visor,canvas,leather;
    Material Fabric(Color colour,float ambient)
    {
        var cloth=new Material(Resources.Load<Shader>("OplooFabric"));
        cloth.SetColor("_Tint",colour);
        cloth.SetFloat("_Glow",ambient);
        cloth.SetTexture("_Grain",wardrobe.sets[0][0].GetTexture("_BaseMap"));
        return cloth;
    }
    internal sealed class PartnerRig
    {
        readonly WatchView v;
        readonly Transform body,chest,head,weapon,frag,lure;
        readonly Transform[] hips=new Transform[2],knees=new Transform[2],arms=new Transform[2],sleeves=new Transform[2];
        readonly MaterialPropertyBlock dye=new();
        Transform skin,mod,mag;
        int gun=-1,fitting=-1,shots;
        float phase,stride,kick,crouch,crawl,sprint,raise,tilt,load,stab;
        bool packed;

        Transform Cloth(Transform parent,string name,Vector3 centre,Vector3 size,bool colour=true)
        {
            var t=Group(parent,name,centre);
            t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=v.Garment(name);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=name=="Boot" || name=="Glove"?v.armour:v.uniform;
            if(colour) t.GetComponent<Renderer>().SetPropertyBlock(dye);
            return t;
        }
        internal Vector3 Muzzle=>weapon.TransformPoint(v.muzzles[Mathf.Max(0,gun)]);
        internal PartnerRig(WatchView view,Transform root,Color colour)
        {
            v=view;
            v.uniform??=view.Fabric(new Color(.32f,.34f,.31f),.22f);
            v.armour??=view.Fabric(new Color(.21f,.24f,.27f),.25f);
            v.visor??=view.Fabric(new Color(.85f,.55f,.21f),.19f);
            v.canvas??=view.Fabric(new Color(.54f,.49f,.34f),.21f);
            v.leather??=view.Fabric(new Color(.29f,.16f,.09f),.2f);
            dye.SetColor("_Tint",Color.Lerp(colour,new Color(.22f,.24f,.27f),.28f));
            dye.SetColor("_BaseColor",colour);dye.SetColor("_Color",colour);
            body=Group(root,"Survivor",Vector3.zero);
            chest=Group(body,"Spine",Vector3.zero);
            Cloth(chest,"Jacket",new(0,.27f,0),new(.47f,.67f,.33f));
            Shape(chest,"Field coat",new(0,.32f,.035f),new(.405f,.39f,.30f),v.canvas);
            Shape(chest,"Duty belt",new(0,.105f,0),new(.43f,.064f,.365f),v.leather);
            Shape(chest,"Belt clasp",new(0,.105f,.186f),new(.085f,.049f,.016f),v.visor);
            Shape(chest,"Shoulder sling",new(0,.328f,.204f),new(.046f,.54f,.016f),v.leather).localRotation=Quaternion.Euler(0,0,-38);
            Shape(chest,"Scarf",new(0,.554f,.035f),new(.30f,.13f,.29f),v.uniform,PrimitiveType.Sphere);
            Shape(chest,"Pack",new(0,.33f,-.2f),new(.36f,.42f,.18f),v.canvas);
            Shape(chest,"Bedroll",new(0,.52f,-.222f),new(.135f,.211f,.135f),v.uniform,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(0,0,90);
            Shape(chest,"Map case",new(0,.258f,-.30f),new(.235f,.155f,.058f),v.leather);
            Shape(chest,"Call sign",new(0,.42f,-.296f),new(.25f,.065f,.02f),v.visor).GetComponent<Renderer>().SetPropertyBlock(dye);
            head=Group(chest,"Head",new(0,.68f,.03f));
            Cloth(head,"Mask",Vector3.zero,new(.235f,.31f,.245f),false);
            Cloth(head,"Helmet",new(0,.09f,-.014f),new(.29f,.19f,.32f));
            Shape(head,"Goggle bridge",new(0,.008f,.124f),new(.085f,.016f,.018f),v.leather);
            Shape(head,"Respirator",new(0,-.065f,.121f),new(.114f,.101f,.081f),v.armour,PrimitiveType.Sphere);
            Shape(head,"Filter",new(0,-.065f,.16f),new(.065f,.02f,.065f),v.uniform,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(90,0,0);
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                Shape(head,"Goggle rim",new(side*.052f,.007f,.112f),new(.104f,.084f,.056f),v.leather,PrimitiveType.Sphere);
                Shape(head,"Amber lens",new(side*.052f,.007f,.127f),new(.084f,.059f,.04f),v.visor,PrimitiveType.Sphere);
                Shape(chest,"Collar",new(side*.084f,.48f,.19f),new(.07f,.145f,.033f),v.uniform).localRotation=Quaternion.Euler(0,0,-side*32);
                Shape(chest,"Pouch flap",new(side*.091f,.246f,.237f),new(.145f,.059f,.018f),v.leather);
                Shape(chest,"Snap",new(side*.091f,.233f,.248f),new(.018f,.018f,.008f),v.visor,PrimitiveType.Sphere);
                Shape(chest,"Pouch",new(side*.091f,.21f,.193f),new(.14f,.16f,.08f),v.armour);
                Shape(chest,"Webbing",new(side*.155f,.395f,.19f),new(.048f,.31f,.022f),v.uniform);
                Shape(chest,"Buckle",new(side*.155f,.394f,.208f),new(.057f,.044f,.017f),v.visor);
                Shape(chest,"Radio strap",new(side*.14f,.33f,-.298f),new(.036f,.38f,.016f),v.uniform);
                hips[i]=Group(body,"Hip",new(side*.12f,0,0));
                Cloth(hips[i],"Thigh",new(0,-.2f,0),new(.213f,.56f,.246f),false);
                knees[i]=Group(hips[i],"Knee",new(0,-.41f,0));
                Cloth(knees[i],"Shin",new(0,-.17f,0),new(.16f,.48f,.19f),false);
                Shape(knees[i],"Knee guard",new(0,-.045f,.091f),new(.137f,.15f,.052f),v.armour);
                Cloth(knees[i],"Boot",new(0,-.391f,.046f),new(.176f,.15f,.292f),false);
                Shape(hips[i],"Cargo pocket",new(side*.091f,-.205f,-.008f),new(.046f,.162f,.146f),v.uniform);
                Shape(hips[i],"Pocket flap",new(side*.111f,-.151f,-.008f),new(.019f,.05f,.155f),v.armour);
                arms[i]=Cloth(chest,"Sleeve",Vector3.zero,new(.175f,.4f,.165f));
                sleeves[i]=Cloth(chest,"Glove",Vector3.zero,new(.132f,.4f,.135f),false);
            }
            weapon=Group(chest,"Weapon",Vector3.zero);
            weapon.localScale=Vector3.one*.72f;
            frag=Object.Instantiate(v.grenade,root,false);
            lure=Object.Instantiate(v.beacon,root,false);
        }
        void Equip(OplooParty.Member p)
        {
            if(skin) Object.Destroy(skin.gameObject);
            if(mod) Object.Destroy(mod.gameObject);
            gun=p.gun;fitting=p.mod;packed=p.packed;
            skin=Object.Instantiate(v.skins[gun],weapon,false).transform;
            skin.gameObject.SetActive(true);
            mag=null;
            foreach(var part in skin.GetComponentsInChildren<Transform>(true))
                if(part.name=="Detachable feed") mag=part;
            if(packed)
            {
                var glow=new MaterialPropertyBlock();
                glow.SetColor("_BaseColor",new Color(.4f,.85f,1));
                foreach(var renderer in skin.GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(glow);
            }
            if(fitting==0) return;
            mod=Object.Instantiate(v.fittings[fitting],weapon,false);
            mod.gameObject.SetActive(true);
            mod.localPosition=v.AttachmentPosition(gun,(NightWatch.Mod)fitting);
        }
        static void Segment(Transform t,Vector3 start,Vector3 end)
        {
            t.localPosition=(start+end)*.5f;
            t.localRotation=Quaternion.FromToRotation(Vector3.up,end-start);
            var size=t.localScale;size.y=(end-start).magnitude+.105f;t.localScale=size;
        }
        internal void Draw(OplooParty.Member p,float speed)
        {
            frag.gameObject.SetActive(p.thrown);frag.position=p.fragPos;
            lure.gameObject.SetActive(p.decoy);lure.position=p.lurePos;
            body.gameObject.SetActive(!p.outOfPlay);
            if(p.outOfPlay) return;
            if(gun!=p.gun || fitting!=p.mod || packed!=p.packed) Equip(p);
            bool run=(p.pose&16384)!=0,low=(p.pose&128)!=0,prone=p.down || (p.pose&8192)!=0;
            stride=Mathf.MoveTowards(stride,speed,Time.deltaTime*6);
            float dt=Time.deltaTime;
            float Blend(float value,float target)=>Mathf.Lerp(value,target,1-Mathf.Exp(-16*dt));
            crouch=Blend(crouch,low?1:0);crawl=Blend(crawl,prone?1:0);
            sprint=Blend(sprint,run?1:0);raise=Blend(raise,(p.pose&32)!=0?1:0);
            tilt=Blend(tilt,p.pitch);
            phase+=dt*(9+4*sprint-3*crawl);
            float swing=Mathf.Sin(phase)*stride,bend=Mathf.Lerp(5+13*crouch+9*sprint,73,crawl);
            float breath=.007f*Mathf.Sin(Time.time*2.6f+p.slot)*(1-stride);
            body.localPosition=Vector3.up*((Mathf.Lerp(.875f-.315f*crouch,.24f,crawl)+breath)-.035f*Mathf.Abs(swing));
            chest.localRotation=Quaternion.Euler(bend,swing*6,swing*3);
            head.localRotation=Quaternion.Euler(tilt*.6f-bend,0,0);
            load=Blend(load,Mathf.Sin(Mathf.PI*p.reload));stab=Blend(stab,Mathf.Sin(Mathf.PI*p.melee/.52f));
            kick=Mathf.Max(0,kick-Time.deltaTime*9);
            bool fired=shots!=p.shots;
            if(fired){shots=p.shots;kick=1;}
            weapon.localPosition=new(.113f,.43f+.18f*raise,.34f-.11f*load+.21f*stab-kick*.052f);
            weapon.localRotation=Quaternion.Euler(tilt-bend-24*load-9*kick+35*sprint,-12*load,-44*load);
            if(mag) mag.localPosition=Vector3.down*(load*.17f);
            if(fitting==(int)NightWatch.Mod.Drum) mod.localPosition=v.AttachmentPosition(gun,NightWatch.Mod.Drum)-Vector3.up*(load*.17f);
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1,step=side*swing;
                hips[i].localRotation=Quaternion.Euler(Mathf.Lerp(-53*crouch,80,crawl)+step*(29+14*sprint),0,side*(4+9*crawl));
                knees[i].localRotation=Quaternion.Euler((5+93*crouch*(1-crawl))+Mathf.Max(0,step)*24,0,0);
                var elbow=new Vector3(side*.29f,.22f+.055f*step,.135f);
                Segment(arms[i],new(side*.214f,.48f,0),elbow);
                var hand=weapon.localPosition+weapon.localRotation*(i==0?new Vector3(-.052f,-.05f-.19f*load,gun==0?.08f:.22f):new Vector3(.012f,-.056f,.05f));
                if(i==0) hand=Vector3.Lerp(hand,new Vector3(-.25f,.76f+.17f*step,.22f),crawl*stride);
                Segment(sleeves[i],elbow,hand);
            }
            if(!fired) return;
            var muzzle=weapon.TransformPoint(v.muzzles[gun]);
            v.fx?.Muzzle(muzzle,weapon.forward,1,false);
            if(v.bank!=null) v.PlayNearby(v.bank.Guns[gun],muzzle,.55f,1);
        }
    }
}
