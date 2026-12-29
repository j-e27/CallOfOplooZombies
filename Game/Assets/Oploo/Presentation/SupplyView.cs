using UnityEngine;

public sealed partial class WatchView
{
    internal bool PreviewDrink(System.Action<string> capture)
    {
        bool purchase=drinkTime>0;
        bool gun=blaster.gameObject.activeSelf;
        blaster.gameObject.SetActive(false);
        foreach(var (frame,name) in new[]{(.31f,"Raise"),(.58f,"Sip"),(.84f,"Lower")})
        {
            PoseDrink(frame);
            capture("Perk"+name);
        }
        StopDrink();
        blaster.gameObject.SetActive(gun);
        Debug.Log($"Perk purchase animation passed={purchase}");
        return purchase;
    }

    internal bool PreviewRunner(System.Action<string> capture)
    {
        bool gun=blaster.gameObject.activeSelf;
        blaster.gameObject.SetActive(false);
        var forward=Vector3.ProjectOnPlane(lens.transform.forward,Vector3.up).normalized;
        var e=new NightWatch.Walker{runner=true,slot=3,hp=100,age=3,gait=1,travel=1.4f,
            heading=Quaternion.Euler(0,32,0)*-forward,position=actor.position+forward*2.35f};
        float Frame(string name,float swing,NightWatch.Attack action)
        {
            // Unity skins each renderer once per frame, even across camera captures.
            var runner=new Hollow(actor.parent,wardrobe);
            e.attack=action;e.swing=swing;
            runner.Pose(e,9,swing>0?1:4);
            capture("Runner"+name);
            runner.body.gameObject.SetActive(false);
            Object.Destroy(runner.body.gameObject);
            // Left shoulder to the end of the left hand, along the committed attack.
            return Vector3.Dot(e.pose[4].b-e.pose[3].a,e.heading);
        }
        Frame("Stride",0,NightWatch.Attack.Left);
        e.gait=0;
        float windup=Frame("Windup",.62f,NightWatch.Attack.Left);
        float swipe=Frame("Swipe",.45f,NightWatch.Attack.Left);
        float recovery=Frame("Recovery",.18f,NightWatch.Attack.Left);
        Frame("Grab",.45f,NightWatch.Attack.Grab);
        Frame("Lunge",.45f,NightWatch.Attack.Lunge);
        blaster.gameObject.SetActive(gun);
        bool reaches=swipe>windup+.1f && swipe>recovery+.1f;
        Debug.Log($"Runner reach {windup:F2}/{swipe:F2}/{recovery:F2} passed={reaches}");
        return reaches;
    }

