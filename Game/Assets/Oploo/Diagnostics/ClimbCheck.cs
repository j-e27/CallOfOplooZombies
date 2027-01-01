using System.Collections;
using UnityEngine;

public sealed partial class NightWatch
{
    internal static readonly string[] Climbs={"Ground","Lawn","Hurdle","Sill","Porch","Gate","Kitchen","Bus","Railing","Crawler"};
    // Somebody about to climb at one of these places, with everything that closes it still there.
    internal Walker StageClimb(int kind,bool runner)
    {
        Reset(runner?12:1);
        boards[0]=boards[1]=0;
        fitted[2]=0;
        var w=new Walker{slot=kind,hp=999,age=2,gait=1,runner=runner,heading=Vector3.forward};
        string name=Climbs[kind];
        switch(name)
        {
            case "Ground": case "Lawn":
                w.age=0;
                w.position=name=="Ground"?StreetEntries[0]:MeadowEntries[4];
                FromBelow(w);
                break;
            case "Hurdle": case "Sill":
                w.position=new(name=="Hurdle"?33.2f:29,.08f,GardenLane);w.heading=Vector3.left;w.breaching=true;
                break;
            case "Porch": case "Crawler": w.position=new(PorchX-1.4f,.08f,Sites[0].z);w.heading=Vector3.right;w.crawler=name=="Crawler";break;
            case "Gate": w.position=new(Sites[1].x,.08f,Sites[1].z-1.4f);break;
            case "Kitchen": w.entry=2;w.position=EntryAt(2);w.heading=Windows[2].normal;break;
            case "Bus":
                w.position=bus.Now.World(new Vector3(-Shuttle.HalfWidth-.7f,.08f,0));
                Leap(w,bus.Now.Local(w.position),new Vector3(-.55f,Shuttle.Floor,0),ThroughWindow(w),false);
                break;
            case "Railing":
                MillOpen=true;
                w.age=0;
                RouteArrival(w,MillPoint(-4.1f,5.94f,1.8f),0);
                break;
        }
        active.Add(w);
        return w;
    }
    internal void StepClimb(Walker w,float dt)
    {
        w.age+=dt;
        if(w.age<.65f) return;
        if(w.aboard){if(w.leap>0) TickAboard(w,dt);else w.gait=0;return;}
        if(EntryStep(w,dt,Vector3.up*500)) return;
        if(w.breaching){w.CrossGarden(dt,Round);return;}
        if(w.position.y>1){w.gait=0;return;}
        float pace=w.Speed(Round)*dt;
        w.position+=w.Flat*pace;w.travel+=pace;
        w.gait=Mathf.Min(1,w.gait+dt*7);
        w.ClearGate(StreetOpen);
    }
}

public sealed partial class WatchView
{
    // Wrists, hips and ankles of the only villager.
    internal Vector3 JointOf(int joint)=>cast[0].joints[joint].position;
}

// Every way in which the infected climb, in the real village. Measures whether the hands are on the edge, the hips
// stay above it and nothing jerks, and takes Climb*.png. Start with -oplooClimb.
public partial class VillageWalk
{
    IEnumerator ClimbViews()
    {
        yield return null;
        bool ok=true,graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        Switch(Mode.Survive);
        for(int i=0;i<20;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        hidePlayer=true;
        menuPreview=false;
        // The blends in a pose follow the frame time, so every frame counts for the same time on every machine.
        Time.captureFramerate=60;
        for(int kind=0;kind<NightWatch.Climbs.Length;kind++)
        for(int fast=0;fast<(kind is 0 or 4?2:1);fast++)
        {
            string name=NightWatch.Climbs[kind]+(fast==1?"Fast":"");
            var e=watch.StageClimb(kind,fast==1);
            watchView.ResetBodies();
            var start=e.position;
            var way=e.Flat;
            bool rising=e.gateLift<0 && start.y<1;
            var side=Vector3.Cross(Vector3.up,way);
            var middle=rising?start:start+way*1.1f;
            if(name=="Railing") middle=start-way*.4f;
            var eye=middle+side*2.1f+way*1.9f+Vector3.up*1.5f;
            // Brick on both sides of the garden gate, so look back at it from inside the passage.
            if(name=="Gate") eye=middle+side*.7f+way*3+Vector3.up*1.5f;
            int shot=0;
            float touch=9,crest=9,jerk=0,time=0;
            var last=new Vector3[HollowMesh.Count];
            float[] sills={-.5f,-.3f,-.1f,.1f,.3f,.42f},stages={.15f,.3f,.5f,.65f,.8f,.97f};
            while(time<5 && shot<6)
            {
                watch.StepClimb(e,1f/60);
                time+=1f/60;
                watchView.Draw(watch);
                if(time>.1f)
                    for(int j=0;j<last.Length;j++) jerk=Mathf.Max(jerk,(watchView.JointOf(j)-last[j]).magnitude*60);
                for(int j=0;j<last.Length;j++) last[j]=watchView.JointOf(j);
                bool due;
                if(rising) due=e.Emerged>=stages[shot];
                else
                {
                    if(!e.climb.on){yield return null;continue;}
                    float along=e.climb.along;
                    due=along>=sills[shot];
                    float top=e.climb.root.y+e.climb.high;
                    if(along> -.4f && along<.05f)
                        for(int i=0;i<2;i++) touch=Mathf.Min(touch,Mathf.Abs(watchView.JointOf(HollowMesh.Hand+i*HollowMesh.Side).y-top));
                    if(Mathf.Abs(along)<.08f) crest=Mathf.Min(crest,watchView.JointOf(HollowMesh.Pelvis).y-top);
                }
                if(due)
                {
                    shot++;
                    view.transform.position=eye;
                    view.transform.LookAt(middle+Vector3.up*(rising?.5f:.8f));
                    watchView.HideResidentTestGun();
                    if(graphics) ok &= Capture("Climb"+name+shot+".png",800,600);
                }
                yield return null;
            }
            bool fine=shot==6 && jerk<30 && (rising || e.crawler || touch<.14f && crest>.0f && crest<.5f);
            Debug.Log($"Climb {name} moments={shot}/6 hands={touch:F2} hips={crest:F2} fastest={jerk:F1} passed={fine}");
            ok &= fine;
        }
        Debug.Log("Climb passed="+ok);
        Application.Quit(ok?0:1);
    }
}
