using System;
using System.IO;
using System.Collections;
using UnityEngine;
using Random=UnityEngine.Random;

public sealed partial class NightWatch
{
    // Comes up out of the ground the way the game lets them, after a wait.
    internal Walker CastRising(Vector3 at,Vector3 to,int hp,float wait)
    {
        var w=Cast(at,to,hp);
        w.age=0;w.rise=RiseTime+wait;w.gateLift=-1.65f;
        return w;
    }
    // Over the garden fence and through the broken kitchen wall.
    internal Walker CastBreach(float x,int hp)
    {
        var w=Cast(new Vector3(x,.08f,-21),new Vector3(20,.08f,-21),hp);
        w.breaching=true;
        return w;
    }
    internal Walker CastWindow(int i,int hp)
    {
        var w=Cast(EntryAt(i),EntryAt(i)+Windows[i].normal,hp);
        w.entry=i;fitted[i]=0;w.gateLift=-1.24f;w.age=0;
        return w;
    }
    internal Vector3 FilmWindow(int i,out Vector3 normal){normal=Windows[i].normal;return Windows[i].point;}
    internal void FilmWound(int health,float hurt){Health=health;if(hurt>0) Hurt=hurt;}
    internal static System.Collections.Generic.IEnumerable<Vector3> FilmGraves=>GraveEntries;
}

public partial class VillageWalk
{
    static Vector3 On(float along,float side,float y=.08f)=>WatchView.SchoolRoute.Along(along,side)+Vector3.up*y;
    static float Course(Vector3 from,Vector3 to)=>Mathf.Atan2(to.x-from.x,to.z-from.z)*Mathf.Rad2Deg;

    // The fallen village in a match, without anybody in the picture unless `cast` puts them there.
    // `round` is where the shot begins; `later` is the round that starts after a second, with all that brings.
    IEnumerator Village(string name,float seconds,int round,int later,bool night,Vector3 stand,Vector3 a,Vector3 b,Vector3 la,Vector3 lb,float fov,
        Action<float> extra=null,float lead=.7f,bool power=false)
    {
        Survive(round,0,true,stand,0);
        if(power) watch.StagePower();
        SetLight(night);
        for(int i=0;i<14;i++){Play(Vector3.zero,false,false,false,false);if(power) watchView.SettlePower();Show(false);Roll(false);yield return null;}
        extra?.Invoke(-99);
        int n=(int)(seconds*FilmRate),l=(int)(lead*FilmRate);
        for(int i=-l;i<n;i++)
        {
            if(i==0) OpenShot(name);
            if(i==FilmRate/2 && later>round){matchTime=10;watch.Stage(later,0);}
            extra?.Invoke(i/(float)FilmRate);
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            Show(false);
            float u=Mathf.Clamp01(i/(float)n);
            Look(Mix(a,b,u),Mix(la,lb,u),fov);
            Roll(i>=0);
            yield return null;
        }
    }

    // ---- daylight, or what is left of it
    IEnumerator NewStreet()=>Village("street",5,1,1,false,On(20,0),On(40,-1.2f,1.5f),On(46,-.6f,2.1f),On(74,1,3.6f),On(78,1,3.6f),58);
    IEnumerator NewJunction()=>Village("junction",5,1,1,false,On(20,0),new(5,1.5f,-34.5f),new(3.6f,2.6f,-36),new(-3,5.4f,-46),new(-4,5.8f,-47),60);
    IEnumerator NewShops()=>Village("shops",4,1,1,false,On(20,0),On(60,-2.6f,1.5f),On(63.5f,-2.8f,1.7f),On(70,-8.2f,.9f),On(72,-8.2f,1.1f),56);
    IEnumerator NewTroon()=>Village("troon",4,1,1,false,On(60,0),On(38.5f,-.6f,1.2f),On(35.5f,-1.4f,1.7f),On(31,-7.8f,3),On(31,-7.8f,3.4f),54);
    IEnumerator NewDusk()=>Village("dusk2",6,1,1,false,On(20,0),On(38,-1.2f,2.2f),On(41,-.8f,1.9f),On(72,1,4.6f),On(72,1,3.9f),60,t=>{
        if(t<=0) return;
        if(!sunset) SetLight(true);
        ApplyLight(Mathf.SmoothStep(0,1,(t-.5f)/2.8f));
    });

