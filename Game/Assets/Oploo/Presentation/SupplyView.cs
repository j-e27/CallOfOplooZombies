using UnityEngine;

public sealed partial class WatchView
{
    internal void PreviewNuke(Vector3 at)
    {
        fx.PickupCollect(at,(int)NightWatch.Prize.Nuke);
        fx.AdvanceBurstPreview(.16f);
    }
    internal void ClearPreviewFx()=>fx.Reset();
    internal bool PreviewImpact()
    {
        if(!Physics.Raycast(lens.transform.position,lens.transform.forward,out var hit,8,1)) return false;
        int surface=FxSurface(hit.collider,hit.normal);
        fx.Impact(hit.point,hit.normal,surface,1);
        fx.AdvanceBurstPreview(.065f);
        Debug.Log($"Impact preview surface={surface} distance={hit.distance:F2}");
        return true;
    }
    readonly GameObject[] planks=new GameObject[6];
    readonly Transform[] locks=new Transform[2];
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
            // The player blocker belongs to the lock. Unlocking removes both in the same frame.
            frame.gameObject.layer=3;
            var blocker=frame.gameObject.AddComponent<BoxCollider>();
            blocker.center=new(0,-.8f,0);
            blocker.size=new(width+.12f,1.1f,.14f);
            if(i==1)
            {
                for(int k=-4;k<=4;k++)
                    Part(frame,green,new(k*.211f,-.87f,-.083f),new(.195f,.87f,.1f));
                Part(frame,oak,new(0,-.49f,-.08f),new(width,.1f,.16f));
            }
            Part(frame,red,new(0,-.47f,.015f),new(width,.14f,.08f));
            for(int k=-2;k<=2;k++)
                Part(frame,white,new(k*.25f,-.47f,.06f),new(.08f,.14f,.014f)).localRotation=Quaternion.Euler(0,0,-28);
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
        // Juggernog is a vending machine on the House front wall (built in RewardView).
    }
    void DrawSites(NightWatch state)
    {
        porch.SetAccess(true,state.StreetOpen);
        for(int i=0;i<2;i++)
        {
            locks[i].gameObject.SetActive(!state.StreetOpen);
            for(int j=0;j<3;j++)
            {
                var plank=planks[i*3+j];
                var scale=plank.transform.localScale;
                float width=i==0?1.38f:2;
                scale.x=Mathf.MoveTowards(scale.x,j<state.Boards(i)?width:0,Time.deltaTime*width*6);
                plank.transform.localScale=scale;
                plank.SetActive(scale.x>0);
            }
        }
        DrawGear(state);
        DrawMill(state);
        DrawChurch(state);
    }
    // The latch click under every action that worked; EventAudio adds what the action was.
    public void ConfirmPurchase()=>sound.PlayOneShot(click,.3f);
}

