using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Random=UnityEngine.Random;

public sealed partial class NightWatch
{
    // A wave that never ends and never spawns by itself.
    internal void Stage(int round,int points)
    {
        active.Clear();fallen.Clear();
        Round=round;State=Phase.Wave;Timer=0;SparrowRound=false;
        pending=40;spawnTime=1e9f;dropThreshold=1e9f;dropReady=false;Points=points;MessageLeft=0;NameTime=0;
    }
    internal void HoldSpawns(){spawnTime=1e9f;}
    internal void StageMussen(int count){SparrowRound=true;SparrowCount=count;pending=3;}
    internal void Launch(Vector3 player,int hp){LaunchSparrow(player,hp);active[^1].hp=hp;}
    internal void StageWeir(){giant.Open=true;MillOpen=true;paths.SetSouth(true);}
    internal void WakeNow(int hp){giant.Wake(Round,1);giant.hp=giant.max=hp;}
    internal void CastParty(Vector3 farmer,Vector3[] pigs,Vector3 to,int hp,int pigHp)
    {
        var f=Farmer(farmer,to);f.hp=hp;f.age=2;active.Add(f);
        foreach(var q in pigs){var w=Pig(q,to);w.hp=pigHp;w.age=2;active.Add(w);}
    }
    internal void PressDone(){PressTime=Mathf.Min(PressTime,PackWait);}
    internal void SetFitting(Mod m){Fitted=m;}
    // The local player's seat, played by the same rules as a bot.
    internal void Drive(OplooParty.Member m,float dt)
    {
        Survey(dt);
        m.bot=3;(m.mind??=new Bot(this,m)).Step(dt);m.bot=0;
    }
    internal void NoWounds(bool on){var r=Rules;r.Health=on;Rules=r;}
    internal void StagePower(){Powered=true;}
    internal void FullAmmo(){Ammo=Capacity;Frags=4;Lures=2;Cooldown=ReadyIn=0;}
    internal void Carry(Gear g,bool packed){Equip(g);Packed=packed;Ammo=Capacity;Reserve=Gear.ReserveCount(Current,packed,Capacity);NameTime=0;ReadyIn=0;Spare=null;}
    internal void RollLands(){if(OfferTime>BoxWait) OfferTime=BoxWait-.01f;}
    internal bool OnPath(Vector3 p)=>HousePaths.WalkerClear(p) && paths.Connected(p);
    internal Walker Cast(Vector3 at,Vector3 to,int hp)
    {
        var way=to-at;way.y=0;
        var w=new Walker{slot=serial++,position=at,heading=way.normalized,hp=hp,age=2,gait=1,runner=PaceOf(Round,serial-1)==Pace.Sprint,
            travel=serial*.7f};
        active.Add(w);
        return w;
    }
    // A shot from a team mate.
    internal void MateHit(Walker w,int damage,bool head)
    {
        if(w.hp<=0) return;
        w.hp-=damage;w.stagger=.19f;w.critical=head;w.swing=0;
        var p=w.PoseOrigin+Vector3.up*(head?1.55f:1.15f);
        w.MarkHit(p,head,w.hp<=0);
        FleshHit?.Invoke(p,head,w.hp<=0,false);
        if(w.hp<=0){active.Remove(w);fallen.Add(w);}
    }
}

public partial class VillageWalk
{
    const int FilmRate=60;
    string filmOut="film";
    int filmScale=2,filmStep=1,filmW=1920,filmH=1080;
    RenderTexture filmTarget,filmSmall;
    Texture2D filmFrame;
    readonly Queue<Task> filmJobs=new();
    float vyaw,vpitch;
    NightWatch.Walker prey;
    float lastFire=-9,lastOn=-9;
    bool filmHud;

    static string Arg(string name,string other)
    {
        var a=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(a,name);
        return i>=0 && i+1<a.Length?a[i+1]:other;
    }

    IEnumerator Trailer()
    {
        filmOut=Arg("-out","film");
        showFps=false;
        filmScale=int.Parse(Arg("-ss","2"));
        filmStep=int.Parse(Arg("-step","1"));
        string wanted=","+Arg("-shots","all")+",";
        Array.Copy(Defaults,bindings,Defaults.Length);
        Time.captureFramerate=FilmRate;
        Application.targetFrameRate=-1;
        QualitySettings.vSyncCount=0;
        QualitySettings.lodBias=Mathf.Max(QualitySettings.lodBias,3);
        for(int i=0;i<3;i++) yield return null;
        AudioListener.volume=0;FilmSound.Ear=view.transform;
        watchView.SetMix(1,.7f);
        filmTarget=new RenderTexture(filmW*filmScale,filmH*filmScale,24,RenderTextureFormat.ARGB32);
        filmSmall=new RenderTexture(filmW,filmH,0,RenderTextureFormat.ARGB32);
        filmFrame=new Texture2D(filmW,filmH,TextureFormat.RGB24,false);
        view.enabled=false;
        view.targetTexture=filmTarget;
        Directory.CreateDirectory(filmOut);
        yield return null;
        var list=new (string name,Func<IEnumerator> make)[]{
            ("street",NewStreet),("junction",NewJunction),("shops",NewShops),("troon",NewTroon),("dusk2",NewDusk),
            ("bike",NewBike),("super",NewSuper),("waard",NewWaard),("snack",NewSnack),("avia",NewAvia),("hall",NewHall),("hall2",NewHall2),("waard2",NewWaard2),("snack2",NewSnack2),("truck",NewTruck),
            ("rise",NewRise),("graves",NewGraves),("fence",NewFence),("sill",NewSill),("vloet",NewVloet),("glass",NewGlass),("camo",NewCamo),("camos",CamoStills),
            ("busv",NewBus),("darkfair",NewFair),("wounded",NewWounded),("finale",NewFinale),
            ("fall5",NewFall5),("fall10",NewFall10),("fall10b",NewFall10B),("fall15",NewFall15),
            ("mill",FilmMill),("church",FilmChurch),("water",FilmWater),("dusk",FilmDusk),("horde",FilmHorde),
            ("house",FilmHouse),("kitchen",FilmKitchen),("garden",FilmGarden),("box",FilmBox),("ray",FilmRay),
            ("wiek",FilmWiek),("busout",FilmBusOut),("busin",FilmBusIn),("pack",FilmPack),("packed",FilmPacked),("kermis",FilmKermis),("cycloon",FilmCycloon),("fair",FilmFair),
            ("upstairs",FilmUpstairs),("mg",FilmMg),("scope",FilmScope),("mussen",FilmMussen),("feed",FilmFeed),("farmer",FilmFarmer),("farmer2",FilmFarmer2),
            ("wake",FilmWake),("boss",FilmBoss),("boss2",FilmBoss2),
            ("coop",FilmCoop),("thai",FilmThai),("end",FilmEnd),
            ("teams",()=>FilmMatch("teams")),
            ("teams2",()=>FilmMatch("teams2")),
            ("teams3",()=>FilmMatch("teams3")),
            ("teams4",()=>FilmMatch("teams4")),
            ("everyone",()=>FilmMatch("everyone")),
            ("everyone2",()=>FilmMatch("everyone2")),
            ("everyone3",()=>FilmMatch("everyone3")),
            ("gungame",()=>FilmMatch("gungame")),
            ("gungame2",()=>FilmMatch("gungame2")),
            ("gungame3",()=>FilmMatch("gungame3"))};
        foreach(var item in list)
        {
            if(!wanted.Contains(",all,") && !wanted.Contains(","+item.name+",")) continue;
            Random.InitState(7+item.name.Length*31);
            vyaw=vpitch=0;prey=null;lastFire=lastOn=-9;mates.Clear();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            IEnumerator run=null;
            // One shot must never stop the others.
            while(true)
            {
                object now;
                try{run??=item.make();if(!run.MoveNext()) break;now=run.Current;}
                catch(Exception e){Debug.LogError("Film "+item.name+" failed: "+e);break;}
                yield return now;
            }
            foreach(var m in mates) if(m.model) Destroy(m.model.gameObject);
            mates.Clear();
            CloseWave();
            Debug.Log($"Film {item.name} done in {clock.Elapsed.TotalSeconds:F1}s");
        }
        while(filmJobs.Count>0) filmJobs.Dequeue().Wait();
        Debug.Log("Film finished");
        Application.Quit(0);
    }

