using UnityEngine;

public sealed partial class WatchView
{
    GameObject live,offline;
    Transform lever;
    void BuildMill(Material iron,Material brass,Material mint,Material amber,Material warning)
    {
        BuildMillGate(iron,amber,warning);
        live=new GameObject("Mill power").gameObject;
        live.transform.SetParent(root,false);
        offline=new GameObject("Mill outage").gameObject;
        offline.transform.SetParent(root,false);
        void Part(Transform parent,Vector3 centre,Vector3 size,Material paint,float angle=0)
        {
            var t=Shape(parent,"Hardware",centre,size,paint);
            t.localRotation=Quaternion.Euler(0,0,angle);
        }
        var sign=new GameObject("Mill directions").transform;
        sign.SetParent(root,false);
        sign.position=new(3.43f,1.62f,-37.18f);
        sign.rotation=Quaternion.Euler(0,180,0);
        Part(sign,new(0,0,.06f),new(2.42f,.52f,.09f),iron);
        var label=sign.gameObject.AddComponent<TextMesh>();
        label.anchor=TextAnchor.MiddleCenter;
        label.fontSize=64;
        label.characterSize=.031f;
        label.color=new Color(1,.81f,.46f);
        label.text="DE KORENBLOEM   >";
        Drape(label);
        var panel=new GameObject("Mill generator").transform;
        panel.SetParent(root,false);
        panel.SetPositionAndRotation(NightWatch.Sites[(int)NightWatch.Site.Power],NightWatch.MillRotation);
        var casing=panel.gameObject.AddComponent<BoxCollider>();
        casing.center=new Vector3(0,-.44f,.38f);
        casing.size=new Vector3(1.48f,1.78f,.48f);
        panel.gameObject.layer=3;
        var cabinet=GunMesh.Get("power");
        cabinet.Machine(panel,"body");
        lever=new GameObject("Switch").transform;
        lever.SetParent(panel,false);
        cabinet.Machine(lever,"lever");
        foreach(float side in new[]{-1f,1f})
        {
            Vector3 p=panel.TransformPoint(new Vector3(.43f*side,.02f,.065f));
            Shape(live.transform,"Online",p,Vector3.one*.15f,mint,PrimitiveType.Sphere);
            Shape(offline.transform,"Offline",p,Vector3.one*.15f,amber,PrimitiveType.Sphere);
        }
        void LightAt(Transform parent,Vector3 pos,Color tint,float range,float strength)
        {
            var lamp=new GameObject("Mill lamp").AddComponent<Light>();
            lamp.transform.SetParent(parent,false);
            lamp.transform.position=pos;
            lamp.range=range;
            lamp.color=tint;
            lamp.intensity=strength;
            lamp.shadows=LightShadows.None;
        }
        // The warm lamp in the bay burns all night; the generator's own lamps sit on the
        // root and are faded up by DrawMill once the lever is thrown.
        LightAt(root,NightWatch.MillPoint(0,2.1f,1),new Color(1,.53f,.21f),6,2);
        // A lamp over the back door, so that the way out shows from inside and outside.
        LightAt(root,NightWatch.MillPoint(0,2.15f,0)+NightWatch.MillBackDoor*Vector3.forward*4.5f,new Color(1,.62f,.3f),5,1.6f);
        // Short power lead from the back wall of De Oude Heerlijkheid.
        var pack=NightWatch.Sites[(int)NightWatch.Site.Pack];
        Vector3 plug=NightWatch.HallPoint(-1.6f,.14f,-5.51f),socket=NightWatch.HallPoint(-1.22f,.14f,-4.91f);
        Part(root,plug+Vector3.up*.34f,new(.05f,.68f,.05f),iron);
        var cable=Shape(root,"Hardware",(plug+socket)*.5f,new(.05f,.05f,(socket-plug).magnitude),iron);
        cable.localRotation=Quaternion.LookRotation(socket-plug);
        var lamps=new Light[10];
        var strengths=new float[10];
        for(int i=0;i<lamps.Length;i++)
        {
            Vector3 pos;
            Color tint; float range;
            if(i==0){pos=NightWatch.MillPoint(0,2,-1);tint=new Color(.47f,.93f,1);range=7;}
            // Over the open door of the hall: dark until there is something to do inside.
            else if(i==7)
            {
                pos=NightWatch.HallPoint(0,3.12f,1.05f);tint=new Color(1,.72f,.42f);range=8.5f;
                var wall=NightWatch.HallPoint(0,3.34f,.25f);
                var arm=Shape(root,"Hardware",Vector3.Lerp(wall,pos+Vector3.up*.22f,.5f),new(.045f,.045f,.8f),iron);
                arm.localRotation=Quaternion.LookRotation(NightWatch.HallFront);
                foreach(var (bulb,home) in new[]{(amber,live.transform),(brass,offline.transform)})
                    Shape(home,"Hall lamp",pos+Vector3.up*.07f,Vector3.one*.17f,bulb,PrimitiveType.Sphere);
                var shade=Shape(root,"Hardware",pos+Vector3.up*.17f,new(.42f,.045f,.42f),iron,PrimitiveType.Cylinder);
                shade.localRotation=Quaternion.identity;
            }
            // On the gallery of the mill, and a beam from the grass onto the painted front.
            else if(i==8)
            {
                // The light itself hangs further out, or it burns a white spot on the boards.
                pos=NightWatch.MillPoint(-4.5f,7.75f,0);tint=new Color(1,.66f,.34f);range=7.5f;
                // A bulb under a round shade, on an arm from the wall over the door.
                Vector3 bulb=NightWatch.MillPoint(-3.66f,8.10f,0),wall=NightWatch.MillPoint(-3.22f,8.27f,0),top=NightWatch.MillPoint(-3.66f,8.27f,0);
                foreach(var (glass,home) in new[]{(amber,live.transform),(brass,offline.transform)})
                    Shape(home,"Gallery lamp",bulb,Vector3.one*.11f,glass,PrimitiveType.Sphere);
                var shade=Shape(root,"Hardware",bulb+Vector3.up*.07f,new(.34f,.03f,.34f),iron,PrimitiveType.Cylinder);
                shade.localRotation=Quaternion.identity;
                Shape(root,"Hardware",bulb+Vector3.up*.13f,new(.05f,.1f,.05f),iron);
                var arm=Shape(root,"Hardware",(wall+top)*.5f,new(.04f,.04f,.48f),iron);
                arm.localRotation=Quaternion.LookRotation(wall-top);
            }
            else if(i==9)
            {
                pos=NightWatch.MillPoint(0,.42f,-9);tint=new Color(1,.78f,.5f);range=16;
                Part(root,pos-Vector3.up*.22f,new(.3f,.34f,.3f),iron);
                Part(live.transform,pos-Vector3.up*.03f,new(.24f,.05f,.24f),amber);
            }
            else if(i==6){pos=pack+NightWatch.PackRotation*new Vector3(0,.9f,-1.3f);tint=new Color(.47f,.93f,1);range=7;}
            else
            {
                var p=new Vector3(-3-(i-1)*7,0,-44-(i-1)*4);
                // Cantilever street lamps along the mill road, lit by the generator.
                Part(root,p+new Vector3(0,2.12f,0),new(.095f,4.24f,.095f),iron);
                Part(root,p+new Vector3(0,.39f,0),new(.19f,.78f,.19f),iron);
                Part(root,p+new Vector3(0,.75f,0),new(.21f,.075f,.21f),brass);
                Part(root,p+new Vector3(.35f,3.98f,0),new(.94f,.065f,.067f),iron,32);
                Part(root,p+new Vector3(.68f,4.21f,0),new(1.46f,.09f,.09f),iron);
                Part(root,p+new Vector3(1.32f,4.16f,0),new(.81f,.15f,.39f),iron);
                pos=p+new Vector3(1.32f,3.97f,0);
                Part(live.transform,pos+Vector3.up*.09f,new(.68f,.072f,.32f),amber);
                Part(offline.transform,pos+Vector3.up*.09f,new(.68f,.072f,.32f),brass);
                tint=new Color(1,.75f,.49f);range=10;
            }
            var lamp=new GameObject("Mill lamp").AddComponent<Light>();
            lamp.transform.SetParent(root,false);
            lamp.transform.position=pos;
            lamp.color=tint;
            lamp.range=range;
            lamp.intensity=0;
            lamp.shadows=LightShadows.None;
            if(i==9)
            {
                lamp.type=LightType.Spot;
                lamp.spotAngle=46;
                lamp.innerSpotAngle=24;
                lamp.transform.rotation=Quaternion.LookRotation(NightWatch.MillPoint(0,9.3f,-2.5f)-pos);
            }
            lamps[i]=lamp;
            strengths[i]=i==9?26:i==8?2:range<9?3:6;
        }
        millLamps=lamps;
        millStrength=strengths;
        arcLamp=new GameObject("Mill arc").AddComponent<Light>();
        arcLamp.transform.SetParent(panel,false);
        arcLamp.transform.localPosition=new Vector3(.1f,-.42f,.02f);
        arcLamp.color=new Color(1,.86f,.58f);
        arcLamp.range=5.5f;
        arcLamp.intensity=0;
        arcLamp.shadows=LightShadows.None;
        // Flywheel on the casing face (lower left, clear of the status lamps):
        // it winds up with the generator.
        rotor=new GameObject("Flywheel").transform;
        rotor.SetParent(panel,false);
        rotor.localPosition=new Vector3(-.45f,-.74f,.055f);
        cabinet.Machine(rotor,"rotor");
    }

