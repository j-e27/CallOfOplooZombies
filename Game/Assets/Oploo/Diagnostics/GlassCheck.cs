using System.Collections;
using UnityEngine;

// Breaks every window once, checks that guests get the same holes, and takes pictures before and
// after. Start with -oplooGlass.
public partial class VillageWalk
{
    IEnumerator GlassViews()
    {
        yield return null;
        bool ok=true;
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        void Look(string file,Vector3 from,Vector3 to)
        {
            view.transform.position=from;
            view.transform.LookAt(to);
            watchView.DrawVillageLook(Time.time,true);
            if(graphics) ok &= Capture("Glass"+file+".png",1600,900);
        }
        void Fire(Vector3 from,Vector3 to)
        {
            var way=(to-from).normalized;
            bool wall=NightWatch.ShotCast(from,way,out var hit,60);
            Glazing.Shot(from,way,wall?hit.distance:60,wall,out _);
        }
        Vector3 On(float along,float side,float y)=>WatchView.SchoolRoute.Along(along,side)+Vector3.up*y;
        Switch(Mode.Survive);
        for(int i=0;i<20;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        hidePlayer=true;
        Physics.SyncTransforms();
        ok &= Glazing.Verify();

        // The same with a real gun: the wall behind the window gets no bullet mark, and a new match repairs the glass.
        int before=Glazing.Broken;
        watch.Tick(.2f,new(4.5f,.08f,-16.53f),Vector3.right,false);
        for(int i=0;i<4;i++) watch.Tick(.2f,new(4.5f,.08f,-16.53f),(new Vector3(8.95f,1.8f,-16.53f)-new Vector3(4.5f,1.6f,-16.53f)).normalized,true);
        bool gun=Glazing.Broken>before && watch.Traces.Count>0 && watch.Traces[0].wall==null;
        watchView.StartDistrict(true);
        gun &= Glazing.Broken==before;
        Glazing.Blast(new(6.4f,1,-20),4.8f);
        bool blast=Glazing.Broken>before+1;
        Glazing.Reset();
        Debug.Log($"Glass gun={gun} blast={blast}");
        ok &= gun && blast;

        var nave=NightWatch.ChurchOrigin;
        var spots=new (string name,Vector3 from,Vector3 to)[]{
            ("House",new(3.6f,1.8f,-19),new(9,2.6f,-19)),
            ("Street",new(-1.5f,1.8f,-10),new(2,2.4f,-60)),
            ("StreetNear",new(1,1.8f,-44),new(12,2.6f,-46)),
            ("Vloetweg",On(38,1.5f,1.9f),On(30,11,2.6f)),
            ("Cafe",On(61,2.5f,1.8f),On(66,11,1.7f)),
            ("Super",On(64,-1.5f,1.8f),On(68,-9,1.8f)),
            ("Practice",On(116,-2,2),On(134,8,3)),
            ("Nave",nave+NightWatch.Nave*13+Vector3.up*1.9f-NightWatch.Aisle*2.6f,nave+NightWatch.Nave*15.4f+Vector3.up*4+NightWatch.Aisle*5),
            ("Kitchen",new(23.5f,1.7f,-17),new(27.36f,1.8f,-15.4f)),
            ("Living",new(13,1.7f,-22),new(14.3f,1.7f,-27.4f)),
            ("Car",new(-4.4f,1.6f,-19.5f),new(-1.6f,1.2f,-22.3f))};
        foreach(bool night in new[]{false,true})
        {
            SetLight(night);
            yield return Reflect();
            foreach(var (name,from,to) in spots)
            {
                Glazing.Reset();
                if(!night) Look(name+"Before",from,to);
                // A burst over the middle of the picture: single holes on the left, more on the right.
                view.transform.position=from;
                view.transform.LookAt(to);
                for(int i=0;i<27;i++)
                    Fire(from,from+view.transform.TransformDirection(new Vector3((i%9-4)*.16f,(i/9-1)*.16f,1)));
                int single=Glazing.Broken;
                for(int k=0;k<10;k++) Fire(from,from+view.transform.TransformDirection(new Vector3(.05f+.02f*(k%5),.03f*(k/5),1)));
                Look(name+(night?"Night":"After"),from,to);
                Debug.Log($"Glass picture {name} broken={single}");
            }
        }
        Debug.Log($"Glass passed={ok}");
        Application.Quit(ok?0:1);
    }
}
