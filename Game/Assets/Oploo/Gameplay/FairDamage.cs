using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly Dictionary<Collider,Transform> fairProps=new();
    readonly List<Transform> targets=new(),fairOrder=new();
    Transform tentExit;
    BoxCollider exitBlock;
    int boardsLeft;
    float resetTargets;

    Transform Fragile(Transform parent,string name,Vector3 position,Vector3 size)
    {
        var item=Group(parent,name,position);
        var collider=item.gameObject.AddComponent<BoxCollider>();
        collider.size=size;
        fairProps.Add(collider,item);
        fairOrder.Add(item);
        return item;
    }

    void EmergencyExit(Transform tent,Material wood,Material brass)
    {
        tentExit=Fragile(tent,"Emergency exit",new(-4.95f,1.14f,0),new(.12f,2.28f,2));
        exitBlock=tentExit.GetComponent<BoxCollider>();
        for(int i=0;i<4;i++)
        {
            var plank=Group(tentExit,"Breakable board",new(0,-.8f+i*.54f,0));
            plank.localRotation=Quaternion.Euler(i%2==0?5:-4,0,0);
            Shape(plank,"Timber",Vector3.zero,new(.12f,.37f,2.19f),wood);
            for(int j=-1;j<=1;j+=2) Shape(plank,"Bolt",new(.066f,0,.94f*j),new(.025f,.05f,.05f),brass);
        }
    }
    void ResetFairDamage()
    {
        foreach(var item in fairProps.Values) item.gameObject.SetActive(true);
        foreach(var target in targets) target.localRotation=Quaternion.identity;
        boardsLeft=tentExit.childCount;
        for(int i=0;i<boardsLeft;i++) tentExit.GetChild(i).gameObject.SetActive(true);
        exitBlock.enabled=true;
        resetTargets=0;
    }
    internal void HitFairProp(NightWatch state,RaycastHit hit)
    {
        if(!fairProps.TryGetValue(hit.collider,out var prop)) return;
        if(prop==tentExit)
        {
            if(boardsLeft<=0) return;
            int nearest=-1;
            float distance=float.MaxValue;
            for(int i=0;i<tentExit.childCount;i++)
            {
                var plank=tentExit.GetChild(i);
                float diff=Mathf.Abs(plank.position.y-hit.point.y);
                if(!plank.gameObject.activeSelf || diff>=distance) continue;
                distance=diff;nearest=i;
            }
            tentExit.GetChild(nearest).gameObject.SetActive(false);
            if(--boardsLeft==0)
            {
                exitBlock.enabled=false;
                state.RefreshRoutes();
            }
            fx?.FootDust(hit.point,false);
        }
        else if(targets.Contains(prop))
        {
            bool stood=prop.localRotation==Quaternion.identity;
            prop.localRotation=Quaternion.Euler(84,0,0);
            if(stood && targets.TrueForAll(t=>t.localRotation!=Quaternion.identity))
                state.GalleryPrize(targets[2].position-targets[2].forward*3.4f);
            resetTargets=Time.time+3;
            fx?.PowerSpark(hit.point);
        }
        else
        {
            prop.gameObject.SetActive(false);
            if(prop.name=="Queue fence") state.RefreshRoutes();
            fx?.FootDust(hit.point,false);
        }
        AudioImpact(hit.point,prop!=tentExit);
    }

    internal bool TestExitDamaged=>boardsLeft==tentExit.childCount-1;
    internal void TestExitHit(NightWatch shooter)
    {
        Physics.SyncTransforms();
        var ray=new Ray(tentExit.position+tentExit.right,-tentExit.right);
        if(exitBlock.Raycast(ray,out var hit,2)) shooter.SceneryHit(shooter,hit);
    }
    internal bool VerifyFairDamage(NightWatch state)
    {
        Physics.SyncTransforms();
        var p=tentExit.position;
        bool ok=!HousePaths.WalkerClear(new Vector3(p.x,.08f,p.z));
        foreach(int side in new[]{-1,1})
        {
            var wall=p+tentExit.forward*(1.72f*side);
            ok &= !HousePaths.WalkerClear(new Vector3(wall.x,.08f,wall.z)) &&
                Physics.Linecast(wall+tentExit.right,wall-tentExit.right,1,QueryTriggerInteraction.Ignore);
        }
        state.Reset();
        var shooter=p+tentExit.right*1.35f;
        shooter.y=.08f;
        for(int i=0;i<4;i++)
            state.Tick(.20f,shooter,-tentExit.right,true);
        ok &= boardsLeft==0 && !exitBlock.enabled;
        for(int step=0;step<11;step++)
            ok &= HousePaths.WalkerClear(shooter-tentExit.right*(step*.27f));
        Debug.Log($"Exit shots={state.Shots} boards={boardsLeft} passage={ok}");
        void ShootAt(Transform prop,Vector3 centre,float range)
        {
            Vector3 from=centre-prop.forward*range;
            from.y=.08f;
            state.Tick(.21f,from,(centre-from-Vector3.up*1.52f).normalized,true);
        }
        var mark=targets[2];
        ShootAt(mark,mark.position+Vector3.up*.22f,2.5f);
        bool knocked=Quaternion.Angle(mark.localRotation,Quaternion.identity)>80;
        bool smashed=false;
        foreach(var item in fairProps.Values)
        {
            if(item.name!="Bar bottle") continue;
            ShootAt(item,item.position,.43f);
            smashed=!item.gameObject.activeSelf && state.Traces.Count>0 && TraceSurface(state.Traces[0])<0;
            break;
        }
        Debug.Log($"Gallery knocked={knocked} bar bottle broken={smashed}");
        ok &= knocked && smashed;
        ResetFairDamage();
        state.RefreshRoutes();
        ok &= !HousePaths.WalkerClear(new Vector3(p.x,.08f,p.z));
        Debug.Log($"Marquee exit destroyed and restored={ok}");
        return ok;
    }
}