    // ---- recording
    string filmName;int filmIndex,filmFrom,filmTo;
    void OpenShot(string name)
    {
        CloseWave();
        filmName=name;filmIndex=0;filmFrom=0;filmTo=int.MaxValue;
        // -part name:from:to,... keeps only those seconds of a shot. The rest is played all the same.
        foreach(var part in Arg("-part","").Split(','))
        {
            var q=part.Split(':');
            if(q.Length==3 && q[0]==name){filmFrom=int.Parse(q[1])*FilmRate;filmTo=int.Parse(q[2])*FilmRate;}
        }
        Directory.CreateDirectory(Path.Combine(filmOut,name));
        FilmSound.Frame=0;
        FilmSound.Log=new StreamWriter(Path.Combine(filmOut,name+".tsv"));
    }
    void CloseWave(){FilmSound.Log?.Dispose();FilmSound.Log=null;}

    // One frame: picture when wanted.
    void Roll(bool keep)
    {
        if(!keep) return;
        int index=filmIndex++;FilmSound.Frame=filmIndex;
        if(index%filmStep!=0 || index<filmFrom || index>=filmTo) return;
        overlay?.CaptureCamera(view);
        Canvas.ForceUpdateCanvases();
        view.Render();
        Graphics.Blit(filmTarget,filmSmall);
        var old=RenderTexture.active;
        RenderTexture.active=filmSmall;
        filmFrame.ReadPixels(new Rect(0,0,filmW,filmH),0,0,false);
        RenderTexture.active=old;
        var raw=filmFrame.GetRawTextureData();
        string path=Path.Combine(filmOut,filmName,index.ToString("00000")+".jpg");
        int w=filmW,h=filmH;
        filmJobs.Enqueue(Task.Run(()=>File.WriteAllBytes(path,ImageConversion.EncodeArrayToJPG(raw,GraphicsFormat.R8G8B8_SRGB,(uint)w,(uint)h,0,96))));
        while(filmJobs.Count>10) filmJobs.Dequeue().Wait();
    }

