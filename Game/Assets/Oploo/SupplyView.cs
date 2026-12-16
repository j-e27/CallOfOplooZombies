using UnityEngine;

public sealed partial class WatchView
{
    readonly GameObject[] exits=new GameObject[2],planks=new GameObject[6],lamps=new GameObject[2];
    readonly Transform[] locks=new Transform[2];
    Transform lid;
    void BuildSites(Material oak,Material green,Material red,Material white,Material amber)
    {
        Transform Part(Transform parent,Material paint,Vector3 centre,Vector3 size)
            =>Shape(parent,"Supply",centre,size,paint);
        for(int i=0;i<2;i++)
        {
            var frame=new GameObject("Street lock").transform;
            frame.SetParent(root,false);
            frame.position=NightWatch.Sites[i];
            if(i==0) frame.rotation=Quaternion.Euler(0,90,0);
            locks[i]=frame;
            float width=i==0?1.38f:2;
            for(int j=0;j<3;j++)
            {
                var plank=Part(frame,oak,new(0,-.72f+j*.36f,0),new(width,.18f,.08f));
                plank.localRotation=Quaternion.Euler(0,0,j==1?-8:5);
                planks[i*3+j]=plank.gameObject;
            }
            // Illuminated chevrons identify the two ends of the route.
            for(int j=-1;j<=1;j+=2)
            {
                Part(frame,green,new(j*width*.48f,-.2f,0),new(.1f,1.98f,.15f));
                Part(frame,amber,new(j*width*.48f,.47f,.09f),new(.066f,.32f,.035f));
                Part(frame,amber,new(j*.115f,.51f,0),new(.31f,.056f,.045f)).localRotation=Quaternion.Euler(0,0,-j*36);
            }
        }
        var kit=NightWatch.Sites[2];
        Part(root,green,kit,new(.83f,.92f,.23f));
        Part(root,red,kit-Vector3.forward*.126f,new(.76f,.85f,.045f));
        Part(root,white,kit-Vector3.forward*.157f,new(.4f,.12f,.026f));
        Part(root,white,kit-Vector3.forward*.157f,new(.12f,.4f,.026f));
        lamps[0]=Part(root,amber,kit+new Vector3(0,.35f,-.16f),new(.55f,.038f,.04f)).gameObject;
        foreach(float side in new[]{-1f,1f})
        {
            Part(root,oak,kit+new Vector3(-.368f,side*.26f,-.155f),new(.084f,.08f,.026f));
            Part(root,green,kit+new Vector3(.29f,side*.118f,-.175f),new(.045f,.04f,.072f));
        }
        Part(root,green,kit+new Vector3(.29f,0,-.213f),new(.04f,.27f,.036f));
        var box=NightWatch.Sites[3];
        Part(root,green,box-Vector3.up*.116f,new(1.33f,.46f,.72f));
        for(int i=-1;i<=1;i+=2)
        {
            Part(root,oak,box+new Vector3(i*.48f,-.122f,0),new(.1f,.48f,.76f));
            Part(root,white,box+new Vector3(i*.48f,.033f,-.39f),new(.074f,.14f,.02f));
        }
        for(int i=0;i<4;i++)
            Part(root,oak,box+new Vector3(0,-.29f+i*.108f,-.365f),new(1.3f,.095f,.018f));
        for(int i=-1;i<=1;i+=2)
        {
            Part(root,green,box+new Vector3(i*.48f,-.125f,-.38f),new(.107f,.46f,.018f));
            Part(root,green,box+new Vector3(i*.645f,-.125f,0),new(.066f,.48f,.78f));
        }
        lid=new GameObject("Crate lid").transform;
        lid.SetParent(root,false);
        lid.position=box+new Vector3(0,.12f,.36f);
        Part(lid,oak,new(0,.06f,-.36f),new(1.39f,.12f,.77f));
        lamps[1]=Part(root,amber,box+new Vector3(0,-.12f,-.383f),new(.22f,.22f,.028f)).gameObject;
        lamps[1].transform.localRotation=Quaternion.Euler(0,0,45);
    }
    void DrawSites(NightWatch state)
    {
        for(int i=0;i<2;i++)
        {
            exits[i].SetActive(!state.StreetOpen);
            locks[i].gameObject.SetActive(!state.StreetOpen);
            for(int j=0;j<3;j++) planks[i*3+j].SetActive(j<state.Boards(i));
        }
        DrawGear(state);
        DrawMill(state);
        DrawChurch(state);
        lamps[0].SetActive(state.MaxHealth==100);
        lamps[1].SetActive(state.BonusLeft<=0);
        lid.localRotation=Quaternion.Euler(state.BonusLeft>0?68:0,0,0);
    }
    public void ConfirmPurchase()=>sound.PlayOneShot(click,.65f);
}