    // ---- the shops and landmarks, for the video of the whole game
    IEnumerator NewBike()=>Village("bike",4,1,1,false,On(20,0),On(41.5f,1.6f,1.5f),On(43.5f,1,1.8f),On(48,-7.3f,2.5f),On(48.5f,-7.3f,2.7f),58);
    IEnumerator NewSuper()=>Village("super",4,1,1,false,On(20,0),On(57.5f,.6f,1.6f),On(60,.2f,2),On(65.5f,-9,2.6f),On(66.5f,-9,2.8f),58);
    IEnumerator NewWaard()=>Village("waard",4,1,1,false,On(20,0),On(67,-.5f,1.5f),On(68.6f,.2f,1.9f),On(70,11,4.4f),On(70,11,4.7f),66);
    IEnumerator NewWaard2()=>Village("waard2",4,1,1,false,On(20,0),On(74.5f,-.5f,1.6f),On(73,.2f,2),On(68.5f,11,4.2f),On(68.5f,11,4.5f),62);
    IEnumerator NewSnack()=>Village("snack",4,1,1,false,On(20,0),On(81.5f,.6f,1.5f),On(80.3f,1.4f,1.8f),On(77.5f,11,2.7f),On(77.5f,11,2.9f),62);
    IEnumerator NewSnack2()=>Village("snack2",4,1,1,false,On(20,0),On(76,.2f,1.5f),On(76.8f,1,1.8f),On(79.5f,11,2.7f),On(79.5f,11,2.9f),62);
    // Kom Thai, the food truck by the mill, with the hatch open.
    static Vector3 Truck(float x,float y,float z)=>WatchView.TruckFoot+WatchView.TruckTurn*new Vector3(x,y,z);
    IEnumerator NewTruck()=>Village("truck",4,1,1,false,On(20,0),Truck(-4.2f,1.5f,7.4f),Truck(-2.8f,1.7f,6),Truck(0,2.1f,0),Truck(0,2.2f,0),56);
    IEnumerator NewAvia()=>Village("avia",4,1,1,false,On(20,0),On(94,-2,1.5f),On(96.5f,-1.6f,1.9f),On(105,7,3),On(105,7,3.3f),60);
    IEnumerator NewHall()
    {
        Vector3 hall=NightWatch.SurveyHall,front=NightWatch.HallFront.normalized,side=Vector3.Cross(Vector3.up,front),up=Vector3.up;
        return Scenic("hall",4,hall+front*11.5f-side*4.5f+up*1.5f,hall+front*9.5f-side*3.2f+up*1.9f,hall+up*3.2f,hall+up*3.4f,66);
    }
    IEnumerator NewHall2()
    {
        Vector3 hall=NightWatch.SurveyHall,front=NightWatch.HallFront.normalized,side=Vector3.Cross(Vector3.up,front),up=Vector3.up;
        return Scenic("hall2",4,hall+front*9.5f+side*7+up*1.5f,hall+front*8.5f+side*5.4f+up*1.9f,hall+up*3.2f,hall+up*3.4f,66);
    }

    // ---- it gets worse
    IEnumerator NewFall5()=>Village("fall5",8,4,5,true,On(20,0),On(20,34,40),On(27,27,31),On(74,0,2),On(76,0,4),54);
    IEnumerator NewFall10()=>Village("fall10",8,9,10,true,new(1.4f,.1f,20),new(-1.5f,1.7f,-41),new(-.9f,2.3f,-37.5f),new(1,4.6f,-8),new(1,5.2f,-8),62);
    IEnumerator NewFall10B()=>Village("fall10b",8,9,10,true,On(40,0),On(72,-1,1.7f),On(75,-.6f,2.3f),On(100,2,5),On(100,2,6),62);
    IEnumerator NewFall15()=>Village("fall15",8,14,15,true,new(1.4f,.1f,-8),new(3,1.8f,22),new(4.4f,2.3f,23),new(19,15,33),new(19,17,33),62);

