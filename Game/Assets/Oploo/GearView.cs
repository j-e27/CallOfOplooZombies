using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] lids=new Transform[4],reveals=new Transform[4];
    readonly GameObject[] skins=new GameObject[NightWatch.Catalogue.Length];
    readonly AudioClip[] voices=new AudioClip[NightWatch.Catalogue.Length];
    readonly Vector3[] muzzles=new Vector3[NightWatch.Catalogue.Length];
    readonly GameObject[,] previews=new GameObject[4,NightWatch.Catalogue.Length];
    readonly int[] displayed=new int[4];
    int gearIndex;
    static bool loggedAxis;
    // The OBJ files carry the muzzle on +Z and up on +Y (make_guns.py). Unity's OBJ import
    // mirrors X only and keeps +Z, so the model's forward already matches the camera's
    // forward: no rotation here. (Turning the models 180 degrees pointed every gun at the
    // player, with the muzzle flash behind the camera.)
    static readonly Quaternion GunMount=Quaternion.identity;
    static Transform Group(Transform parent,string name,Vector3 position)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=position;
        return t;
    }

    // Loads Resources/Weapons/<key>.obj, a mesh with four material slots (metal,
    // wood, accent, glow), and dresses it with the view's own materials.
    Transform Mount(Transform parent,string key,Material[] palette,out Vector3 muzzle)
    {
        var root=Group(parent,key,Vector3.zero);
        muzzle=new Vector3(0,.03f,.30f);
        var asset=Resources.Load<GameObject>("Weapons/"+key);
        if(asset==null) return root;
        var model=Object.Instantiate(asset,root,false);
        model.name=key;
        model.transform.localPosition=new Vector3(0,-.004f,.07f);
        model.transform.localRotation=GunMount;
        model.transform.localScale=Vector3.one*.88f;
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var painter=filter.GetComponent<MeshRenderer>();
            if(painter==null) continue;
            painter.sharedMaterials=palette;
            painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            painter.receiveShadows=false;
            var mesh=filter.sharedMesh;
            if(mesh==null) continue;
            var box=mesh.bounds;
            if(!loggedAxis && key=="op12")
            {
                loggedAxis=true;
                Debug.Log($"Weapon axis {key}: bounds min={box.min} max={box.max}");
            }
            var tip=new Vector3(box.center.x,box.max.y,box.max.z+.03f);
            muzzle=model.transform.localPosition+model.transform.localRotation*Vector3.Scale(model.transform.localScale,tip);
        }
        return root;
    }

    void BuildGear(Material iron,Material wood,Material brass,Material[] light)
    {

        var timber=new Material(GameObject.Find("Village street detail/Deck").GetComponent<Renderer>().sharedMaterial);
        timber.color=new Color(.64f,.38f,.19f);
        timber.mainTextureScale=new Vector2(1.7f,.18f);
        var patina=WeatheredMesh.Finish(iron,new[]{"565B63","242731","985A37","AF906A","46576E"},.45f);
        voices[0]=zap;
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
        {
            var item=NightWatch.Catalogue[i];
            if(i>0)
                voices[i]=Tone(item.Name,new[]{0,325,76,185,470,235,150,262,196,392,110,494}[i],item.Interval+.1f,.42f);
            var accent=i==0?light[0]:light[1+(i-1)%(light.Length-1)];
            skins[i]=Mount(blaster,item.Key,new[]{patina,wood,brass,accent},out muzzles[i]).gameObject;
            if(i>0) skins[i].SetActive(false);
        }
        for(int i=0;i<3;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.HouseWall+i];
            Vector3 n=i==0?Vector3.right:i==1?NightWatch.MillRotation*Vector3.right:NightWatch.Aisle;
            var board=Group(root,"Wall • "+NightWatch.Catalogue[1+i].Name,p);
            board.rotation=Quaternion.LookRotation(n);
            Shape(board,"Panel",new(0,0,.064f),new(1.63f,.73f,.088f),iron);
            foreach(int s in new[]{-1,1})
            {
                Shape(board,"Edge",new(0,.326f*s,0),new(1.57f,.017f,.02f),brass);
                Shape(board,"Clip",new(s*.75f,0,0),new(.022f,.59f,.025f),light[i+1]);
            }
            var tint=light[i+1];
            Shape(board,"Profile",Vector3.zero,new(.64f,.14f,.041f),tint);
            Shape(board,"Profile",new(.397f,.033f,0),new(.42f,.055f,.04f),tint);
            Shape(board,"Profile",new(-.37f,0,0),new(.29f,.08f+i*.052f,.04f),tint);
            Shape(board,"Profile",new(-.18f,-.116f,0),new(.089f,.24f,.04f),tint).localRotation=Quaternion.Euler(0,0,-18);
            for(int j=0;j<=i;j++) Shape(board,"Pip",new(.15f+.09f*j,-.18f,0),new(.05f,.05f,.04f),tint);
        }
        for(int i=0;i<4;i++)
        {
            var chest=Group(root,"Random box",NightWatch.Sites[(int)NightWatch.Site.GardenBox+i]-Vector3.up*.24f);
            chest.rotation=Quaternion.Euler(0,i==1?90:0,0);
            var block=chest.gameObject.AddComponent<BoxCollider>();
            block.center=new(0,-.42f,0);block.size=new(1.59f,1,.76f);
            Shape(chest,"Recess",new(0,-.5f,0),new(1.48f,.78f,.63f),iron);
            for(int j=0;j<5;j++)
                Shape(chest,"Oak stave",new(0,-.769f+j*.153f,0),new(1.54f,.145f,.69f),timber);
            Shape(chest,"Base",new(0,-.853f,0),new(1.59f,.103f,.75f),iron);
            Shape(chest,"Rim",new(0,-.109f,0),new(1.59f,.073f,.75f),iron);
            Shape(chest,"Luminous seam",new(0,-.056f,0),new(1.55f,.032f,.707f),light[1]);
            lids[i]=Group(chest,"Hinge",new(0,0,.37f));
            var lid=lids[i];
            Shape(lid,"Lid frame",new(0,.026f,-.37f),new(1.61f,.134f,.76f),iron);
            for(int j=0;j<4;j++)
                Shape(lid,"Lid stave",new(0,.102f,-.094f-j*.183f),new(1.53f,.04f,.174f),timber);
            Shape(lid,"Inset",new(0,-.048f,-.37f),new(1.42f,.021f,.564f),timber);
            for(int s=-1;s<=1;s+=2)
            {
                Shape(chest,"Corner iron",new(.691f*s,-.467f,0),new(.114f,.799f,.742f),iron);
                Shape(lid,"Lid strap",new(.691f*s,.049f,-.37f),new(.116f,.177f,.77f),brass);
                Shape(chest,"Grip",new(.8f*s,-.41f,0),new(.07f,.07f,.39f),brass);
                foreach(float z in new[]{-.16f,.16f})
                    Shape(chest,"Bracket",new(.78f*s,-.41f,z),new(.09f,.162f,.071f),iron);
                foreach(float y in new[]{-.747f,-.47f,-.18f})
                    Shape(chest,"Rivet",new(.69f*s,y,-.374f),new(.047f,.047f,.023f),brass,PrimitiveType.Sphere);
                Shape(chest,"Runner",new(.56f*s,-.909f,0),new(.17f,.067f,.69f),wood);
                Shape(lid,"Inlay",new(0,.126f,-.37f+.245f*s),new(1.26f,.014f,.017f),brass);
                var sign=Group(chest,"Enamel",new(.354f*s,-.455f,-.356f));
                Shape(sign,"Bezel",Vector3.zero,new(.368f,.368f,.018f),brass).localRotation=Quaternion.Euler(0,0,45);
                Shape(sign,"Enamel",new(0,0,-.012f),new(.338f,.338f,.018f),iron).localRotation=Quaternion.Euler(0,0,45);
                void Mark(float x,float y,float a)=>Shape(sign,"Neon",new(x,y,-.032f),new(.033f,.045f,.017f),light[1]).localRotation=Quaternion.Euler(0,0,a);
                for(int j=0;j<=10;j++)
                {
                    float a=(170-23*j)*Mathf.Deg2Rad;
                    Mark(.084f*Mathf.Cos(a),.059f+.081f*Mathf.Sin(a),a*Mathf.Rad2Deg);
                }
                Mark(.017f,-.029f,-40);
                Mark(0,-.058f,0);
                Shape(sign,"Dot",new(0,-.123f,-.032f),new(.045f,.045f,.02f),light[1],PrimitiveType.Sphere);
            }
            Shape(chest,"Lock plate",new(0,-.241f,-.385f),new(.155f,.29f,.03f),iron);
            Shape(lid,"Hasp",new(0,-.067f,-.787f),new(.095f,.241f,.036f),brass);
            Shape(chest,"Lamp",new(0,-.253f,-.411f),new(.06f,.06f,.024f),light[0],PrimitiveType.Sphere);
            reveals[i]=Group(chest,"Prize",new(0,.35f,0));
            for(int j=1;j<skins.Length;j++)
            {
                var preview=Object.Instantiate(skins[j],reveals[i],false);
                preview.transform.localScale=Vector3.one*1.95f;
                previews[i,j]=preview;
            }
        }
    }

    void DrawGear(NightWatch state)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        flash.transform.localPosition=muzzles[selected];
        if(gearIndex!=selected)
        {
            if(gearIndex!=0) skins[gearIndex].SetActive(false);
            gearIndex=selected;
            if(selected!=0) skins[selected].SetActive(true);
        }
        for(int i=0;i<4;i++)
        {
            var chest=lids[i].parent.gameObject;
            bool live=(int)state.ActiveBox==(int)NightWatch.Site.GardenBox+i;
            chest.SetActive(live);
            if(!live) continue;
            float left=(int)state.Box==(int)NightWatch.Site.GardenBox+i?state.OfferTime:0;
            float open=left<=0?0:Mathf.Clamp01((11.2f-left)*3);
            lids[i].localRotation=Quaternion.Euler(81*open,0,0);
            var prize=reveals[i];
            prize.gameObject.SetActive(open>0);
            if(open==0) continue;
            prize.localPosition=Vector3.up*(.45f*open+.04f*Mathf.Sin(left*5));
            prize.localRotation=Quaternion.Euler(-9,90+32*Mathf.Sin(left*1.8f),14);
            int next=left>10?1+(int)(left*12)%(NightWatch.Catalogue.Length-1):System.Array.IndexOf(NightWatch.Catalogue,state.Offer);
            if(displayed[i]==next) continue;
            if(displayed[i]!=0) previews[i,displayed[i]].SetActive(false);
            previews[i,next].SetActive(true);
            displayed[i]=next;
        }
    }
}