public partial class VillageWalk
{
    Vector3 Facing=>Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
    int LocalAction()=>watch.DefenceAt(transform.position);
    void EscapeGallery()
    {
        var landing=NightWatch.ChurchPoint(3,.08f,.48f);
        if(!HousePaths.WalkerClear(landing,.34f)) return;
        body.enabled=false;
        transform.position=landing+Vector3.up*4.85f;
        body.enabled=true;
        fallSpeed=2;
    }
    void Interact()
    {
        bool open=Control(Bind.Interact).wasPressedThisFrame;
        // Holding Repair keeps fitting boards; NightWatch.Use's own cooldown sets the pace.
        if(!open && !Control(Bind.Repair).isPressed) return;
        if(watch.Finished) return;
        int action=LocalAction();
        if(open && action>=0)
        {
            if(action==4) EscapeGallery();
            else if(watch.ActivateDefence(action))
            {
                if(action==0 || action==2) watchView.SyncDistrict(watch);
                watchView.ConfirmPurchase();
            }
            return;
        }
        int window=watch.RepairTarget(transform.position,Facing);
        if(!open && window>=0)
        {
            if(watch.Mend(window)) watchView.ConfirmPurchase();
            return;
        }
        var site=watch.Nearby(transform.position,Facing);
        if(watch.Use(site,transform.position,Facing,repair:!open)) watchView.ConfirmPurchase();
    }
    void PerkBadge(float left,float h,int kind,Color tint)
    {
        Fill(left,h-212,36,31,tint);
        overlay.PerkIcon(kind,left+18,h-196.5f,23,Ink);
    }
    void SupplyHud(float w,float h)
    {
        float leftEdge=w*.055f,effectY=h-251;
        void Effect(string title)
        {
            Fill(leftEdge,effectY,274,27,Ink);
            Fill(leftEdge,effectY,3,27,Gold);
            Caption(leftEdge+10,effectY,257,27,title,17,Gold);
            effectY-=30;
        }
        if(watch.Instant>0) Effect($"INSTA-KILL    {Mathf.CeilToInt(watch.Instant)}s");
        if(watch.Double>0) Effect($"DOUBLE POINTS    {Mathf.CeilToInt(watch.Double)}s");
        if(watch.Tombstone) Effect("TOMBSTONE SODA");
        if(watch.MealPerk) Effect(NightWatch.MealName+"   /   QUICK RELOAD");
        int perk=0;
        var perkTint=new[]{Ember,Gold,new Color(1,.61f,.24f),new Color(.49f,1,.61f)};
        if(watch.MaxHealth>NightWatch.PlayerHealth) PerkBadge(leftEdge+42*perk++,h,0,Ember);
        for(int i=0;i<NightWatch.Brands.Length;i++) if(watch.Has(i))
            PerkBadge(leftEdge+42*perk++,h,1+i,perkTint[i]);
        if(watch.Revives>0) PerkBadge(leftEdge+42*perk++,h,5,Mist);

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
            text=site==NightWatch.Site.Pack?watch.PackPrompt(key):
                site>=NightWatch.Site.Oranje && site<=NightWatch.Site.Deadshot?watch.PerkPrompt(site,key):
                site>=NightWatch.Site.HouseWall && site<=NightWatch.Site.MillBox?watch.GearPrompt(site,key):site switch
            {
                NightWatch.Site.Church=>$"[{key}]   Open   Sint Matthias    /    {NightWatch.ChurchCost} pts",
                NightWatch.Site.Shortcut=>$"[{key}]   Open   Churchyard shortcut    /    {NightWatch.ShortcutCost} pts",
                NightWatch.Site.Shrine=>watch.Ward?(watch.InSquad?"Quick Revive active":"Quick Revive ready"):watch.ReviveSoldOut?"Quick Revive sold out":watch.PerksFull?NightWatch.FullPrompt("Quick Revive"):watch.InSquad?$"[{key}]   Quick Revive   /   Faster revive   /   {NightWatch.ShrineCost} pts":$"[{key}]   Quick Revive   /   One rescue   /   {NightWatch.ShrineCost} pts",
                NightWatch.Site.Mill=>$"[{key}]   Open   De Korenbloem    /    {NightWatch.MillCost} pts",
                NightWatch.Site.Power=>watch.Powered?null:$"[{key}]   Restore village power",
                NightWatch.Site.Cabinet=>watch.MaxHealth>NightWatch.PlayerHealth?"Juggernog active":watch.PerksFull?NightWatch.FullPrompt("Juggernog"):$"[{key}]   Juggernog   /   250 HP    /    {NightWatch.CabinetCost} pts",
                _=>$"[{key}] Open Grotestraat  /  {NightWatch.StreetCost} pts      {(watch.Boards((int)site)>=3?"Boarded 3/3":$"Hold [{KeyName(Bind.Repair)}] Repair {watch.Boards((int)site)}/3")}"
            };
        }
        int window=watch.RepairTarget(transform.position,Facing);
        if(window>=0)
            text=$"{NightWatch.Windows[window].area}  {watch.fitted[window]}/3    Hold [{KeyName(Bind.Repair)}] to repair";
        int action=LocalAction();
        if(action>=0)
        {
            string key=KeyName(Bind.Interact);
            text=action switch
            {
                0=>watch.Powered?$"[{key}] Drain crossing / isolate live water":"Drain pump needs mill power",
                1=>watch.BellCooldown>0?$"Bell cooling down  {Mathf.CeilToInt(watch.BellCooldown)}s":$"[{key}] Ring defensive bell / 8s",
                2=>$"[{key}] Open Kom Thai serving hatch",
                3=>watch.PerksFull?NightWatch.FullPrompt(NightWatch.MealName):$"[{key}] Buy {NightWatch.MealName} / quick reload / {NightWatch.MealPrice} pts",
                5=>watch.Tombstone?"Tombstone Soda ready":watch.RecoveryTime>0?"Recover your gear first":watch.PerksFull?NightWatch.FullPrompt("Tombstone Soda"):$"[{key}] Tombstone Soda / {NightWatch.TombPrice} pts",
                _=>$"[{key}] Emergency drop / one way"
            };
        }
        if(watch.Powered && !watch.Drained && NightWatch.LivePool(transform.position))
            Caption(w*.5f-210,h*.41f,420,32,"LIVE WATER  /  GET OUT",22,Ember,true);