    // ---- out of the ground and over the fence
    IEnumerator NewRise()
    {
        // The hole that the game draws in the middle of the Vloetweg.
        Vector3 hole=On(42,0),eye=On(54,0);
        return Village("rise",7,6,6,true,eye,On(45.2f,-1.1f,.45f),On(45.9f,-.3f,.85f),hole+Vector3.up*.35f,hole+Vector3.up*1.15f,50,t=>{
            if(t!=-99) return;
            // Two after each other out of the hole, two beside it. The rest come from far behind them.
            watch.CastRising(hole,eye,9999,.35f);
            watch.CastRising(hole+(On(40,0)-On(42,0))*.55f,eye,9999,1.5f);
            watch.CastRising(On(39.6f,1.7f),eye,9999,.8f);
            watch.CastRising(On(38.4f,-1.8f),eye,9999,1.2f);
            for(int i=0;i<6;i++) watch.Cast(On(23-i*2.1f,(i%3-1)*1.6f),eye,9999);
        });
    }
    IEnumerator NewGraves()
    {
        var eye=new Vector3(66,.1f,44);
        return Village("graves",7,7,7,true,new(50,.1f,40),new(66.5f,1.0f,46.5f),new(65,1.5f,45),new(60,.6f,35),new(60,1.1f,35),60,t=>{
            if(t!=-99) return;
            int k=0;
            foreach(var p in NightWatch.FilmGraves) watch.CastRising(p,new Vector3(50,.1f,40),9999,.35f*k++%1.9f);
            for(int tries=0,made=0;tries<900 && made<6;tries++)
            {
                var q=new Vector3(Random.Range(55f,68f),.08f,Random.Range(33f,43f));
                if(!watch.OnPath(q)) continue;
                made++;watch.CastRising(q,new Vector3(50,.1f,40),9999,Random.Range(0,1.6f));
            }
        });
    }
    IEnumerator NewFence()
    {
        return Village("fence",7,8,8,true,new(21,.1f,-20),new(28.9f,.75f,-19.4f),new(29.2f,1.05f,-19.1f),new(31.6f,1.05f,-21),new(31.2f,1.15f,-21),58,t=>{
            if(t!=-99) return;
            for(int i=0;i<5;i++) watch.CastBreach(33.6f+2.9f*i,9999);
        });
    }
    IEnumerator NewSill()
    {
        // Two kitchen windows, seen from inside.
        return Village("sill",6,8,8,true,new(23.2f,.1f,-15.4f),new(23.2f,1.35f,-17.4f),new(23.2f,1.5f,-17.9f),new(23.1f,1.0f,-22.05f),new(23.1f,1.15f,-22.05f),62,t=>{
            if(t==-99){watch.CastWindow(2,9999);return;}
            if(Mathf.Abs(t-.5f)<.5f/FilmRate) watch.CastWindow(3,9999);
            if(Mathf.Abs(t-2f)<.5f/FilmRate) watch.CastWindow(2,9999);
        });
    }