public partial class VillageWalk
{
    NightWatch.Site holding=NightWatch.Site.None;
    float hold;
    Vector3 Facing=>Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
    void StopUse(){holding=NightWatch.Site.None;hold=0;}
    void Interact()
    {
        var site=watch.Nearby(transform.position,Facing);
        if(holding!=site) StopUse();
        if(site==NightWatch.Site.None) return;
        var key=Control(Bind.Interact);
        bool exit=site==NightWatch.Site.Church || site==NightWatch.Site.Shortcut || site==NightWatch.Site.Mill || site==NightWatch.Site.Gate || site==NightWatch.Site.Porch;
        if(key.wasPressedThisFrame) holding=site;
        if(holding!=site) return;
        hold+=Time.deltaTime;
        if(exit && key.isPressed && hold<NightWatch.HoldTime) return;
        if(watch.Use(site,transform.position,Facing,exit && hold>=NightWatch.HoldTime)) watchView.ConfirmPurchase();
        StopUse();
    }
    void SupplyHud(float w,float h)
    {
        if(watch.Instant>0) Caption(w*.055f,h-264,310,35,$"INSTA-KILL   {Mathf.CeilToInt(watch.Instant)}s",18,Gold);
        if(watch.Double>0) Caption(w*.055f,h-299,310,35,$"DOUBLE POINTS   {Mathf.CeilToInt(watch.Double)}s",18,Gold);
        for(int i=0;i<3;i++) if(watch.Has(i))
        {
            float left=w*.055f+42*i;
            Fill(left,h-166,36,31,i==0?Ember:i==1?Gold:new Color(.37f,.95f,.71f));
            Caption(left,h-166,36,31,new[]{"OO","MM","+"}[i],16,Ink,true);
        }
        if(watch.Ward) Caption(w*.055f,h-226,300,35,"SANCTUARY",17,Gold);
        if(watch.BonusLeft>0)
            Caption(w*.055f,h-195,350,40,$"{watch.BonusName}   {Mathf.CeilToInt(watch.BonusLeft)}s",19,Gold);
        if(watch.MessageLeft>0)
        {
            Caption(w*.5f-249,h*.61f+2,500,40,watch.Message,19,Color.black,true);
            Caption(w*.5f-250,h*.61f,500,40,watch.Message,19,Gold,true);
        }
        string text=null;
        var site=watch.Nearby(transform.position,Facing);
        if(site!=NightWatch.Site.None)
        {
            var key=KeyName(Bind.Interact);
            text=site>=NightWatch.Site.Oranje?watch.PerkPrompt(site,key):
                site>=NightWatch.Site.HouseWall?watch.GearPrompt(site,key):site switch
            {
                NightWatch.Site.Church=>$"Hold [{key}]   Sint Matthias    /    {NightWatch.ChurchCost} pts",
                NightWatch.Site.Shortcut=>$"Hold [{key}]   Churchyard shortcut    /    {NightWatch.ShortcutCost} pts",
                NightWatch.Site.Shrine=>watch.Ward?"Sanctuary ready":!watch.Powered?"Requires windmill power":$"[{key}]   Sanctuary   /   One rescue   /   {NightWatch.ShrineCost} pts",
                NightWatch.Site.Mill=>$"Hold [{key}]   De Korenbloem    /    {NightWatch.MillCost} pts",
                NightWatch.Site.Power=>watch.Powered?"Power online":$"[{key}]   Restore village power",
                NightWatch.Site.Cabinet=>watch.MaxHealth>100?"Field kit equipped":$"[{key}]   Field kit   +{(watch.Powered?100:50)} max HP    /    {NightWatch.CabinetCost} pts",
                NightWatch.Site.Crate=>watch.BonusLeft>0?"Supply active":$"[{key}]   Random boost   {(watch.Powered?60:30)}s    /    {NightWatch.CrateCost} pts",
                _=>$"[{key}]   Repair {watch.Boards((int)site)}/3     •     Hold to open Grotestraat    /    {NightWatch.StreetCost} pts"
            };
        }
        if(text==null) return;
        float x=w*.5f-306,y=h*.69f;
        overlay.Panel(x,y,612,46,Ink,true);
        Caption(x,y,612,46,text,17,Mist,true);
        if(hold>0) Fill(x,y+46,612*Mathf.Clamp01(hold/NightWatch.HoldTime),3,Gold);
    }