    Light[] millLamps;
    float[] millStrength;
    Light arcLamp;
    Transform rotor;
    float powerLevel,flywheelAngle,arcFlash,arcTimer,poweredAt=-1;
    internal float PowerLevel=>powerLevel;
    // Skips the start-up, for pictures taken while the clock stands still.
    internal void SettlePower()
    {
        poweredAt=Time.unscaledTime-2;
        arcFlash=0;
        SettleGates();
    }

    void DrawMill(NightWatch state)
    {
        millGate.Draw(state.MillOpen);
        live.SetActive(state.Powered);
        offline.SetActive(!state.Powered);
        lever.localRotation=Quaternion.Euler(state.Powered?0:-112,0,0);
        float dt=Mathf.Min(.05f,Time.deltaTime);
        float now=Time.unscaledTime;
        TurnSails(state.Powered,dt);
        // Wind the generator up on wall-clock time with a stuttering field: the lamps cough
        // and catch in surges over ~1.5 s before holding steady.
        if(state.Powered)
        {
            if(poweredAt<0) poweredAt=now;
            float t=now-poweredAt;
            float surge=Mathf.PerlinNoise(now*9.5f,1.7f);
            float ramp=Mathf.Clamp01(t/1.45f);
            if(t<1.45f && surge<.32f) ramp=Mathf.Max(0,ramp-.09f);
            powerLevel=Mathf.SmoothStep(0,1,ramp);
            if(t<1.45f)
            {
                arcTimer-=dt;
                if(arcTimer<=0)
                {
                    arcTimer=.05f+.18f*(1-ramp);
                    if(surge>.45f) arcFlash=Mathf.Max(arcFlash,.5f+(surge-.45f)*3.2f*(1-.6f*ramp));
                }
            }
        }
        else
        {
            poweredAt=-1;
            powerLevel=Mathf.MoveTowards(powerLevel,0,dt*4);
        }
        bool hold=powerLevel>=1;
        float hum=hold?.93f+.05f*Mathf.Sin(now*31f)+.03f*Mathf.Sin(now*11.7f+1.1f)
            :.55f+.45f*Mathf.Abs(Mathf.Sin(now*19f)*Mathf.Sin(now*7.3f+2f));
        if(millLamps!=null)
            for(int i=0;i<millLamps.Length;i++)
                millLamps[i].intensity=millStrength[i]*powerLevel*hum*(.94f+.06f*Mathf.Sin(now*13f+i*1.9f));
        // Arc flashes on switch-on and the odd slip afterwards.
        arcFlash=Mathf.Max(0,arcFlash-dt*7.5f);
        if(hold && arcLamp!=null && Mathf.PerlinNoise(now*1.7f,9.1f)>.9f && arcFlash<=0) arcFlash=.35f;
        if(arcLamp!=null) arcLamp.intensity=arcFlash*(.6f+.4f*Mathf.Abs(Mathf.Sin(now*53f)));
        // Flywheel: a slow roll that climbs to speed, with casing tremble at full power.
        if(rotor!=null)
        {
            flywheelAngle=(flywheelAngle+dt*(70f+900f*powerLevel*powerLevel))%360f;
            rotor.localRotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,flywheelAngle,0);
            float shake=.006f*powerLevel*powerLevel;
            rotor.localPosition=new Vector3(-.45f,-.74f+Mathf.Sin(now*71f)*shake,.055f+Mathf.Sin(now*59f+1f)*shake*.5f);
        }
    }
}