    internal void PreviewNuke(Vector3 at)
    {
        fx.PickupCollect(at,(int)NightWatch.Prize.Nuke);
        fx.AdvanceBurstPreview(.16f);
    }
    internal void ClearPreviewFx()=>fx.Reset();
    internal void PreviewBolt(Vector3 end,bool packed,float seconds)
    {
        fx.FlyBolt(MuzzleWorld,end,NightWatch.BoltSpeed,BoltTint(packed));
        fx.Tick(seconds,actor.position);
    }
    internal void PreviewBoltBurst(Vector3 at,bool packed)
    {
        fx.BoltBurst(at,BoltTint(packed));
        fx.Tick(.05f,actor.position);
        fx.AdvanceBurstPreview(.05f);
    }
    internal void PreviewGust(Vector3 end,bool packed)
    {
        fx.Gust(MuzzleWorld,end,WindTint(packed));
        fx.Tick(.05f,actor.position);
        fx.AdvanceBurstPreview(.05f);
    }
    // Whether every glowing part of the wonder weapon in the hand has the right colour.
    internal bool ChargeShows(int gun,int count,bool packed)
    {
        int seen=0;
        foreach(var part in moving[gun])
            if(GunMesh.Glows(part.Key) && part.Value.gameObject.activeInHierarchy &&
                part.Value.GetComponent<MeshRenderer>().sharedMaterial==GunMesh.Charge(part.Key,packed)) seen++;
        return seen==count;
    }
    // Whether the middle of the power cell of the Ray Gun is well inside the picture.
    internal bool CellShows(int gun)
    {
        var at=lens.WorldToViewportPoint(moving[gun]["chargecell"].GetComponent<MeshRenderer>().bounds.center);
        return at.z>lens.nearClipPlane && at.x>.05f && at.x<.95f && at.y>.1f && at.y<.9f;
    }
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
    void BuildSites(Material oak,Material red,Material white,Material amber)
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
            // A warning board over the lock, seen from both sides.
            HouseMesh board=new(),stripes=new(),clamps=new(),lamps=new();
            const float High=-.47f;
            WarningBoard(board,stripes,new(0,High,0),width-.04f,.15f,.03f);
            for(int j=-1;j<=1;j+=2)
            {
                clamps.Box(new(j*(width*.5f-.05f),High,0),new(.05f,.2f,.07f));
                // Small lamps at both ends mark the way out.
                foreach(float side in new[]{-1f,1f})
                {
                    var at=new Vector3(j*(width*.5f-.05f),High+.14f,side*.02f);
                    clamps.Tube(at,at+Vector3.forward*side*.02f,.05f,.05f,12);
                    lamps.Tube(at+Vector3.forward*side*.02f,at+Vector3.forward*side*.045f,.04f,.032f,12);
                }
            }
            board.Attach(frame,"Warning board",white);
            stripes.Attach(frame,"Warning stripes",red);
            clamps.Attach(frame,"Clamps",EdgeFinishes().iron);
            lamps.Attach(frame,"Lock lamps",amber);
            for(int j=0;j<3;j++)
            {
                var plank=Part(frame,oak,new(0,-.72f+j*.36f,0),new(width,.18f,.08f));
                plank.localRotation=Quaternion.Euler(0,0,j==1?-8:5);
                planks[i*3+j]=plank.gameObject;
            }
        }
        BuildGardenGate();
        BuildRuinBoards(oak,white,red,amber);
        BuildStairLock(oak,white,red,amber);
    }

    Transform stairLock;
    void BuildStairLock(Material oak,Material white,Material red,Material amber)
    {
        stairLock=Group(root,"Stair barrier",NightWatch.Sites[(int)NightWatch.Site.Stairs]);
        stairLock.rotation=Quaternion.Euler(0,90,0);
        stairLock.gameObject.layer=3;
        var gate=stairLock.gameObject.AddComponent<BoxCollider>();
        gate.center=new(0,.14f,0);
        gate.size=new(1.24f,2.7f,.14f);
        // Keep a running jump over the sloping handrail from bypassing the purchase.
        var side=stairLock.gameObject.AddComponent<BoxCollider>();
        side.center=new(.55f,.16f,1.52f);
        side.size=new(.08f,2.75f,3.04f);
        HouseMesh wood=new(),board=new(),stripes=new(),lamps=new();
        foreach(float x in new[]{-.49f,.49f})
        {
            wood.Box(new(x,-.29f,0),new(.09f,1.73f,.085f));
            lamps.Tube(new(x,.56f,0),new(x,.65f,0),.044f,.04f,10);
        }
        for(int i=0;i<4;i++)
        {
            var turn=Quaternion.Euler(0,0,i%2==0?6:-4);
            wood.Box(new(0,-.92f+i*.41f,-.065f),turn*Vector3.right*1.1f,turn*Vector3.up*.21f,Vector3.forward*.05f);
        }
        WarningBoard(board,stripes,new(0,0,-.11f),1.08f,.18f,.035f);
        wood.Attach(stairLock,"Oak planks",oak);
        board.Attach(stairLock,"Warning board",white);
        stripes.Attach(stairLock,"Warning stripes",red);
        lamps.Attach(stairLock,"Lock lamps",amber);
    }
    // Boards across the collapsed corner upstairs, until the front door or the garden gate is paid for.
    Transform ruinBoards;
    void CloseRuin(bool closed)=>ruinBoards.gameObject.SetActive(closed);
    // For the smoke test, which runs while nothing of a match is there.
    internal void TryRuinBoards(bool closed)
    {
        ruinBoards.SetParent(closed?null:root,true);
        CloseRuin(closed);
        Physics.SyncTransforms();
    }
    void BuildRuinBoards(Material oak,Material white,Material red,Material amber)
    {
        const float width=Upstairs.BreakNorth-Upstairs.South;
        ruinBoards=Group(root,"Ruin lock",new(9.24f,Upstairs.Floor,(Upstairs.BreakNorth+Upstairs.South)/2));
        ruinBoards.rotation=Quaternion.Euler(0,90,0);
        ruinBoards.gameObject.layer=3;
        var blocker=ruinBoards.gameObject.AddComponent<BoxCollider>();
        blocker.center=new(0,2.3f,0);
        blocker.size=new(width+.2f,4.6f,.14f);
        HouseMesh planks=new(),board=new(),stripes=new(),lamps=new();
        foreach(float x in new[]{-width/2+.2f,.05f,width/2-.2f}) planks.Box(new(x,.78f,-.05f),new Vector3(.09f,1.56f,.07f));
        for(int i=0;i<3;i++)
        {
            var turn=Quaternion.Euler(0,0,new[]{2.5f,-3f,1.5f}[i]);
            planks.Box(new(0,.3f+i*.4f,.02f),turn*Vector3.right*(width-.06f*i),turn*Vector3.up*.19f,Vector3.forward*.045f);
        }
        WarningBoard(board,stripes,new(0,1.46f,.02f),width-.5f,.17f,.03f);
        foreach(float side in new[]{-1f,1f}) lamps.Tube(new(side*(width/2-.2f),1.56f,-.05f),new(side*(width/2-.2f),1.66f,-.05f),.045f,.036f,12);
        planks.Attach(ruinBoards,"Boards",oak);
        board.Attach(ruinBoards,"Warning board",white);
        stripes.Attach(ruinBoards,"Warning stripes",red);
        lamps.Attach(ruinBoards,"Lock lamps",amber);
    }
    internal void DrawStairLock(NightWatch state)=>stairLock.gameObject.SetActive(!state.StairsOpen && !state.Versus);
    void DrawSites(NightWatch state,NightWatch hands)
    {
        DrawStairLock(state);
        CloseRuin(!state.StreetOpen);
        porch.SetAccess(true,state.StreetOpen);
        gardenGate.Draw(state.StreetOpen);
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
        DrawGear(state,hands);
        DrawMill(state);
        DrawChurch(state);
        ShowClosures(state.Field);
    }
    // The latch click under every action that worked; EventAudio adds what the action was.
    public void ConfirmPurchase()=>sound.PlayOneShot(click,.3f);
}