    bool VerifySupplies()
    {
        bool UseAt(NightWatch.Site site,Vector3 position,bool held=false)
        {
            var dir=(NightWatch.Sites[(int)site]-position-Vector3.up*1.52f).normalized;
            return watch.Use(site,position,dir,held);
        }
        var front=new Vector3(10.85f,.1f,-18.77f);
        var rear=new Vector3(39.4f,.1f,-26);
        var kit=new Vector3(16.85f,.1f,-16.8f);
        var crate=new Vector3(30,.1f,-18);
        int score=watch.Points;
        bool ok=UseAt(NightWatch.Site.Porch,front) && watch.Boards(0)==1;
        ok &= UseAt(NightWatch.Site.Cabinet,kit) && watch.Health==150 && !UseAt(NightWatch.Site.Cabinet,kit);
        ok &= UseAt(NightWatch.Site.Crate,crate) && watch.BonusLeft>0 && !UseAt(NightWatch.Site.Crate,crate);
        ok &= UseAt(NightWatch.Site.Gate,rear,true) && watch.StreetOpen && !UseAt(NightWatch.Site.Porch,front,true);
        ok &= watch.Points==score+10-NightWatch.StreetCost-NightWatch.CabinetCost-NightWatch.CrateCost;
        watchView.Draw(watch);
        body.enabled=false;
        transform.SetPositionAndRotation(front,Quaternion.identity);
        body.enabled=true;
        for(int i=0;i<80;i++) Walk(Vector3.left,false,TickTime);
        ok &= transform.position.x<8;
        foreach(var p in new Vector3[]{new(2,0,-18.77f),new(2,0,-35),new(39.4f,0,-35),new(39.4f,0,-25)})
        {
            for(int i=0;i<440;i++)
            {
                var delta=p-transform.position;
                delta.y=0;
                if(delta.magnitude<.12f) break;
                Walk(delta,true,TickTime);
            }
            if(Vector3.Distance(transform.position,p)>.45f)
            {
                Debug.Log($"Street loop blocked at {transform.position} heading for {p}");
                ok=false;
                break;
            }
        }
        ok &= VerifyMill();
        Debug.Log($"Street test {transform.position} health={watch.Health} bonus={watch.Effect} score={watch.Points} passed={ok}");
        Switch(Mode.Survive);
        ok &= !watch.ChurchOpen && !watch.ShortcutOpen && !watch.Ward && !watch.StreetOpen && !watch.MillOpen && !watch.Powered && watch.MaxHealth==100 && watch.BonusLeft==0 &&
            !UseAt(NightWatch.Site.Porch,front,true) && watch.Points==0;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            void Preview(Vector3 pos,float angle,string name)
            {
                body.enabled=false;
                transform.position=pos;
                body.enabled=true;
                yaw=angle;pitch=9;
                watchView.Draw(watch);
                LateUpdate();
                Capture(name+".png",1600,900);
            }
            UseAt(NightWatch.Site.Porch,front);
            for(int i=0;i<102;i++) watch.Tick(TickTime,start,Vector3.forward,false);
            Preview(front,-90,"StreetLock");
            Preview(kit,0,"FieldKit");
            Preview(crate,0,"Supplies");
            Preview(new(29,.114f,-19),68,"Patio");
            Preview(new(4,.08f,-18.5f),-111,"Convoy");
            Preview(new(1,.08f,-26),32,"HouseDusk");
            Preview(new(24,.08f,-18.5f),-90,"KitchenDusk");
            ok &= watch.VerifyGear(Preview);
            ok &= watch.VerifyRewards(Preview);
        }
        Switch(Mode.Survive);
        bool repaired=UseAt(NightWatch.Site.Porch,front);
        bool delayed=false;
        for(int i=0;i<700 && watch.Boards(0)>0;i++)
        {
            watch.Tick(TickTime,start,Vector3.forward,false);
            if(watch.Enemies.Count>0 && watch.Enemies[0].swing>0 && watch.Enemies[0].position.x<9.43f)
                delayed=true;
        }
        Debug.Log($"Board test repaired={repaired} delayed={delayed} left={watch.Boards(0)}");
        return ok && repaired && delayed && watch.Boards(0)==0;
    }
}
