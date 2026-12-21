using UnityEngine;

public sealed partial class NightWatch
{
    // Fixed layout for rendering comparisons only. Reset before returning to live simulation.
    internal Walker StageResidents(int count)
    {
        Reset(20);
        for(int i=0;i<count;i++)
            active.Add(new Walker{slot=(i+2)%24,age=3,hp=950,gait=1,heading=Vector3.left,
                position=count==1?new(32,.11f,-18.5f):new(32+i/6*1.35f,.11f,-21.5f+i%6*1.2f)});
        return active[0];
    }
}

public sealed partial class WatchView
{
    internal bool CheckBootContact(NightWatch.Walker resident)
    {
        var model=cast[0];
        var boots=new System.Collections.Generic.List<Transform>();
        foreach(var joint in model.body.GetComponentsInChildren<Transform>())
            if(joint.name=="Ankle") boots.Add(joint);
        if(boots.Count!=2) return false;
        float min=float.MaxValue,max=0;
        int planted=0;
        for(int frame=0;frame<64;frame++)
        {
            resident.travel=frame*(2*Mathf.PI/64)/(4.65f+.17f*(resident.slot%3));
            model.Pose(resident,20,5);
            foreach(var boot in boots)
            {
                float heel=boot.TransformPoint(0,-.104f,-.086f).y-resident.position.y;
                float toe=boot.TransformPoint(0,-.104f,.194f).y-resident.position.y;
                min=Mathf.Min(min,Mathf.Min(heel,toe));
                max=Mathf.Max(max,Mathf.Max(heel,toe));
                if(Mathf.Abs(heel)<.005f && Mathf.Abs(toe)<.005f) planted++;
            }
        }
        Debug.Log($"Work boots min={min:F4} max={max:F4} planted={planted}/128");
        return min>-.006f && max>.04f && planted>=48 && planted<100;
    }

    internal void HideResidentTestGun()=>blaster.gameObject.SetActive(false);
}

public partial class VillageWalk
{
    System.Collections.IEnumerator ResidentCheck(System.Action<bool> done)
    {
        var e=watch.StageResidents(1);
        bool ok=true;
        menuPreview=false;
        overlay.Begin(false);
        System.Collections.IEnumerator Shot(string name,float height=1.1f,float distance=2.4f)
        {
            watchView.Draw(watch);
            watchView.HideResidentTestGun();
            // Allow skinning to consume the new transforms before capturing the pose.
            yield return null;
            view.transform.position=e.position+new Vector3(-distance,height,.25f);
            view.transform.LookAt(e.position+Vector3.up*height);
            ok &= Capture("Resident"+name+".png",1600,900);
        }
        watchView.Draw(watch);
        ok &= watchView.CheckBootContact(e);
        e.travel=.45f;
        yield return Shot("Walk",.87f);
        for(int variant=3;variant<6;variant++)
        {
            e.slot=variant;
            yield return Shot("Outfit"+variant,1.05f,2.1f);
        }
        e.slot=2;
        yield return Shot("Face",1.38f,1.35f);
        e.heading=new Vector3(-.5f,0,.866f);
        e.age+=.1f;
        yield return Shot("Turn",.86f);
        e.heading=Vector3.left;
        e.attack=NightWatch.Attack.Right;
        e.swing=.45f;
        yield return Shot("Strike");
        e.swing=0;
        e.MarkHit(e.Skull+Vector3.forward*.12f,true,false);
        yield return new WaitForSeconds(.14f);
        yield return Shot("Hit",1.22f);
        e.fall=1.1f;
        yield return Shot("Fall",.3f,3.2f);
        watch.StageResidents(24);
        watchView.Draw(watch);
        menuPreview=true;
        yield return null;
        view.transform.position=new(27.9f,1.55f,-18.5f);
        view.transform.LookAt(new Vector3(34,1,-18.5f));
        ok &= Capture("ResidentCrowd.png",1600,900);
        int limit=Application.targetFrameRate;
        Application.targetFrameRate=-1;
        var target=RenderTexture.GetTemporary(2560,1440,24);
        view.enabled=false;
        view.targetTexture=target;
        var timer=new System.Diagnostics.Stopwatch();
        int frames=0;
        void Count(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
        {
            if(camera==view && camera.targetTexture==target) frames++;
        }
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=Count;
        var eye=view.transform.position;
        var facing=view.transform.rotation;
        for(int frame=0;frame<420;frame++)
        {
            if(frame==60) timer.Restart();
            foreach(var resident in watch.Enemies)
            {
                resident.age+=1f/120;
                resident.travel+=resident.Speed(20)/120;
            }
            watchView.Draw(watch);
            view.transform.SetPositionAndRotation(eye,facing);
            Canvas.ForceUpdateCanvases();
            view.Render();
            yield return null;
        }
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=Count;
        var previous=RenderTexture.active;
        RenderTexture.active=target;
        var probe=new Texture2D(1,1);
        probe.ReadPixels(new Rect(0,0,1,1),0,0,false);
        timer.Stop();
        Destroy(probe);
        RenderTexture.active=previous;
        view.targetTexture=null;
        view.enabled=true;
        RenderTexture.ReleaseTemporary(target);
        Application.targetFrameRate=limit;
        ok &= frames==420 && watch.Enemies.Count==24;
        Debug.Log($"Resident crowd 1440p offscreen active={watch.Enemies.Count} frames={frames} fps={360/timer.Elapsed.TotalSeconds:F1} passed={ok}");
        done(ok);
    }
}
