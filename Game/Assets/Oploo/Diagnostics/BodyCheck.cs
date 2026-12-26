using UnityEngine;

public sealed partial class NightWatch
{
    internal Walker StageVictim(Vector3 at,Vector3 heading,int slot,bool crawler)
    {
        var e=new Walker{slot=slot,age=3,hp=1,gait=1,travel=slot*.37f,heading=heading,position=at,floor=at.y,crawler=crawler};
        active.Add(e);
        return e;
    }
    internal void StageDeath(Walker e){active.Remove(e);fallen.Add(e);}
    internal void StageClock(float dt)
    {
        for(int i=fallen.Count-1;i>=0;i--)
        {
            Sail(fallen[i],dt);
            if((fallen[i].fall+=dt)>BodyLife(fallen[i])) fallen.RemoveAt(i);
        }
    }
}

public sealed partial class WatchView
{
    // How the bodies ended up: calm, on the ground, and what came off.
    internal bool BodyReport(float floor,int expected,out string text)
    {
        int calm=0,limbs=0,heads=0;
        float low=9,high=0;
        foreach(var body in bodies)
        {
            if(body.Asleep) calm++;
            if(body.Headless) heads++;
            foreach(int joint in Loose) if(body.actor.Lacks(joint)) limbs++;
            float y=body.Middle.y-floor;
            low=Mathf.Min(low,y);high=Mathf.Max(high,y);
        }
        int loose=0;
        foreach(var bit in bits) if(!bit.Free) loose++;
        text=$"bodies={bodies.Count} calm={calm} heads={heads} limbs={limbs} loose={loose} height={low:F2}..{high:F2}";
        return bodies.Count==expected && low>.02f && high<.5f;
    }
    internal void ResetBodies()=>ClearBodies();
}

public partial class VillageWalk
{
    // Six ways to die, side by side in the garden: walking on, by a rifle, a shotgun, a headshot and a
    // grenade, and as a crawler. Then two against a wall. Every body has to end up lying on the ground.
    System.Collections.IEnumerator BodyCheck(System.Action<bool> done)
    {
        bool ok=true;
        const float Floor=.11f;
        int Gun(NightWatch.WeaponClass type)=>System.Array.FindIndex(NightWatch.Catalogue,g=>g.Class==type);
        int rifle=Gun(NightWatch.WeaponClass.Rifle),shotgun=Gun(NightWatch.WeaponClass.Shotgun);
        var middle=new Vector3(33.5f,Floor,-18.5f);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("Enamel");
        wall.transform.localScale=new Vector3(.2f,2.4f,5);
        menuPreview=false;
        overlay.Begin(false);
        for(int scene=0;scene<2;scene++)
        {
            bool against=scene==1;
            wall.SetActive(against);
            wall.transform.position=middle+new Vector3(1.15f,1.2f,0);
            Physics.SyncTransforms();
            watch.Reset(8);
            watchView.ResetBodies();
            int count=against?3:6;
            var crowd=new NightWatch.Walker[count];
            for(int i=0;i<count;i++)
                crowd[i]=watch.StageVictim(middle+Vector3.forward*((i-(count-1)*.5f)*1.45f),Vector3.left,i+scene*7,!against && i==5);
            var eye=middle+new Vector3(-5.6f,1.9f,-.6f);
            void Look()
            {
                watchView.Draw(watch);
                watchView.HideResidentTestGun();
                view.transform.position=eye;
                view.transform.LookAt(middle+Vector3.up*.7f);
            }
            for(int i=0;i<6;i++){foreach(var e in crowd) e.travel+=.03f;Look();yield return null;}
            void Shoot(NightWatch.Walker e,int gun,float height,float side,bool head)
            {
                var hit=e.position+new Vector3(-.12f,height,side);
                watch.StageDeath(e);
                watchView.BloodAt(hit,head,true,false);
                watchView.DrawTrace(hit+Vector3.left*4,hit+Vector3.right*3,Vector3.zero,gun,false,0,false);
            }
            if(against)
            {
                Shoot(crowd[0],rifle,1.25f,0,false);
                Shoot(crowd[1],shotgun,1.2f,0,false);
                Shoot(crowd[2],shotgun,1.6f,0,true);
            }
            else
            {
                watch.StageDeath(crowd[0]);
                Shoot(crowd[1],rifle,1.25f,.08f,false);
                Shoot(crowd[2],shotgun,1.2f,-.05f,false);
                Shoot(crowd[3],rifle,1.6f,0,true);
                watch.StageDeath(crowd[4]);
                var blast=crowd[4].position+new Vector3(-.7f,.15f,.3f);
                watchView.BloodAt(crowd[4].position+Vector3.up,false,true,false);
                watchView.BlastAt(blast,NightWatch.Burn.Fire);
                Shoot(crowd[5],rifle,.35f,0,false);
            }
            float[] moments={.12f,.3f,.55f,.95f,2.6f};
            float t=0;
            int next=0;
            while(t<3.4f)
            {
                float dt=Mathf.Min(Time.deltaTime,1f/30);
                t+=dt;
                watch.StageClock(dt);
                Look();
                yield return null;
                if(next<moments.Length && t>=moments[next])
                {
                    ok &= Capture($"Bodies{(against?"Wall":"")}{next}.png",1600,900);
                    next++;
                }
            }
            bool fine=watchView.BodyReport(Floor,Mathf.Min(count,GraphicsLevel.Current.Bodies),out string text);
            Debug.Log($"Bodies {(against?"wall":"open")} {text} passed={fine}");
            ok &= fine;
        }
        Destroy(wall);
        watchView.ResetBodies();
        done(ok);
    }
}