    // ---- first person
    IEnumerator NewVloet()
    {
        var at=On(50,0,.1f);float course=Course(at,On(20,0));
        Survive(13,10450,true,at,course);
        watch.Carry(Gun("galm"),false);
        return Fight("vloet",7,.3f,course,26,false,t=>(On(51,0)-On(50,0))*.3f,cone:3.2f,chest:.35f,settle:.085f,arc:55,extra:t=>{
            if(t==-99){watch.FullAmmo();Crowd(24,7,19,course,24,380);}
        });
    }
    IEnumerator NewFinale()
    {
        var at=On(56,0,.1f);float course=Course(at,On(20,0));
        Survive(25,31460,true,at,course);
        watch.Carry(Gun("straal"),false);
        return Fight("finale",7,.2f,course,24,false,t=>(On(51,0)-On(50,0))*.45f,cone:4,wait:.34f,chest:1,settle:.12f,arc:45,extra:t=>{
            if(t==-99) Crowd(24,7,18,course,24,1500);
            if(t>2.2f && watch.Enemies.Count<12) Crowd(8,12,20,course,24,1500);
        });
    }
    // A burst along the big front windows of the supermarket, while there is still some daylight.
    IEnumerator NewGlass()
    {
        var at=On(67.1f,-5.5f,.1f);
        Survive(1,620,true,at,Course(at,On(66.9f,-9)));
        SetLight(false);
        watch.Carry(Gun("kort"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(true);Roll(false);yield return null;}
        Debug.Log("Film glass before "+Glazing.Broken);
        OpenShot("glass");
        for(int i=-20;i<(int)(5*FilmRate);i++)
        {
            float t=i/(float)FilmRate,u=Ease((t-.5f)/2.6f);
            if(i<0) Quiet();
            var goal=On(Mathf.Lerp(66.9f,61.6f,u),-9,2.3f+.25f*Mathf.Sin(t*9));
            var d=goal-transform.position-Vector3.up*watch.EyeHeight;
            yaw=Mathf.SmoothDampAngle(yaw,Course(Vector3.zero,d)-.6f*watch.Kick.x,ref vyaw,.07f,600,TickTime);
            pitch=Mathf.SmoothDampAngle(pitch,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg+.6f*watch.Kick.y,ref vpitch,.07f,400,TickTime);
            bool fire=t>.5f && t<3.3f;
            Play(t<3.3f && t>0?(On(51,0)-On(50,0))*-.3f:Vector3.zero,false,fire,fire,false);
            Show(true);
            Roll(i>=0);
            yield return null;
        }
        Debug.Log("Film glass after "+Glazing.Broken);
    }
    // One gun in one finish after another.
    IEnumerator NewCamo()
    {
        var at=new Vector3(38.6f,.1f,-18);
        Survive(9,8800,false,at,-90);
        int[] shown={4+3,4+10,4+6,4+15,4+17,4+24,4+28,4+11};
        int gun=Array.FindIndex(NightWatch.Catalogue,g=>g.Key=="vespers");
        int before=OplooSave.Current.progress[gun].paint;
        watch.Carry(Gun("vespers"),false);
        for(int i=0;i<50;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        OpenShot("camo");
        for(int i=0;i<(int)(5*FilmRate);i++)
        {
            float t=i/(float)FilmRate;
            OplooSave.Current.progress[gun].paint=shown[i/18%shown.Length];
            yaw=-90+Mathf.Sin(t*.8f)*5;pitch=3+Mathf.Sin(t*1.1f);
            Play(Vector3.left*.5f,false,false,false,false);
            Show(false);
            Roll(true);
            yield return null;
        }
        OplooSave.Current.progress[gun].paint=before;
    }
    // Studio pictures of camos for the GitHub page, large, one png for each gun and finish.
    IEnumerator CamoStills()
    {
        string dir=Path.Combine(filmOut,"camos");
        Directory.CreateDirectory(dir);
        var studio=new GunStage(sun){Hurry=true};
        GunStage.Film=1080;
        foreach(string item in "vespers:40,brak:40,galm:39,storm:39,schar:38,zaag:38,peel:36,haan:37,spark:35,zwerm:32,msmc:33,valk:15,eclipse:21,hamer:3,reiger:3,sperwer:2,donder:14,op12:34".Split(','))
        {
            var q=item.Split(':');int finish=int.Parse(q[1]);
            int gun=Array.FindIndex(NightWatch.Catalogue,g=>g.Key==q[0]);
            yield return null;
            var picture=(RenderTexture)studio.Gun(gun,NightWatch.Mod.None,16/9f,finish);
            var old=RenderTexture.active;
            RenderTexture.active=picture;
            var still=new Texture2D(picture.width,picture.height,TextureFormat.RGB24,false);
            still.ReadPixels(new Rect(0,0,picture.width,picture.height),0,0,false);
            RenderTexture.active=old;
            string file=NightWatch.Catalogue[gun].Key+"-"+SaveData.FinishLabel(finish).Replace(" ","")+".png";
            File.WriteAllBytes(Path.Combine(dir,file),still.EncodeToPNG());
            Destroy(still);
            Debug.Log("Film camo "+file+" "+picture.width+"x"+picture.height);
        }
        GunStage.Film=0;
        studio.Clear();
    }
    // Hit, hit again, almost gone, and then the gun talks back.
    IEnumerator NewWounded()
    {
        var at=On(50,0,.1f);float course=Course(at,On(20,0));
        Survive(19,17240,true,at,course);
        watch.Carry(Gun("donder"),false);
        for(int i=0;i<12;i++){Play(Vector3.zero,false,false,false,false);Show(true);Roll(false);yield return null;}
        Crowd(7,2.2f,4.2f,course,40,900);Crowd(12,6,15,course,24,900);
        int hp=100;
        OpenShot("wounded");
        for(int i=-20;i<7*FilmRate;i++)
        {
            float t=i/(float)FilmRate;
            if(i<0) Quiet();
            bool first=i==(int)(.5f*FilmRate),second=i==(int)(1.35f*FilmRate);
            if(first) hp=50;
            if(second) hp=12;
            bool fire=Pilot(course,18,5,.2f,.6f,.12f,70) && t>2.9f;
            Play((On(51,0)-On(50,0))*(t>1.2f?.8f:.2f),false,fire,fire && watch.Automatic,false);
            // Play heals. The wound is put back before the picture is drawn.
            watch.FilmWound(hp,first || second?1:0);
            Show(true);
            Roll(i>=0);
            yield return null;
        }
    }

    // ---- the bus ploughs along the Vloetweg, towards the camera
    IEnumerator NewBus()
    {
        Survive(12,6120,true,On(118,0),0);
        watch.Carry(Gun("vespers"),false);
        for(int i=0;i<8;i++){Play(Vector3.zero,false,false,false,false);Show(false);Roll(false);yield return null;}
        var bus=watch.bus;
        bus.Receive(0,Shuttle.Stage.Riding,1,0,7,-142);
        Stand(bus.Now.World(new Vector3(0,Shuttle.Floor+.02f,-.4f)),0);
        for(int k=0;k<2;k++) Mate(k,bus.Now.World(new Vector3(k==0?.4f:-.4f,Shuttle.Floor,k==0?1:-1.1f)),0,3);
        int n=(int)(5.5f*FilmRate);float next=0;
        for(int i=-50;i<n;i++)
        {
            float t=i/(float)FilmRate,z=bus.Now.Route;
            if(z> -60) break;
            if(t>next)
            {
                next=t+.33f;
                var q=new Shuttle.Pose(Mathf.Min(-60,z+Random.Range(13f,19f))).World(new Vector3(Random.Range(-1.5f,1.5f),.08f,0));
                if(HousePaths.WalkerClear(q)) watch.Cast(q,bus.Now.Position,9999);
            }
            if(i==0) OpenShot("busv");
            Play(Vector3.zero,false,false,false,false);
            watchView.HideHands();
            for(int k=0;k<mates.Count;k++)
            {
                mates[k].position=bus.Shown.World(new Vector3(k==0?.35f:-.35f,Shuttle.Floor,k==0?1:-1.1f));
                MateFight(mates[k],k,.13f,9);
            }
            Show(false);
            float u=Mathf.Clamp01(i/(float)n);
            Look(bus.Shown.World(new Vector3(Mathf.Lerp(1.9f,-.4f,u),Mathf.Lerp(.9f,1.7f,u),Mathf.Lerp(9.5f,6.4f,u))),bus.Shown.World(new Vector3(0,1.3f,0)),56,false);
            Roll(i>=0);
            yield return null;
        }
        Debug.Log($"Film busv ended at {bus.Now.Route:F0} {bus.State}");
    }

    // ---- the dark fair
    IEnumerator NewFair()=>Village("darkfair",5,11,11,true,new(-37.6f,.1f,-54),new(-45.6f,1.3f,-62.8f),new(-46.9f,1.9f,-61.4f),new(-56,2.6f,-64.6f),new(-56,3.2f,-64),62,t=>{
        if(t!=-99) return;
        for(int tries=0,made=0;tries<2000 && made<9;tries++)
        {
            var q=new Vector3(Random.Range(-57f,-49f),.08f,Random.Range(-69f,-58f));
            if(watch.OnPath(q)){watch.Cast(q,new Vector3(-45.6f,.1f,-62),9999);made++;}
        }
    });
}