        if(watch.RecoveryTime>0)
        {
            Vector3 delta=watch.Grave-transform.position;
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            string way=Mathf.Abs(angle)<15?"Ahead":angle<0?"Left":"Right";
            Caption(w*.5f-240,h*.09f,480,32,$"Recover gear   /   {way}  {delta.magnitude:F0} m   /   {Mathf.CeilToInt(watch.RecoveryTime)}s",19,Gold,true);
        }

        if(text==null) return;
        float width=Mathf.Min(640,w-600),x=(w-width)/2,y=h*.69f;
        int end=text.IndexOf(" pts",System.StringComparison.Ordinal);
        int start=end;
        while(start>0 && char.IsDigit(text[start-1])) start--;
        bool priced=start>=0 && start<end;
        int cost=0;
        if(priced) int.TryParse(text.Substring(start,end-start),out cost);
        bool shortfall=cost>watch.Points;
        Color accent=shortfall?new Color(1,.46f,.34f):priced?Gold:Mist;
        Fill(x,y,width,shortfall?76:50,new Color(.012f,.02f,.026f,.92f));
        Fill(x,y,4,shortfall?76:50,accent);
        Caption(x+12,y,width-24,48,text,20,accent,true);
        if(shortfall) Caption(x,y+43,width,27,$"Need {cost-watch.Points:N0} more points",17,Mist,true);
        if(window>=0) Fill(x,y+47,width*watch.fitted[window]/3f,3,Gold);
    }

    bool VerifySupplies()
    {
        // The milestone leaves a prepared Round 6 run behind. These checks want a fresh
        // run, with the points a player would have earned by the time they shop.
        Switch(Mode.Survive);
        watch.Grant(10000);
        bool UseAt(NightWatch.Site site,Vector3 position,bool repair=false)
        {
            var dir=(NightWatch.Sites[(int)site]-position-Vector3.up*1.52f).normalized;
            return watch.Use(site,position,dir,repair);
        }
        var front=new Vector3(10.85f,.1f,-18.77f);
        var rear=new Vector3(39.4f,.1f,-26);
        var kit=NightWatch.MachineApproach(NightWatch.Site.Cabinet);
        var porch=FindAnyObjectByType<PorchDoor>();
        bool AccessMatches(bool paid)
        {
            Physics.SyncTransforms();
            bool blockedFront=Physics.Linecast(new(10,.62f,-18.77f),new(8,.62f,-18.77f),1<<3);
            bool blockedGate=Physics.Linecast(new(39.4f,.62f,-26),new(39.4f,.62f,-29),1<<3);
            float angle=Quaternion.Angle(porch.transform.localRotation,Quaternion.identity);
            if(!paid)
            {
                var walker=new NightWatch.Walker{position=new(9.2f,.08f,-18.77f)};
                walker.ClearGate(false);
                float top=0;
                foreach(var part in porch.GetComponentsInChildren<MeshRenderer>())
                    if(part.enabled) top=Mathf.Max(top,part.bounds.max.y);
                if(top<.9f || top>=walker.PoseOrigin.y) return false;
            }
            return blockedFront!=paid && blockedGate!=paid && (paid?angle>95:angle<1);
        }
        int score=watch.Points;
        bool ok=AccessMatches(false) && !UseAt(NightWatch.Site.Cabinet,kit,repair:true) && watch.Points==score &&
            UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==1 && !watch.StreetOpen;
        ok &= UseAt(NightWatch.Site.Gate,rear) && watch.StreetOpen && !UseAt(NightWatch.Site.Porch,front);
        ok &= UseAt(NightWatch.Site.Cabinet,kit) && watch.Health==NightWatch.FieldKitHealth && !UseAt(NightWatch.Site.Cabinet,kit);
        ok &= watch.Points==score+10-NightWatch.StreetCost-NightWatch.CabinetCost;
        watchView.Draw(watch);
        ok &= AccessMatches(true);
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
        watchView.Draw(watch);
        ok &= AccessMatches(true);
        Debug.Log($"Street access after leaving House={AccessMatches(true)}");
        Debug.Log($"Street test {transform.position} health={watch.Health} score={watch.Points} passed={ok}");
        Switch(Mode.Survive);
        ok &= AccessMatches(false) && !watch.ChurchOpen && !watch.ShortcutOpen && !watch.Ward && !watch.StreetOpen && !watch.MillOpen && !watch.Powered && watch.MaxHealth==NightWatch.PlayerHealth &&
            !UseAt(NightWatch.Site.Porch,front) && watch.Points==NightWatch.StartingPoints(1);
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            void Preview(Vector3 pos,float angle,string name)
            {
                body.enabled=false;
                transform.position=pos;
                body.enabled=true;
                yaw=angle;pitch=name=="KermisPlan"?90:name=="KermisOverview"?32:name.StartsWith("Kermis") || name=="KomThai"?-3:9;
                watchView.Draw(watch);
                LateUpdate();
                if(name.StartsWith("Mod"))
                {
                    watchView.SettlePreview();
                    watchView.Draw(watch);
                    LateUpdate();
                }
                bool stand=name=="Convoy" || name.StartsWith("Bonnet") || name=="Evacuation" || name=="Vermist" || name=="Tombstone" || name.StartsWith("KomThai") || name.StartsWith("Kermis");
                if(stand){menuPreview=false;overlay.Begin(false);}
                bool plan=name=="KermisPlan";
                float size=view.orthographicSize;
                if(plan)
                {
                    SetLight(false);
                    view.orthographic=true;
                    view.orthographicSize=17.5f;
                }
                float near=view.nearClipPlane;
                if(name.StartsWith("Kermis")) view.nearClipPlane=1.5f;
                Capture(name+".png",1600,900);
                view.nearClipPlane=near;
                if(plan)
                {
                    view.orthographic=false;
                    view.orthographicSize=size;
                    SetLight(true);
                }
                if(stand) menuPreview=true;
                if(name=="ModReflex")
                {
                    AimView(true,.2f);
                    watchView.Draw(watch,AimBlend);
                    LateUpdate();
                    Capture("ReflexAim.png",1600,900);
                    AimView(false,.2f);
                }
            }
            UseAt(NightWatch.Site.Porch,front,repair:true);
            for(int i=0;i<102;i++) watch.Tick(TickTime,start,Vector3.forward,false);
            Preview(front,-90,"StreetLock");
            Preview(new(5.5f,.08f,-23.7f),112,"HouseBicycle");
            Preview(new(6,.08f,-19),99,"HouseEntry");
            Preview(new(6.75f,.08f,-17.8f),90,"HouseImpactBefore");
            ok &= watchView.PreviewImpact() && Capture("HouseImpact.png",1600,900);
            watchView.ClearPreviewFx();
            Preview(new(2.4f,.08f,-37),45,"SurvivalVerge");
            Preview(new(14,.08f,-35.3f),0,"CarWheels");
            Preview(kit,90,"FieldKit");
            Preview(new(17,.08f,-19),-135,"LoungeCombat");
            Preview(new(20,.08f,-20),51,"KitchenCombat");
            Preview(new(34.1f,.114f,-18.45f),-89,"PatioInward");
            Preview(new(20,.08f,-18.5f),90,"KitchenSightline");
            watchView.PreviewNuke(new(21,.53f,-18.5f));
            Capture("NukeBurst.png",1600,900);
            watchView.ClearPreviewFx();
            Preview(new(23.15f,.08f,-18.75f),180,"KitchenBoards");
            Preview(new(24,.08f,-18.5f),90,"GardenOpening");
            SetLight(false);
            Preview(new(31,.08f,-24.3f),180,"GardenHedge");
            SetLight(true);
            foreach(var site in new[]{NightWatch.Site.Mout,NightWatch.Site.DoubleTap,NightWatch.Site.Deadshot})
            {
                var back=NightWatch.MachineBack(site);
                Preview(NightWatch.MachineApproach(site)-back*.8f,Mathf.Atan2(back.x,back.z)*Mathf.Rad2Deg,"Machine"+site);
            }
            Preview(new(30,.1f,-18.3f),0,"Picnic");
            Preview(new(35.6f,.1f,-18.6f),0,"WeaponCase");
            pitch=-85;
            LateUpdate();
            Capture("Skyward.png",1600,900);
            Preview(new(30,.08f,-25.1f),-48,"GardenBrick");
            Preview(new(2,.08f,1),30,"NorthChicane");
            Preview(new(-20,.08f,-58),146,"MillCover");
            Preview(new(19,.08f,-34),56,"Roadblock");
            Preview(new(29,.114f,-19),68,"Patio");
            Preview(new(4,.08f,-18.5f),-111,"Convoy");
            Preview(new(-2,.08f,-16.8f),180,"Bonnet");
            SetLight(false);
            Preview(new(1.7f,.08f,-20.3f),-95,"BonnetDay");
            SetLight(true);
            Preview(new(1,.08f,-26),32,"HouseDusk");
            Preview(new(24,.08f,-18.5f),-90,"KitchenDusk");
            ok &= watch.CheckDefences(watchView,Preview);
            body.enabled=false;
            transform.position=NightWatch.DropExit;
            body.enabled=true;
            EscapeGallery();
            for(int frame=0;frame<100;frame++) Move(Vector3.zero,0,TickTime);
            bool escaped=transform.position.y<.3f && transform.position.y>-.1f && LocalAction()!=4;
            Debug.Log($"Gallery escape={escaped} landed={transform.position}");
            ok &= escaped;
            ok &= watch.VerifyGear(Preview);
            ok &= watch.VerifyRewards(Preview);
            ok &= watch.VerifyUpgrades(Preview);
            // Verify a fresh purchase independently of the final weapon preview.
            watchView.Draw(watch);
            ok &= AccessMatches(false);
            watch.Grant(NightWatch.StreetCost);
            ok &= UseAt(NightWatch.Site.Porch,front);
            watchView.Draw(watch);
            Debug.Log($"Street access after porch purchase={AccessMatches(true)}");
            ok &= AccessMatches(true);
        }
        Switch(Mode.Survive);
        bool repaired=UseAt(NightWatch.Site.Porch,front,repair:true);
        bool delayed=false;
        for(int i=0;i<700 && watch.Boards(0)>0;i++)
        {
            watch.Tick(TickTime,start,Vector3.forward,false);
            if(watch.Enemies.Count>0 && watch.Enemies[0].swing>0 && watch.Enemies[0].position.x<9.43f)
                delayed=true;
        }
        Debug.Log($"Board test repaired={repaired} delayed={delayed} left={watch.Boards(0)}");
        bool cleared=watch.Boards(0)==0;
        Switch(Mode.Survive);
        watch.Grant(10000);
        int held=watch.Points;
        bool holdOk=UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==1;
        holdOk &= !UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==1;
        for(int i=0;i<34;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        holdOk &= UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==2;
        for(int i=0;i<34;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        holdOk &= UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==3;
        holdOk &= !UseAt(NightWatch.Site.Porch,front,repair:true) && watch.Boards(0)==3;
        for(int i=0;i<34;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        holdOk &= UseAt(NightWatch.Site.Gate,rear,repair:true) && watch.Boards(1)==1;
        holdOk &= watch.Points==held+40;
        Debug.Log($"Hold repair boards={watch.Boards(0)}/{watch.Boards(1)} points={watch.Points} passed={holdOk}");
        return ok && repaired && delayed && cleared && holdOk;
    }
}