public partial class VillageWalk
{
    bool VerifyMill()
    {
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        menuPreview=graphics;
        void Shot(string name,float heading,float tilt=5,bool chart=false)
        {
            if(!graphics) return;
            yaw=heading;pitch=tilt;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            watchView.Draw(watch);
            if(chart) SetPaused(true,true);
            LateUpdate();
            Capture(name+".png",1600,900);
            if(chart) SetPaused(false);
            transform.rotation=Quaternion.identity;
        }
        bool Route(params Vector3[] points)
        {
            foreach(var p in points)
            {
                for(int i=0;i<460;i++)
                {
                    var d=p-transform.position;
                    d.y=0;
                    if(d.magnitude<.11f) break;
                    Walk(d,true,TickTime);
                }
                if(Vector3.Distance(transform.position,p)<.42f) continue;
                Debug.Log($"Route blocked {transform.position} heading for {p}");
                return false;
            }
            return true;
        }
        bool UseHere(NightWatch.Site site)
        {
            var dir=(NightWatch.Sites[(int)site]-transform.position-Vector3.up*1.52f).normalized;
            return watch.Use(site,transform.position,dir);
        }
        Vector3 Local(float z)=>NightWatch.MillPoint(0,0,z);
        // A picture from somewhere else, looking into the mill. The player goes back afterwards.
        void ShotFrom(string name,Vector3 spot)
        {
            var back=transform.position;
            body.enabled=false;
            transform.position=new Vector3(spot.x,back.y,spot.z);
            Shot(name,-71,-2);
            transform.position=back;
            body.enabled=true;
        }
        int score=watch.Points;
        if(!Route(new Vector3(39.4f,0,-35),new Vector3(1,0,-35))) return false;
        Shot("Checkpoint",180);
        Shot("CheckpointMap",180,0,true);
        for(int i=0;i<38;i++) Walk(Vector3.back,true,TickTime);
        if(transform.position.z< -37.4f || !Route(new Vector3(1,0,-35.6f))) return false;
        if(!UseHere(NightWatch.Site.Mill) || watch.Points!=score-NightWatch.MillCost ||
            UseHere(NightWatch.Site.Mill) || !watch.MillOpen) return false;
        watchView.Draw(watch);
        if(!Route(new Vector3(1,0,-43),new Vector3(-5,0,-48),new Vector3(-26,0,-59),Local(-10))) return false;
        // Cross the street before drainage, enter the marquee and return to the mill.
        Vector3 curb=WatchView.TentCentre-WatchView.TentTurn*Vector3.forward*4, approach=new(-8,0,-57), crossing=new(-26,0,-59);
        bool tent=Route(crossing,approach,curb,WatchView.TentCentre) &&
            Route(curb,approach,crossing,Local(-10));
        Debug.Log($"Kermis tent round trip={tent}");
        if(!tent) return false;
        Shot("FloodLine",175,4);
        Shot("MillApproach",-71,-12);
        if(!Route(Local(-5),Local(0),Local(1.45f))) return false;
        Shot("Generator",-71);
        ShotFrom("MillDark",Local(-3.4f));
        if(!UseHere(NightWatch.Site.Power) || !watch.Powered || watch.MaxHealth!=NightWatch.FieldKitHealth ||
            UseHere(NightWatch.Site.Power)) return false;
        // The capture shows the generator running, not its first spark.
        watchView.SettlePower();
        Shot("Online",-71);
        ShotFrom("MillPowered",Local(-3.4f));
        // Out through the back door, round the mill on either side and in through the front.
        Vector3 Ring(float angle,float radius)=>NightWatch.MillPoint(0,0,0)+NightWatch.MillRotation*Quaternion.Euler(0,angle,0)*Vector3.forward*radius;
        bool Lap(params float[] angles)
        {
            if(!Route(Local(0),Ring(315,2.6f),Ring(315,5.8f))) return false;
            foreach(float angle in angles) if(!Route(Ring(angle,5.8f))) return false;
            return Route(Local(-6),Local(0));
        }
        bool north=Lap(360,45,90,135),south=Lap(270,225);
        bool walkers=HousePaths.WalkerClear(Ring(315,3.9f)+Vector3.up*.08f);
        Debug.Log($"Mill back door north={north} south={south} walkers={walkers}");
        if(!north || !south || !walkers) return false;
        var inside=transform.position;
        body.enabled=false;
        Shot("MillBackDoor",NightWatch.MillBackDoor.eulerAngles.y);
        transform.position=Ring(315,7)+Vector3.up*.12f;
        Shot("MillBack",NightWatch.MillBackDoor.eulerAngles.y+180);
        transform.position=NightWatch.MillPoint(0,.12f,-4.6f);
        Shot("MillForecourt",122);
        transform.position=inside;body.enabled=true;
        if(!Route(Local(1.45f))) return false;
        Shot("PowerMap",-71,0,true);
        bool entered=false;
        for(int i=0;i<2200 && !watch.Finished && !entered;i++)
        {
            watch.Tick(TickTime,transform.position,Vector3.forward,false);
            foreach(var e in watch.Enemies)
                if(Vector3.Distance(e.position,Local(0))<3.6f){entered=true;break;}
        }
        Debug.Log($"Mill pursuit entered={entered} population={watch.Enemies.Count} location={transform.position}");
        Shot("MillPursuit",109);
        bool climbed=false;
        var upstairs=NightWatch.MillPoint(-4.05f,5.98f,0);
        for(int i=0;i<1900 && !watch.Finished && !climbed;i++)
        {
            watch.Tick(TickTime,upstairs,Vector3.forward,false);
            foreach(var e in watch.Enemies)
                if(e.position.y>5.6f){climbed=true;break;}
        }
        Debug.Log($"Mill gallery pursuit climbed={climbed} health={watch.Health}");
        return entered && climbed && VerifyNorth();

        bool VerifyNorth()
        {
            void Place(Vector3 p)
            {
                body.enabled=false;
                transform.SetPositionAndRotation(p,Quaternion.identity);
                body.enabled=true;
            }
            Vector3 N(float x,float z=0)=>NightWatch.ChurchPoint(x,0,z);
            Vector3 P(float x,float y,float z)=>NightWatch.ChurchPoint(x,y,z);
            Vector2 Rel(Vector3 p){var d=p-NightWatch.ChurchOrigin;return new(Vector3.Dot(d,NightWatch.Nave),Vector3.Dot(d,NightWatch.Aisle));}
            bool escape=VerifyChurchEscape();
            // The reported trap: walk up the nave, step to the right under the choir stair and the
            // controller jams between the low soffit and the floor. Every approach must end free
            // and able to walk back out through the east door.
            bool VerifyChurchEscape()
            {
                int pockets=ChurchAudit.Pockets();
                bool Free()
                {
                    var origin=transform.position;
                    float best=0;
                    for(int i=0;i<8;i++)
                    {
                        body.enabled=false;transform.SetPositionAndRotation(origin,Quaternion.identity);body.enabled=true;
                        var dir=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                        for(int f=0;f<24;f++) Walk(dir,true,TickTime);
                        best=Mathf.Max(best,(transform.position-origin).magnitude);
                    }
                    body.enabled=false;transform.SetPositionAndRotation(origin,Quaternion.identity);body.enabled=true;
                    return best>.5f;
                }
                bool OutRight()=>Route(N(27.65f),N(27.65f,-4.2f),N(31.1f,-3.2f),N(31.3f,2.42f),N(36.8f,2.38f));
                bool Home()
                {
                    if(transform.position.y>3f) return Route(P(-.5f,5.46f,-1.79f),P(10,0,-1.79f));
                    // From below the stair, step out sideways before heading down the nave.
                    var at=Rel(transform.position);
                    bool under=at.x<7 && at.y< -.6f && at.y> -3;
                    return (!under || Route(N(Mathf.Min(at.x,5),.3f))) && Route(N(10));
                }
                bool Excur(string name,params Vector3[] pts)
                {
                    Place(N(10)+Vector3.up*.12f);
                    bool went=Route(pts);
                    bool pass=went?Home() && OutRight():Free();
                    if(!pass) Debug.Log($"Escape {name} failed went={went} at={transform.position}");
                    return pass;
                }
                bool ok=pockets==0;
                Place(N(36.8f,2.38f)+Vector3.up*.12f);
                bool rear=Route(N(34,2.38f),N(34,-2.7f));
                for(int i=0;i<90;i++) Walk(NightWatch.Nave-NightWatch.Aisle,true,TickTime);
                rear &= Route(N(34,0),N(34,2.38f),N(36.8f,2.38f));
                Debug.Log($"Rear church corner escape={rear} at={Rel(transform.position)}");
                ok &= rear;
                // The space under the stair is open to the player and to walkers.
                Place(N(4,0)+Vector3.up*.12f);
                bool below=Route(N(4,-1.8f),N(1.6f,-1.8f),N(1.6f,0));
                bool shared=HousePaths.WalkerClear(N(4,-1.8f)+Vector3.up*.08f) && HousePaths.WalkerClear(N(1.6f,-1.8f)+Vector3.up*.08f);
                Debug.Log($"Under choir stair player={below} walkers={shared}");
                ok &= below && shared;
                ok &= Excur("right side",N(10),N(10,-3f),N(9.1f,-1.79f),N(8,-1.7f),N(5.5f,-1.8f),N(2,-1.8f));
                ok &= Excur("right aisle",N(10),N(10,-4.2f),N(4,-4.2f),N(3.6f,-1.9f));
                ok &= Excur("tower foot",N(10),N(6,-1f),N(2.2f,-1.6f),N(.2f,-2.2f));
                ok &= Excur("loft south",P(10,0,-1.79f),P(-.5f,5.46f,-1.79f),P(-1.2f,5.46f,2.0f));
                ok &= Excur("loft north",P(10,0,-1.79f),P(-.5f,5.46f,-1.79f),P(-1.2f,5.46f,-2.2f));
                // Run into the back wall of the loft along its whole width and walk away from it again.
                foreach(float across in new[]{-1.9f,-1.79f,-1.2f,-.6f,0f,.6f,1.2f,1.45f})
                {
                    Place(P(-1,5.58f,across));
                    for(int i=0;i<60;i++) Walk(-NightWatch.Nave,true,TickTime);
                    var wall=Rel(transform.position);
                    bool left=wall.x> -1.75f && wall.x< -1.4f && Route(P(-.5f,5.46f,across),P(-.5f,5.46f,-1.79f));
                    if(!left) Debug.Log($"Escape loft wall across={across} stood={wall} at={Rel(transform.position)}");
                    ok &= left;
                }
                Shot("LoftWall",-110,0);
                Place(N(4,0)+Vector3.up*.12f);
                bool foot=Route(N(2,-1.6f)) && !Route(N(.3f,-2.4f)) && Free() && Home();
                if(!foot) Debug.Log($"Escape tower wall at={transform.position}");
                ok &= foot;
                int skipped=0,wedged=0;
                for(int trial=0;trial<48;trial++)
                {
                    // Every other walk starts in the space under the stair.
                    Place((trial%2==0?N(10):N(3,-1.8f))+Vector3.up*.12f);
                    var rng=new System.Random(trial*7+3);
                    float heading=rng.Next(4)*90;
                    for(int leg=0;leg<6;leg++)
                    {
                        var dir=Quaternion.Euler(0,heading,0)*Vector3.forward;
                        for(int f=rng.Next(10,90);f>0;f--) Walk(dir,rng.Next(2)==0,TickTime);
                        heading+=rng.Next(-2,3)*45;
                    }
                    var at=transform.position;
                    var rel=Rel(at);
                    if(at.y>1.5f || rel.x< -1.6f || rel.x>33.5f || Mathf.Abs(rel.y)>4.6f){skipped++;continue;}
                    if(!(Route(N(10)) || Free()))
                    {
                        wedged++;
                        Debug.Log($"Escape fuzz trial={trial} at=({rel.x:F2},{at.y:F2},{rel.y:F2})");
                    }
                }
                ok &= wedged==0;
                Debug.Log($"Church escape={ok} pockets={pockets} fuzz skipped={skipped} wedged={wedged}");
                return ok;
            }
            Place(new(1,.12f,-15));
            for(int i=0;i<38;i++) Walk(Vector3.forward,true,TickTime);
            int start=watch.Points;
            if(transform.position.z> -12.6f || !Route(new Vector3(1,0,-14.5f)) ||
                !UseHere(NightWatch.Site.Church) || UseHere(NightWatch.Site.Church) ||
                watch.Points!=start-NightWatch.ChurchCost) return false;
            watchView.Draw(watch);
            Shot("NorthRoad",5,-5);
            bool road=Route(new(1,0,-6),new(2,0,4),new(2.2f,0,12),new(5,0,25),new(5,0,28),N(-8));
            if(!road) Place(N(-8)+Vector3.up*.12f);
            var approach=transform.position;
            Vector3 H(float x,float z)=>NightWatch.HallPoint(x,.08f,z);
            // Cross in front of the parked bus, then follow the west side of the road.
            bool square=Route(new(6,0,37.45f),new(3.35f,0,40),H(0,7));
            Shot("HallSquare",NightWatch.PackRotation.eulerAngles.y);
            bool enter=Route(H(0,1.5f),H(0,-2.35f));
            Shot("HallInside",NightWatch.PackRotation.eulerAngles.y);
            Shot("HallPerks",NightWatch.PackRotation.eulerAngles.y-48);
            bool leave=Route(H(4.3f,-2.35f),H(6.15f,-1.3f),H(6.15f,3.8f));
            Debug.Log($"Hall square={square} enter={enter} exit={leave}");
            road &= square && enter && leave;
            Place(new(14,.12f,27.5f));
            Shot("ChurchRailing",90,0);
            bool sealedSide=!Route(new Vector3(19,0,27.5f)) && transform.position.x<16.2f &&
                !HousePaths.WalkerClear(new Vector3(22,.08f,27));
            Debug.Log($"Church exterior gap closed={sealedSide}");
            road &= sealedSide;
            Place(approach);
            Shot("ChurchApproach",69,-28);
            bool nave=Route(N(0),N(6));
            Shot("Nave",69,-6);
            bool exit=Route(N(27.65f),N(27.65f,2.52f),N(36.8f,2.38f),new(52.45f,0,48.5f));
            if(!exit) Place(new(52.45f,.12f,48.5f));
            bool gate=UseHere(NightWatch.Site.Shortcut) && !UseHere(NightWatch.Site.Shortcut);
            watchView.Draw(watch);
            bool yard=Route(new(56f,0,48.5f),new(56f,0,51f),new(72.4f,0,51f),new(72.4f,0,56.4f));
            Shot("Cemetery",222);
            var cemeteryPosition=transform.position;
            Place(NightWatch.MachineApproach(NightWatch.Site.Shrine));
            Shot("QuickRevive",143.13f,10);
            bool ward=UseHere(NightWatch.Site.Shrine) && watch.Ward && !UseHere(NightWatch.Site.Shrine)
                && watch.Points==start-NightWatch.ChurchCost-NightWatch.ShortcutCost-NightWatch.ShrineCost;
            Place(cemeteryPosition);
            Shot("ChurchMap",90,0,true);
            bool free=Route(new(72.4f,0,51f),new(62.55f,0,51f),new(62.55f,0,56f),new(64.35f,0,56f),new(64.35f,0,61f),
                new(64.35f,0,56f),new(62.55f,0,56f),new(62.55f,0,51f),new(71f,0,51f),new(71f,0,34f),new(61.5f,0,34f),new(61.5f,0,28f));
            int blocked=0;
            for(int row=0;row<5;row++)
            for(int j=0;j<7;j++)
            {
                var p=new Vector3(58+row*2.62f,.34f,37+j*1.7f-row*.15f);
                if(Physics.Linecast(p-Vector3.right*1.14f,p,out var hit,1) && hit.collider.name=="Grave bed") blocked++;
            }
            Place(new(55.8f,.1f,37));
            var stone=GameObject.Find("Village street detail/Limestone").GetComponent<MeshRenderer>();
            Debug.Log($"Memorial bounds {stone.bounds} contains bed={stone.bounds.Contains(new Vector3(58,.42f,37))}");
            Shot("GravesWest",90,22);
            for(int frame=0;frame<32;frame++) Walk(Vector3.right,true,TickTime);
            bool stopped=transform.position.x<57 && transform.position.x>56.5f;
            Place(new(59.3f,.1f,38.05f));
            Shot("GravesEast",230,27);
            Place(new(58,.1f,35.6f));
            Shot("GravesSouth",0,28);
            for(int frame=0;frame<24;frame++) Walk(Vector3.forward,true,TickTime);
            bool sideStop=transform.position.z<36.55f && transform.position.z>36.1f;
            Debug.Log($"Grave beds={blocked}/35 west={stopped} south={sideStop}");
            yard &= blocked==35 && stopped && sideStop;
            Place(P(10,0,-1.79f)+Vector3.up*.12f);
            var loft=NightWatch.ChurchPoint(-.5f,5.46f,-1.79f);
            bool stairs=Route(loft);
            foreach(float across in new[]{-1.8f,0f,1.6f})
                stairs &= Physics.Linecast(NightWatch.ChurchPoint(-2,6.45f,across),
                    NightWatch.ChurchPoint(-3,6.45f,across),1<<3,QueryTriggerInteraction.Ignore);
            Shot("Loft",69,18);
            var walker=watch.Enemies[0];
            walker.position=N(13)+Vector3.up*.08f;
            for(int i=0;i<1600 && !watch.Finished && walker.position.y<5.2f;i++)
                watch.Tick(TickTime,loft,Vector3.forward,false);
            Debug.Log($"North road={road} nave={nave} exit={exit} gate={gate} yard={yard} ward={ward} free={free} stairs={stairs} pursuit={walker.position}");
            bool followed=walker.position.y>=5.2f;
            // BO2 Quick Revive: one rescue per purchase.
            for(int i=0;i<3200 && !watch.Finished && watch.Revives>0;i++)
                watch.Tick(TickTime,loft,Vector3.forward,false);
            Debug.Log($"Quick Revive charges={watch.Revives} restored={watch.Health}");
            return watch.Revives==0 && !watch.Finished && watch.Health==watch.MaxHealth && road && nave && exit && gate && yard && ward && free && stairs && followed && escape;
        }
    }
}