public partial class VillageWalk
{
    Vector3 Facing=>Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
    int LocalAction()=>watch.DefenceAt(transform.position);
    void Interact()
    {
        bool open=Control(Bind.Interact).wasPressedThisFrame;
        // Holding Repair keeps fitting boards; NightWatch.Use's own cooldown sets the pace.
        if(!open && !Control(Bind.Repair).isPressed) return;
        if(watch.Finished) return;
        int action=LocalAction();
        if(open && action>=0)
        {
            if(watch.ActivateDefence(action))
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
        var stairFoot=new Vector3(10.03f,.08f,Upstairs.StairZ);
        bool Blocked()
        {
            Physics.SyncTransforms();
            return Physics.Linecast(stairFoot+Vector3.up,stairFoot+Vector3.up+Vector3.right*1.8f,1<<3);
        }
        watchView.Draw(watch);
        Physics.SyncTransforms();
        bool sealedPassage=true;
        for(int i=-4;i<=4;i++)
        {
            var start=kit+new Vector3(0,1,i*.25f);
            sealedPassage &= Physics.Linecast(start,start+Vector3.right*2.35f,1);
        }
        Debug.Log($"Juggernog side passage blocked={sealedPassage}");
        int before=watch.Points;
        bool stair=Blocked() && UseAt(NightWatch.Site.Stairs,stairFoot) && watch.StairsOpen &&
            !UseAt(NightWatch.Site.Stairs,stairFoot) && watch.Points==before-NightWatch.StairCost && !watch.StreetOpen;
        watchView.Draw(watch);
        stair &= !Blocked();
        Debug.Log($"Stair barrier purchase={stair}");
        int score=watch.Points;
        bool ok=stair && sealedPassage && AccessMatches(false) && !UseAt(NightWatch.Site.Cabinet,kit,repair:true) && watch.Points==score &&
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
        watchView.Draw(watch);
        ok &= !watch.StairsOpen && Blocked() && !UseAt(NightWatch.Site.Stairs,stairFoot) &&
            AccessMatches(false) && !watch.ChurchOpen && !watch.ShortcutOpen && !watch.Ward && !watch.StreetOpen && !watch.MillOpen && !watch.Powered && watch.MaxHealth==NightWatch.PlayerHealth &&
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
                watchView.SettleGates();
                watchView.Draw(watch);
                LateUpdate();
                if(name=="PerkPurchase") ok &= watchView.PreviewDrink(frame=>Capture(frame+".png"));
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
            Preview(new(10.1f,.08f,-18.3f),23,"StairBarrier");
            Preview(new(5.3f,.08f,-14.5f),80,"JuggernogSide");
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
            Preview(new(-.4f,.08f,-54.4f),180,"KomThaiDay");
            ok &= watchView.PreviewRunner(name=>Capture(name+".png"));
            Preview(new(-4,.08f,-35),-112,"DikeDay");
            SetLight(true);
            Preview(new(1,.08f,-26),32,"HouseDusk");
            Preview(new(24,.08f,-18.5f),-90,"KitchenDusk");
            ok &= watch.CheckDefences(watchView,Preview);
            ok &= watch.DefenceAt(NightWatch.ChurchPoint(.3f,5.46f,.5f))<0;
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
