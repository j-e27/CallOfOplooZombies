using UnityEngine;

public sealed partial class NightWatch
{
    internal void StagePistolReload(float progress,bool empty)
    {
        Ammo=empty?0:1;
        Cooldown=0;
        BeginReload();
        Reload=ReloadDuration*(1-progress);
    }
}

public sealed partial class WatchView
{
    internal void PistolPose(NightWatch state,float aim,bool sprint,float dt)
    {
        SetMoving(sprint?1:0,sprint);
        PoseViewModel(state,aim,state.Cooldown/state.FireDelay,0,0,
            Vector3.Lerp(new(.177f,-.151f,.516f),new(0,-.081f,.568f),aim),dt);
    }

    internal void ClearPistolPose()=>ResetViewModel();

    internal bool CheckClassic(string name)
    {
        float travel=-classicSlide.localPosition.z;
        float drop=-magazines[0].localPosition.y;
        var sight=lens.WorldToViewportPoint(classicSlide.TransformPoint(SightPoints[0]));
        var rear=lens.transform.InverseTransformPoint(classicSlide.TransformPoint(0,.07f,-.038f));
        bool ok=rear.z>lens.nearClipPlane && name switch
        {
            "Aim"=>Mathf.Abs(sight.x-.5f)<.003f && sight.y>.465f && sight.y<.5f,
            "Fire"=>travel>.01f,
            "Reload"=>travel<.001f && drop>.15f,
            "Empty"=>travel>.04f && drop>.15f,
            "Insert"=>travel>.04f && drop<.03f,
            "Release"=>travel<.001f && drop<.001f,
            _=>true
        };
        Debug.Log($"Classic {name} sight={sight:F4} rear={rear.z:F3} travel={travel:F3} drop={drop:F3} passed={ok}");
        return ok;
    }
}

public partial class VillageWalk
{
    bool PistolViews(NightWatch sample,Vector3 start)
    {
        bool ok=true;
        void Shot(string name,float aim=0,bool sprint=false)
        {
            watchView.PistolPose(sample,aim,sprint,1f/60);
            float fov=view.fieldOfView;
            if(aim==1) view.fieldOfView=normalFov*.68f;
            if(sprint) view.fieldOfView=normalFov+3.2f;
            ok &= watchView.CheckClassic(name);
            foreach(var (suffix,width,height) in new[]{("",1600,900),("Compact",1024,768),("Wide",2520,1080)})
                ok &= Capture("Pistol"+name+suffix+".png",width,height);
            view.fieldOfView=fov;
        }
        watchView.ClearPistolPose();
        Shot("Hip");
        Shot("Aim",1);
        for(int i=0;i<12;i++) watchView.PistolPose(sample,0,true,1f/60);
        Shot("Sprint",0,true);
        sample.Tick(TickTime,start,Vector3.forward,true);
        ok &= sample.Shots==1;
        watchView.PistolPose(sample,0,false,1f/60);
        sample.Tick(TickTime,start,Vector3.forward,false);
        Shot("Fire");
        watchView.ClearPistolPose();
        sample.Reset(1);
        sample.StagePistolReload(.46f,false);
        Shot("Reload");
        sample.StagePistolReload(.46f,true);
        Shot("Empty");
        sample.StagePistolReload(.77f,true);
        Shot("Insert");
        sample.StagePistolReload(.94f,true);
        Shot("Release");
        watchView.ClearPistolPose();
        Debug.Log($"Pistol views passed={ok}");
        return ok;
    }
}