    // ---- staging
    void Stand(Vector3 p,float heading,float tilt=2)
    {
        body.enabled=false;fallSpeed=0;
        transform.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
        body.enabled=true;
        yaw=heading;pitch=tilt;
        Physics.SyncTransforms();
    }
    void Survive(int round,int points,bool roads,Vector3 at,float heading)
    {
        sparrowBlend=0;
        rules=NightWatch.MatchRules.Default;
        startingRound=1;
        Switch(Mode.Survive);
        Cursor.lockState=CursorLockMode.None;
        if(roads) watch.TestOpenRoads();
        watch.Stage(round,points);
        SetLight(true);
        Stand(at,heading);
        Quiet();
        wounds.Clear();
    }
    void Quiet()
    {
        hudRound=watch.Round;hudPhase=NightWatch.Phase.Wave;bannerAt=-99;hudPoints=watch.Points;hudCleared=watch.Cleared;
    }
    // One tick of play, in the order of the real game.
    void Play(Vector3 way,bool sprint,bool fire,bool held,bool aim,bool reload=false)
    {
        transform.rotation=Quaternion.Euler(0,yaw,0);
        Walk(way==Vector3.zero?way:transform.InverseTransformDirection(way),sprint,TickTime);
        TakeSeat();
        watch.SettleRiders();
        watch.HoldSpawns();
        watch.NoWounds(true);
        watch.Tick(TickTime,TickPosition,Quaternion.Euler(pitch,yaw,0)*Vector3.forward,fire,reload,false,aim,held);
        watch.NoWounds(false);
        watch.TestHeal();
        watch.ShowRiders(0);
        MoveWithBus();
        AimView(aim && watch.Reload<=0,TickTime);
        watchView.Draw(watch,AimBlend);
        Physics.SyncTransforms();
    }
    // Turns towards the next zombie the way a person does, and pulls against the recoil.
    bool Pilot(float idle,float reach,float cone=2.2f,float wait=0,float chest=0,float settle=.10f,float arc=75)
    {
        var eye=transform.position+Vector3.up*watch.EyeHeight;
        Vector3 Spot(NightWatch.Walker w)=>Vector3.Lerp(w.Skull,w.PoseOrigin+Vector3.up*1.1f,chest);
        bool Good(NightWatch.Walker w,float limit)
        {
            var d=Spot(w)-eye;
            if(w.hp<=0 || w.age<.65f || d.magnitude>reach) return false;
            if(Mathf.Abs(Mathf.DeltaAngle(yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg))>limit) return false;
            return !Physics.Linecast(eye,Spot(w),1,QueryTriggerInteraction.Ignore);
        }
        if(prey!=null && (!Good(prey,arc+20) || prey.hp<=0)) prey=null;
        if(prey==null)
        {
            float best=1e9f;
            foreach(var w in watch.Enemies)
            {
                if(!Good(w,arc)) continue;
                var d=Spot(w)-eye;
                float score=d.magnitude+.07f*Mathf.Abs(Mathf.DeltaAngle(yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg));
                if(score<best){best=score;prey=w;}
            }
        }
        float goalYaw=idle,goalPitch=2;
        if(prey!=null)
        {
            var d=Spot(prey)-eye;
            goalYaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            goalPitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
        }
        float t=Time.time;
        goalYaw+=(Mathf.PerlinNoise(t*1.3f,3)-.5f)*.7f;
        goalPitch+=(Mathf.PerlinNoise(7,t*1.1f)-.5f)*.5f;
        yaw=Mathf.SmoothDampAngle(yaw,goalYaw-.7f*watch.Kick.x,ref vyaw,settle,600,TickTime);
        pitch=Mathf.SmoothDampAngle(pitch,goalPitch+.7f*watch.Kick.y,ref vpitch,settle,400,TickTime);
        float wide=cone+1;
        if(prey!=null) wide+=Mathf.InverseLerp(8,1.5f,(prey.position-transform.position).magnitude)*8;
        bool on=prey!=null && Mathf.Abs(Mathf.DeltaAngle(yaw+watch.Kick.x,goalYaw))<wide && Mathf.Abs(Mathf.DeltaAngle(pitch-watch.Kick.y,goalPitch))<wide;
        if(on) lastOn=t;
        if(watch.Automatic && t-lastOn<.16f) on=true;
        if(!on || t-lastFire<wait) return false;
        lastFire=t;
        return true;
    }
    // Zombies on ground they can really walk on, between two distances in front of a point.
    int Crowd(int count,float near,float far,float course,float half,int hp,bool sight=true)
    {
        int made=0;
        var p=transform.position;
        for(int tries=0;tries<4000 && made<count;tries++)
        {
            float a=(course+Random.Range(-half,half))*Mathf.Deg2Rad,r=Random.Range(near,far);
            var q=new Vector3(p.x+Mathf.Sin(a)*r,.08f,p.z+Mathf.Cos(a)*r);
            if(!watch.OnPath(q)) continue;
            if(sight && Physics.Linecast(p+Vector3.up*1.5f,q+Vector3.up*1.5f,1,QueryTriggerInteraction.Ignore)) continue;
            bool close=false;
            foreach(var w in watch.Enemies) if((w.position-q).sqrMagnitude<.8f) close=true;
            if(close) continue;
            watch.Cast(q,p,hp);
            made++;
        }
        Debug.Log($"Film crowd {made}/{count}");
        return made;
    }
    float OpenCourse(Vector3 spot,out float free)
    {
        float best=0,course=0;
        for(int i=0;i<36;i++)
        {
            var way=Quaternion.Euler(0,i*10,0)*Vector3.forward;
            float f=25;
            foreach(float side in new[]{-1.4f,0,1.4f})
                if(Physics.SphereCast(spot+Vector3.up*.9f+Vector3.Cross(Vector3.up,way)*side,.3f,way,out var hit,25,1|1<<3,QueryTriggerInteraction.Ignore)) f=Mathf.Min(f,hit.distance);
            if(f>best){best=f;course=i*10;}
        }
        free=best;
        return course;
    }
    static NightWatch.Gear Gun(string key)=>Array.Find(NightWatch.Catalogue,g=>g.Key==key);
    void Show(bool hud)
    {
        filmHud=menuPreview=hud;
        if(!hud) overlay?.Begin(false);
        LateUpdate();
        if(!hud) overlay?.Begin(false);
        foreach(var part in avatar) part.enabled=false;
    }
    void Look(Vector3 from,Vector3 to,float fov=0,bool grass=true)
    {
        view.transform.position=from;
        view.transform.LookAt(to);
        if(fov>0) view.fieldOfView=fov;
        watchView.DrawVillageLook(Time.time,grass);
    }
    static Vector3 Mix(Vector3 a,Vector3 b,float t)=>Vector3.Lerp(a,b,t);
    static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));

    // ---- the village by day
    IEnumerator Scenic(string name,float seconds,Vector3 a,Vector3 b,Vector3 la,Vector3 lb,float fov,Action<float> extra=null)
    {
        Switch(Mode.Walk);
        Cursor.lockState=CursorLockMode.None;
        SetLight(false);
        OpenShot(name);
        int lead=40,n=(int)(seconds*FilmRate);
        for(int i=-lead;i<n;i++)
        {
            float t=Mathf.Clamp01(i/(float)n);
            Show(false);
            extra?.Invoke(i/(float)FilmRate);
            Look(Mix(a,b,t),Mix(la,lb,t),fov);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmMill()=>Scenic("mill",5,new(-29.2f,2.2f,-33.8f),new(-33.5f,4.2f,-36.5f),new(-41,8,-58),new(-42,9.5f,-58),50);
    IEnumerator FilmChurch()=>Scenic("church",4.5f,new(-9,1.5f,131.5f),new(-5,2.4f,133.5f),new(33,15.5f,147),new(34,18,147.5f),64);
    IEnumerator FilmWater()=>Scenic("water",4.5f,new(9.5f,1.5f,-106),new(14,2.3f,-110),new(35,3.2f,-131),new(35,3.4f,-131.5f),46);
    IEnumerator FilmDusk()=>Scenic("dusk",7,new(-.4f,2.7f,-22.3f),new(1.9f,2.1f,-21.8f),new(9,3.6f,-20.9f),new(9,3.1f,-20.4f),64,t=>{
        if(t<=0) return;
        if(!sunset) SetLight(true);
        ApplyLight(Mathf.SmoothStep(0,1,(t-.8f)/2.8f));
    });

    IEnumerator FilmHorde()
    {
        var mill=new Vector3(-42.35f,0,-58.1f);
        var fwd=Quaternion.Euler(0,-71,0)*Vector3.right;
        var at=NightWatch.MillPoint(0,.1f,-14);
        Survive(4,0,true,at,-71);
        for(int i=0;i<10;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        var way=mill-transform.position;
        float course=Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg;
        Crowd(22,8,19,course,52,9999,false);
        OpenShot("horde");
        int n=(int)(4.2f*FilmRate);
        for(int i=-20;i<n;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float t=Mathf.Clamp01(i/(float)n);
            var side=Quaternion.Euler(0,course,0)*Vector3.right;
            Look(transform.position+side*Mathf.Lerp(-.8f,.6f,t)+Vector3.up*Mathf.Lerp(.75f,1.0f,t),transform.position+way.normalized*9+Vector3.up*Mathf.Lerp(3.6f,2.6f,t),58,false);
            Roll(i>=0);
            yield return null;
        }
    }

    // ---- first person
    IEnumerator Fight(string name,float seconds,float lead,float idle,float reach,bool ads,Func<float,Vector3> walk=null,
        float cone=2.2f,float wait=0,float chest=0,Action<float> extra=null,float settle=.10f,float arc=75,float from=0,bool hud=true)
    {
        int n=(int)(seconds*FilmRate),l=(int)(lead*FilmRate);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(hud);Roll(false);yield return null;}
        extra?.Invoke(-99);
        for(int i=-l;i<n;i++)
        {
            float t=i/(float)FilmRate;
            if(i==0 || i==-l && l==0){OpenShot(name);}
            if(i<0) Quiet();
            extra?.Invoke(t);
            bool fire=Pilot(idle,reach,cone,wait,chest,settle,arc) && t>=from;
            Play(walk==null?Vector3.zero:walk(t),false,fire,fire && watch.Automatic,ads && t>=from-.3f);
            Show(hud);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmHouse()
    {
        Survive(3,1240,false,new(15.5f,.08f,-18.9f),-92);
        watch.Carry(Gun("spark"),false);
        return Fight("house",5,.4f,-92,16,false,t=>t<1.2f?Vector3.right*.5f:Vector3.zero,extra:t=>{
            if(t!=-99) return;
            foreach(var p in new[]{new Vector3(7.6f,.08f,-18.8f),new(6.2f,.08f,-18.4f),new(5.2f,.08f,-19.6f),new(4.2f,.08f,-18.2f),new(3.4f,.08f,-19.2f)}) watch.Cast(p,transform.position,350);
            Crowd(5,3.4f,8,-92,60,350);
        });
    }
    IEnumerator FilmKitchen()
    {
        Survive(8,3870,false,new(20.4f,.08f,-19.8f),70);
        watch.Carry(Gun("cinder"),false);
        return Fight("kitchen",5.5f,.2f,72,11,false,t=>new Vector3(-.5f,0,0),cone:4,wait:.62f,chest:.5f,extra:t=>{
            if(t!=-99) return;
            foreach(var p in new[]{new Vector3(29.4f,.08f,-18.6f),new(30.8f,.08f,-18.0f),new(31.9f,.08f,-19.2f),new(33.2f,.08f,-18.4f),new(34.4f,.08f,-19.4f),new(35.4f,.08f,-18.2f)}) watch.Cast(p,transform.position,120);
        });
    }
    IEnumerator FilmGarden()
    {
        Survive(14,11420,false,new(38.6f,.1f,-18.0f),-90);
        watch.Carry(Gun("eclipse"),false);
        return Fight("garden",7,.3f,-90,26,false,t=>new Vector3(.35f,0,Mathf.Sin(t*1.1f)*.35f),cone:3.2f,chest:.35f,settle:.085f,extra:t=>{
            if(t==-99){watch.FullAmmo();Crowd(24,8,17,-90,50,380,false);}
        });
    }
    IEnumerator FilmBox()
    {
        var box=NightWatch.Sites[(int)NightWatch.Site.GardenBox];
        Survive(9,7350,false,new(35.6f,.08f,-18.7f),0);
        watch.Carry(Gun("op12"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(true);Roll(false);yield return null;}
        OpenShot("box");
        bool taken=false;
        for(int i=-20;i<(int)(6.6f*FilmRate);i++)
        {
            float t=i/(float)FilmRate;
            if(i<0) Quiet();
            if(i==12){watch.Grant(-NightWatch.RollCost);watch.TestRoll(Gun("straal"));}
            if(!taken && t>5.4f)
            {
                var d=(box-transform.position-Vector3.up*1.52f).normalized;
                watch.RollLands();
                taken=watch.Use(NightWatch.Site.GardenBox,transform.position,d);
                Debug.Log("Film box taken="+taken+" "+watch.Current.Name);
            }
            yaw=Mathf.Sin(t*.7f)*1.4f;
            pitch=Mathf.Lerp(7,13,Ease(t/1.4f))-(taken?Ease((t-5.4f)/.6f)*7:0);
            Play(t<.9f && t>0?Vector3.forward*.4f:Vector3.zero,false,false,false,false);
            Show(true);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmRay()
    {
        Survive(18,15280,true,new(1.4f,.1f,-8.5f),5);
        watch.Carry(Gun("straal"),false);
        return Fight("ray",6,.2f,8,24,false,t=>new Vector3(0,0,-.5f),cone:4,wait:.36f,chest:1,settle:.12f,arc:40,extra:t=>{
            if(t==-99) Crowd(24,7,16,8,26,1500);
        });
    }
    IEnumerator FilmWiek()
    {
        var spot=Shuttle.Posts[1]+watchBusTurn();spot.y=.1f;
        Survive(22,21740,true,spot,0);
        float course=OpenCourse(spot,out float free);
        Debug.Log($"Film wiek course={course} free={free}");
        spot+=Quaternion.Euler(0,course,0)*Vector3.forward*3.2f;
        Stand(spot,course);
        watch.Carry(Gun("wiek"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(true);Roll(false);yield return null;}
        Crowd(12,5.5f,9,course,30,4000);
        int second=0;
        OpenShot("wiek");
        for(int i=-6;i<(int)(5.4f*FilmRate);i++)
        {
            float t=i/(float)FilmRate;
            if(i<0) Quiet();
            if(second==0 && t>1.7f){second=1;Crowd(12,8.5f,13,course,34,4000);}
            bool fire=i==(int)(.95f*FilmRate) || i==(int)(3.35f*FilmRate);
            var centre=Vector3.zero;int near=0;
            foreach(var w in watch.Enemies) if((w.position-transform.position).magnitude<12){centre+=w.position;near++;}
            float goal=course;
            if(near>0){var d=centre/near-transform.position;goal=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;}
            yaw=Mathf.SmoothDampAngle(yaw,goal,ref vyaw,.2f,300,TickTime);
            pitch=2+.6f*Mathf.Sin(t*2);
            Play(Vector3.zero,false,fire,false,false);
            Show(true);
            Roll(i>=0);
            yield return null;
        }
    }
    static Vector3 watchBusTurn()=>new Shuttle.Pose(41).Turn(new Vector3(.75f,0,-1.1f));

    // ---- the bus
    IEnumerator Ride(string name,bool inside,float fromZ,float seconds)
    {
        var stop=Shuttle.Posts[1]+watchBusTurn()+Vector3.up*.15f;
        Survive(11,6120,true,stop,-90);
        watch.Carry(Gun("vespers"),false);
        for(int i=0;i<8;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        var bus=watch.bus;
        bool called=watch.ActivateDefence(NightWatch.BusAction);
        Stand(bus.Now.World(new Vector3(0,Shuttle.Floor+.02f,inside?-.9f:0)),inside?-40:180);
        if(!inside) for(int k=0;k<2;k++) Mate(k,bus.Now.World(new Vector3(k==0?.4f:-.4f,Shuttle.Floor,k==0?1.0f:-1.1f)),180,3);
        Debug.Log($"Film bus called={called}");
        int shown=-1;float nextLeap=0;
        for(int i=0;i<60*40;i++)
        {
            float z=bus.Now.Z,t=i/(float)FilmRate;
            bool riding=bus.State==Shuttle.Stage.Riding;
            if(riding && t>nextLeap && z>-30 && z<fromZ+7)
            {
                nextLeap=t+(inside?.75f:.55f);
                float side=Random.value<.5f?-1:1;
                float ahead=inside?-5.5f:-7;
                var pose=new Shuttle.Pose(Mathf.Clamp(z+ahead,-46,38));
                var q=pose.World(new Vector3(side*1.8f,.08f,0));
                if(HousePaths.WalkerClear(q)) watch.Cast(q,bus.Now.Position,inside?260:9999);
            }
            bool fire=false;
            if(inside && riding) fire=Pilot(-60,7,4,0,.4f,.11f,120);
            Play(Vector3.zero,false,fire,fire && watch.Automatic,false);
            if(!inside)
            {
                watchView.HideHands();
                for(int k=0;k<mates.Count;k++)
                {
                    mates[k].position=bus.Shown.World(new Vector3(k==0?.35f:-.35f,Shuttle.Floor,k==0?1.0f:-1.1f));
                    MateFight(mates[k],k,.13f,9);
                }
            }
            if(shown<0 && riding && z<fromZ){OpenShot(name);shown=0;}
            if(shown<0) Quiet();
            Show(inside);
            if(!inside)
            {
                float u=shown<0?0:shown/(seconds*FilmRate);
                var from=bus.Shown.World(new Vector3(Mathf.Lerp(1.5f,.2f,u),Mathf.Lerp(1.1f,1.9f,u),-Mathf.Lerp(9.5f,6.2f,u)));
                Look(from,bus.Shown.World(new Vector3(0,1.35f,0)),56,false);
            }
            Roll(shown>=0);
            if(shown>=0 && ++shown>=seconds*FilmRate) break;
            yield return null;
        }
    }
    IEnumerator FilmBusOut()=>Ride("busout",false,19,5.5f);
    IEnumerator FilmBusIn()=>Ride("busin",true,24,5.5f);

    IEnumerator FilmPack()
    {
        var face=NightWatch.Sites[(int)NightWatch.Site.Pack];
        var spot=new Vector3(face.x+.12f,.1f,face.z+2.9f);
        Survive(12,8900,true,spot,180);
        watch.StagePower();
        watch.Carry(Gun("vespers"),false);
        for(int i=0;i<30;i++){Play(Vector3.zero,false,false,false,false);watchView.SettlePower();Show(true);Roll(false);yield return null;}
        OpenShot("pack");
        bool put=false,took=false;
        for(int i=0;i<(int)(8.6f*FilmRate);i++)
        {
            float t=i/(float)FilmRate;
            var d=face-transform.position;
            yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg+Mathf.Sin(t)*.7f;
            pitch=7-(took?Ease((t-6.3f)/.5f)*5:0);
            var aim=(face-transform.position-Vector3.up*watch.EyeHeight).normalized;
            if(t>1f && !put) put=watch.Use(NightWatch.Site.Pack,transform.position,aim);
            if(t>6f && !took) took=watch.Use(NightWatch.Site.Pack,transform.position,aim);
            d.y=0;
            Play(d.magnitude>1.75f?d.normalized:Vector3.zero,false,false,false,false);
            Show(true);
            Roll(true);
            yield return null;
        }
        Debug.Log($"Film pack put={put} took={took} {watch.Current.Name} {watch.Packed}");
    }
    IEnumerator FilmPacked()
    {
        Survive(19,18240,true,new(1.4f,.1f,-8.5f),5);
        watch.Carry(Gun("vespers"),true);
        return Fight("packed",5,.2f,8,24,false,t=>new Vector3(0,0,-.4f),cone:3.2f,chest:.4f,settle:.09f,arc:50,extra:t=>{
            if(t==-99) Crowd(24,7,16,8,28,420);
        });
    }

    // ---- new in 0.1.15
    IEnumerator Kermis(string name,float seconds,Vector3 stand,float heading,Vector3 a,Vector3 b,Vector3 la,Vector3 lb,float fov,int crowd)
    {
        Survive(5,0,true,stand,heading);
        watch.StagePower();
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);watchView.SettlePower();Show(false);Roll(false);yield return null;}
        if(crowd>0) Crowd(crowd,5,14,heading,60,9999,false);
        OpenShot(name);
        int n=(int)(seconds*FilmRate);
        for(int i=-10;i<n;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float t=Mathf.Clamp01(i/(float)n);
            Look(Mix(a,b,t),Mix(la,lb,t),fov);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmKermis()=>Kermis("kermis",5,new(-45.6f,.1f,-62),-102,new(-45.6f,1.3f,-62.8f),new(-46.9f,1.9f,-61.4f),new(-56,2.6f,-64.6f),new(-56,3.2f,-64),62,9);
    IEnumerator FilmCycloon()=>Kermis("cycloon",5,new(-37.6f,.1f,-54),61,new(-38.4f,1.3f,-53.2f),new(-36.9f,1.8f,-54.4f),new(-29,3.2f,-49.2f),new(-29,3.6f,-49.2f),64,8);
    IEnumerator FilmFair()=>Kermis("fair",5,new(-30,.1f,-66),0,new(-23,9,-88),new(-29,7.5f,-85),new(-36,4.5f,-58),new(-36,5,-58),52,14);

    IEnumerator FilmUpstairs()
    {
        Survive(10,6480,true,new(10.35f,Upstairs.Level+.02f,-25.2f),-100);
        watch.Carry(Gun("zwerm"),false);
        return Fight("upstairs",6,.4f,-104,26,false,null,cone:3,chest:.3f,settle:.10f,arc:80,extra:t=>{
            if(t!=-99) return;
            int made=0;
            for(int tries=0;tries<4000 && made<20;tries++)
            {
                var q=new Vector3(Random.Range(-9f,6.5f),.08f,Random.Range(-37f,-17f));
                if(!watch.OnPath(q) || Physics.Linecast(new Vector3(10,4.8f,-25.6f),q+Vector3.up*1.4f,1,QueryTriggerInteraction.Ignore)) continue;
                watch.Cast(q,transform.position,220);made++;
            }
            Debug.Log("Film upstairs crowd "+made);
        });
    }
    IEnumerator FilmMg()
    {
        Survive(24,23110,true,new(1.4f,.1f,-8.5f),185);
        watch.Carry(Gun("zaag"),false);
        return Fight("mg",5,.2f,185,26,false,t=>new Vector3(0,0,.4f),cone:4,chest:.4f,settle:.10f,arc:55,extra:t=>{
            if(t==-99) Crowd(24,8,18,185,35,520);
        });
    }
    IEnumerator FilmScope()
    {
        Survive(15,12300,false,new(39.4f,.1f,-18.6f),-90);
        watch.Carry(Gun("schar"),false);
        watch.SetFitting(NightWatch.Mod.Reflex);
        return Fight("scope",5,.2f,-90,26,true,null,cone:1.6f,wait:.13f,settle:.09f,from:.4f,extra:t=>{
            if(t==-99) Crowd(20,8,18,-90,40,380,false);
        });
    }
    IEnumerator FilmMussen()
    {
        Survive(18,16400,true,new(1.4f,.1f,-8.5f),5);
        watch.StageMussen(3);
        watch.Carry(Gun("donder"),false);
        sparrowBlend=1;ApplySparrowAtmosphere();
        float next=0;int sent=0;
        return Fight("mussen",9,2.6f,5,17,false,t=>new Vector3(Mathf.Sin(t*.9f)*.5f,0,.2f),cone:5,wait:.24f,settle:.13f,arc:130,from:.2f,extra:t=>{
            if(t==-99){for(int k=0;k<4;k++) watch.Launch(transform.position,170);return;}
            if(watch.Enemies.Count<5 && t>next && sent<14){next=t+.5f;sent++;watch.Launch(transform.position,170);}
        });
    }
    IEnumerator FilmFeed()
    {
        var at=new Vector3(33.4f,.08f,-18.4f);
        Survive(9,5210,false,new(37.4f,.1f,-18.4f),-90);
        watch.Carry(Gun("op12"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        watch.PreviewFeed(at,Vector3.right);
        OpenShot("feed");
        int n=5*FilmRate;
        for(int i=-6;i<n;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float u=Mathf.Clamp01(i/(float)n);
            Look(new Vector3(Mathf.Lerp(36.4f,35.7f,u),Mathf.Lerp(.75f,.95f,u),Mathf.Lerp(-19.3f,-18.3f,u)),at+Vector3.up*.55f,48,false);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmFarmer()
    {
        Survive(14,11900,true,new(2.6f,.1f,-13),180);
        watch.Carry(Gun("storm"),false);
        return Fight("farmer",9,.1f,180,14,false,t=>new Vector3(0,0,t<5?.35f:.9f),cone:5,wait:.34f,chest:.5f,settle:.12f,arc:70,from:1.2f,extra:t=>{
            if(t!=-99) return;
            float course=OpenCourse(transform.position,out float free);
            Debug.Log($"Film farmer course={course} free={free}");
            var spots=new List<Vector3>();
            var eye=transform.position;
            for(int tries=0;tries<4000 && spots.Count<4;tries++)
            {
                float a=(180+Random.Range(-16f,16f))*Mathf.Deg2Rad,r=spots.Count==0?Random.Range(9.5f,11f):Random.Range(7.5f,11f);
                var q=new Vector3(eye.x+Mathf.Sin(a)*r,.08f,eye.z+Mathf.Cos(a)*r);
                if(!watch.OnPath(q) || Physics.Linecast(eye+Vector3.up*1.5f,q+Vector3.up,1,QueryTriggerInteraction.Ignore) || spots.Exists(o=>(o-q).sqrMagnitude<2.2f)) continue;
                spots.Add(q);
            }
            Debug.Log("Film farmer spots "+spots.Count);
            if(spots.Count<4) return;
            watch.CastParty(spots[0],new[]{spots[1],spots[2],spots[3]},eye,2600,520);
        });
    }
    // The farmer and his pigs from the front, on the lawn behind the house.
    IEnumerator FilmFarmer2()
    {
        var at=new Vector3(41.6f,.1f,-18.4f);
        Survive(14,11900,false,at,-90);
        watch.Carry(Gun("op12"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        watch.CastParty(new(31.4f,.08f,-18.5f),new[]{new Vector3(32.6f,.08f,-17.3f),new(33.2f,.08f,-19.5f),new(33.9f,.08f,-18.3f)},at,9999,9999);
        var farmer=watch.Enemies[0];
        OpenShot("farmer2");
        for(int i=-6;i<4*FilmRate;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float u=Mathf.Clamp01(i/(4f*FilmRate));
            var p=farmer.position;
            Look(new Vector3(Mathf.Min(p.x+5.2f,41.2f),Mathf.Lerp(.55f,.9f,u),p.z-Mathf.Lerp(1.6f,.2f,u)),p+new Vector3(0,1.15f,0),50,false);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmWake()
    {
        Survive(15,14600,true,new(13,.15f,-128),130);
        watch.StageWeir();watch.StagePower();
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        watch.WakeNow(30000);
        OpenShot("wake");
        int n=(int)(6.8f*FilmRate);
        for(int i=0;i<n;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float u=i/(float)n,g=Giant.Growth(watch.giant.now);
            var at=watch.giant.now.position;
            Look(Mix(new(15.6f,.8f,-131.2f),new(13.4f,.9f,-128.6f),Ease(u*1.2f)),at+Vector3.up*Mathf.Lerp(.9f,3.3f,Mathf.InverseLerp(.3f,1,g)),56,false);
            Roll(true);
            yield return null;
        }
    }
    IEnumerator Boss(string name,float seconds,bool broken,string gun,float far)
    {
        Survive(26,34850,true,new(8.5f,.15f,-122),140);
        watch.StageWeir();watch.StagePower();
        watch.Carry(Gun(gun),broken);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(true);Roll(false);yield return null;}
        watch.WakeNow(30000);
        var giant=watch.giant;
        giant.BakeGround();
        if(broken) giant.hp=11800;else giant.hp=26500;
        giant.Pretend(Giant.Act.Hunt,1,Giant.Home,-40,broken);
        for(int i=0;i<30;i++){Play(Vector3.zero,false,false,false,false);yield return null;}
        OpenShot(name);
        float kick=0;
        for(int i=0;i<seconds*FilmRate;i++)
        {
            float t=i/(float)FilmRate;
            Quiet();
            var d=transform.position-giant.now.position;d.y=0;
            var side=Vector3.Cross(Vector3.up,d.normalized)*(Mathf.Sin(t*.55f)>0?1:-1);
            var way=side*.5f+d.normalized*Mathf.Clamp((far-d.magnitude)*.5f,-1,1);
            var look=giant.now.position+Vector3.up*3.3f-transform.position-Vector3.up*watch.EyeHeight;
            yaw=Mathf.SmoothDampAngle(yaw,Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg-.6f*watch.Kick.x,ref vyaw,.16f,300,TickTime);
            pitch=Mathf.SmoothDampAngle(pitch,-Mathf.Atan2(look.y,new Vector2(look.x,look.z).magnitude)*Mathf.Rad2Deg*.92f+.6f*watch.Kick.y,ref vpitch,.16f,200,TickTime);
            bool fire=t>.4f && t%1.5f<1.15f && watch.Reload<=0;
            Play(way.magnitude>.25f?way.normalized:Vector3.zero,way.magnitude>.95f && !fire,fire,fire && watch.Automatic,false,watch.Ammo==0);
            Show(true);
            Roll(true);
            if(giant.now.age<.02f) Debug.Log($"Film {name} {t:F2} {giant.now.act}");
            kick=Mathf.Max(kick,watch.Kick.y);
            yield return null;
        }
    }
    IEnumerator FilmBoss()=>Boss("boss",13,false,"zaag",9);
    IEnumerator FilmBoss2()=>Boss("boss2",9,true,"hamer",8);

    // ---- player against player, with bots in the other seats. No network is used.
    IEnumerator Match(string name,NightWatch.Contest contest,NightWatch.Battleground ground,int size,float seconds,int classIndex,int seed)
    {
        Random.InitState(seed);
        party.FilmRoom();
        party.mode=contest;party.area=ground;
        for(int i=1;i<size;i++) party.AddBot();
        party.Local.team=0;
        // The others are easy bots, so that the player lives long enough to show something.
        foreach(var p in party.people) if(p.Bot) p.bot=1;
        kit=classIndex;
        party.Launch();
        if(!party.playing){Debug.LogError("Film match did not start");yield break;}
        var me=party.Local;
        float ready=0;int seen=0;
        for(int i=0;i<60*15 && watch.Waiting;i++){SquadFrame(false,false,false,0);yield return null;}
        SetLight(false);
        int left=(int)(seconds*FilmRate),lead=(int)(2.5f*FilmRate);
        float sy=yaw,sp=0;
        me.position=transform.position;me.yaw=yaw;me.pitch=0;
        OpenShot(name);
        FilmSound.Log?.Flush();
        for(int i=-lead;i<left && party.playing && !watch.Finished;i++)
        {
            var before=transform.position;
            me.position=before;
            if(!watch.Out) watch.Drive(me,TickTime);
            var to=me.position;
            var step=to-before;step.y=0;
            if(watch.Out){sy=yaw;sp=0;}
            else
            {
                sy=Mathf.SmoothDampAngle(sy,me.yaw,ref vyaw,.06f,900,TickTime);
                sp=Mathf.SmoothDampAngle(sp,me.pitch,ref vpitch,.06f,900,TickTime);
                yaw=sy;pitch=sp;
                transform.rotation=Quaternion.Euler(0,yaw,0);
                float speed=step.magnitude/TickTime;
                Walk(speed>.4f?transform.InverseTransformDirection(step.normalized):Vector3.zero,speed>5,TickTime);
                var off=to-transform.position;off.y=0;
                if(off.sqrMagnitude<9){body.enabled=false;transform.position+=off;body.enabled=true;}
                me.position=transform.position;
            }
            int keys=me.buttons;
            bool aim=(keys&32)!=0;
            SquadFrame(false,false,aim,keys);
            if(watch.Out) ready+=TickTime;
            if(watch.Cleared!=seen){Debug.Log($"Film {name} kill at {i/(float)FilmRate:F2}");seen=watch.Cleared;}
            Physics.SyncTransforms();
            Show(true);
            FilmSound.Frame=filmIndex;
            Roll(i>=0);
            yield return null;
        }
        Debug.Log($"Film {name} kills={watch.Cleared} dead={ready:F1}s field={watch.Field}");
        party.FilmClose();
        watch=null;
        Switch(Mode.Menu);
        page=Page.Home;
    }
    IEnumerator FilmMatch(string name)=>name switch
    {
        "teams"=>Match(name,NightWatch.Contest.Teams,NightWatch.Battleground.Church,8,24,0,11),
        "teams2"=>Match(name,NightWatch.Contest.Teams,NightWatch.Battleground.House,8,24,0,12),
        "teams3"=>Match(name,NightWatch.Contest.Teams,NightWatch.Battleground.Mill,8,24,1,13),
        "teams4"=>Match(name,NightWatch.Contest.Teams,NightWatch.Battleground.Graves,8,24,2,14),
        "everyone"=>Match(name,NightWatch.Contest.Everyone,NightWatch.Battleground.House,6,24,1,21),
        "everyone2"=>Match(name,NightWatch.Contest.Everyone,NightWatch.Battleground.Church,8,24,0,22),
        "everyone3"=>Match(name,NightWatch.Contest.Everyone,NightWatch.Battleground.Mill,8,24,2,23),
        "gungame"=>Match(name,NightWatch.Contest.GunGame,NightWatch.Battleground.Mill,7,24,0,31),
        "gungame2"=>Match(name,NightWatch.Contest.GunGame,NightWatch.Battleground.House,7,24,0,32),
        "gungame3"=>Match(name,NightWatch.Contest.GunGame,NightWatch.Battleground.Church,8,24,0,33),
        _=>null
    };

    // ---- a squad
    readonly List<OplooParty.Member> mates=new();
    readonly Dictionary<OplooParty.Member,(NightWatch.Walker prey,float next,float vy)> hunts=new();
    void Mate(int k,Vector3 at,float heading,int gun)
    {
        var m=new OplooParty.Member{slot=k+1,name="",position=at,yaw=heading,gun=gun,health=100};
        MakePartner(m);
        mates.Add(m);
        hunts[m]=(null,Time.time+.2f*k,0);
    }
    void MateFight(OplooParty.Member m,int k,float beat,float reach)
    {
        var h=hunts[m];
        var eye=m.position+Vector3.up*1.52f;
        if(h.prey!=null && (h.prey.hp<=0 || (h.prey.position-m.position).magnitude>reach)) h.prey=null;
        if(h.prey==null)
        {
            float best=1e9f;
            foreach(var w in watch.Enemies)
            {
                float d=(w.position-m.position).magnitude+Mathf.Abs(Mathf.DeltaAngle(m.yaw,Mathf.Atan2(w.position.x-m.position.x,w.position.z-m.position.z)*Mathf.Rad2Deg))*.05f;
                if(d>reach || d>best) continue;
                bool other=false;
                foreach(var o in mates) if(o!=m && hunts[o].prey==w) other=true;
                if(other || Physics.Linecast(eye,w.Skull,1,QueryTriggerInteraction.Ignore)) continue;
                best=d;h.prey=w;
            }
        }
        if(h.prey!=null)
        {
            var d=h.prey.PoseOrigin+Vector3.up*1.2f-eye;
            float goal=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            m.yaw=Mathf.SmoothDampAngle(m.yaw,goal,ref h.vy,.12f,500,TickTime);
            m.pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
            if(Time.time>h.next && Mathf.Abs(Mathf.DeltaAngle(m.yaw,goal))<5)
            {
                m.shots++;
                h.next=Time.time+beat*(m.shots%6==0?3.5f:1);
                var end=h.prey.PoseOrigin+Vector3.up*1.25f;
                watchView.DrawTrace(m.rig.Muzzle,end,Vector3.up,m.gun,false,-1,false);
                watch.MateHit(h.prey,300,m.shots%3==0);
            }
        }
        m.pose=0;
        hunts[m]=h;
        m.model.position=m.position;
        m.model.rotation=Quaternion.Euler(0,m.yaw,0);
        m.rig.Draw(m,0);
    }
    IEnumerator FilmCoop()
    {
        var at=new Vector3(39.3f,.1f,-18.9f);
        Survive(16,9480,false,at,-90);
        watch.Carry(Gun("brak"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        Debug.Log("Film coop room "+Physics.CheckSphere(new Vector3(42.2f,1.45f,-18.6f),.2f)+" "+Physics.CheckSphere(new Vector3(41.6f,1.7f,-17.4f),.2f));
        var spots=new[]{new Vector3(38.9f,.1f,-16.6f),new Vector3(38.1f,.1f,-18.4f),new Vector3(38.8f,.1f,-20.1f)};
        int[] guns={3,4,7};
        for(int k=0;k<3;k++) Mate(k,spots[k],-90,guns[k]);
        Crowd(24,11,18,-90,45,900,false);
        OpenShot("coop");
        for(int i=-15;i<6*FilmRate;i++)
        {
            float t=i/(float)FilmRate;
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            for(int k=0;k<3;k++)
            {
                if(t<3.6f) mates[k].position+=new Vector3(.25f*TickTime,0,0);
                MateFight(mates[k],k,k==1?.09f:.12f,20);
            }
            Show(false);
            float u=Mathf.Clamp01(t/6);
            Look(new Vector3(Mathf.Lerp(42.2f,41.6f,u),Mathf.Lerp(1.45f,1.75f,u),Mathf.Lerp(-18.1f,-17.0f,u)),new Vector3(33,1.3f,-18.5f),60,false);
            Roll(i>=0);
            yield return null;
        }
    }
    IEnumerator FilmThai()
    {
        Survive(9,4600,true,new(-.2f,.08f,-52.6f),180);
        watch.Carry(Gun("duin"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        OpenShot("thai");
        int n=4*FilmRate;
        for(int i=0;i<n;i++)
        {
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float u=i/(float)n;
            Look(new Vector3(Mathf.Lerp(1.6f,-.2f,u),1.5f,Mathf.Lerp(-52.4f,-54.6f,u)),new Vector3(-.75f,1.75f,-61),50,false);
            Roll(true);
            yield return null;
        }
    }
    IEnumerator FilmEnd()
    {
        Switch(Mode.Menu);
        SetLight(true);
        OpenShot("end");
        int n=8*FilmRate;
        for(int i=-60;i<n;i++)
        {
            Show(false);
            float u=Mathf.Clamp01(i/(float)n);
            if(overlay==null) WatchHud();
            Look(new Vector3(-1+1.6f*u,1.44f,138+.5f*u),new Vector3(30,13,150),view.fieldOfView,false);
            overlay.Begin(true);
            float scale=filmTarget.height/800f;
            overlay.Scale(scale);
            float w=filmTarget.width/scale,h=filmTarget.height/scale;
            overlay.Wash(0,0,w*.72f,h,Theme.Fade(Theme.Night,.98f),w*.28f,w*.44f);
            overlay.GameName(.074f*w,h*.5f-250);
            overlay.End();
            Roll(i>=0);
            yield return null;
        }
    }
}
