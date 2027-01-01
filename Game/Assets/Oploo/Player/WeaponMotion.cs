using UnityEngine;

// Applies GunAction to the weapon in view, and the cases it throws out.
public sealed partial class WatchView
{
    int pendingCase=-1;
    float caseTimer;

    void PoseParts(NightWatch state,int gun,float dt,bool fired,float ads)
    {
        var action=actions[gun];
        float reload=state.Reload>0?1-state.Reload/state.ReloadDuration:-1;
        action.Evaluate(reload,state.Ammo==0,fired,state.Shots,dt);
        if(ads>0 && reload<0)
        {
            // Tuck the thumb below the sight line while keeping the trigger finger anchored.
            var grip=action.right;
            grip.turn*=Quaternion.Euler(3*ads,0,-4*ads);
            grip.at+=new Vector3(.003f,-.006f,0)*ads;
            for(int i=1;i<=2;i++)
                grip.fingers[i]=Quaternion.Slerp(grip.fingers[i],grip.fingers[i]*grip.fingers[i],.14f*ads);
        }
        var pieces=moving[gun];
        foreach(var move in action.parts)
        {
            if(!pieces.TryGetValue(move.Key,out var part)) continue;
            var to=move.Value;
            part.SetLocalPositionAndRotation(to.at,to.turn);
            if(part.gameObject.activeSelf==to.hidden) part.gameObject.SetActive(!to.hidden);
        }
        if(pendingCase>=0 && (caseTimer-=dt)<=0){Throw(pendingCase);pendingCase=-1;}
    }

    sealed class Brass
    {
        public Transform part;
        public Vector3 velocity;
        public float life,size;
        public int bounces;
    }
    readonly Brass[] spent=new Brass[24];
    int nextBrass;
    // A pump or bolt action throws its case when the action opens, everything else at once.
    void Eject(int gun)
    {
        // The double barrel keeps its cases until it breaks open.
        if(gun==6 || gun==25 || NightWatch.Catalogue[gun].Wonder || !lens) return;
        float wait=gun==2?.24f:gun==11 || gun==36?.46f:0;
        if(wait==0){Throw(gun);return;}
        pendingCase=gun;caseTimer=wait;
    }
    void Throw(int gun)
    {
        var kind=NightWatch.Catalogue[gun].Class;
        bool shell=kind==NightWatch.WeaponClass.Shotgun;
        int slot=nextBrass++%spent.Length;
        var c=spent[slot]??=new Brass();
        var kit=GunMesh.Get("kit");
        if(!c.part)
        {
            c.part=Group(district,"Spent casing",Vector3.zero);
            kit.Part(c.part,"Case");
            kit.Part(c.part,"Shell");
        }
        var cam=lens.transform;
        c.part.gameObject.SetActive(true);
        c.part.GetChild(0).gameObject.SetActive(!shell);
        c.part.GetChild(1).gameObject.SetActive(shell);
        c.size=shell?1:kind==NightWatch.WeaponClass.Pistol || kind==NightWatch.WeaponClass.Smg?.8f:kind==NightWatch.WeaponClass.Sniper?1.9f:1.15f;
        c.part.localScale=Vector3.one*(c.size*ViewScale);
        var port=models[gun];
        c.part.SetPositionAndRotation(port.TransformPoint(guns[gun].At("eject")),port.rotation*Quaternion.Euler(80,0,0));
        c.velocity=cam.right*(1.35f+.1f*(slot%7))+Vector3.up*(1.15f+.13f*(slot%5))-cam.forward*.43f;
        c.life=5;c.bounces=0;
    }
    void TickBrass(float dt)
    {
        foreach(var c in spent)
        {
            if(c==null || !c.part.gameObject.activeSelf) continue;
            if((c.life-=dt)<=0){c.part.gameObject.SetActive(false);continue;}
            // The weapon is drawn small and close to the lens. A case grows to its true size as it leaves.
            c.part.localScale=Vector3.one*(c.size*Mathf.Lerp(ViewScale,1,(5-c.life)*3.2f));
            if(c.bounces>=3) continue;
            c.velocity+=Physics.gravity*dt;
            var step=c.velocity*dt;
            c.part.Rotate(730*dt,240*dt,530*dt);
            if(Physics.Raycast(c.part.position,step,out var hit,step.magnitude+.007f,1,QueryTriggerInteraction.Ignore))
            {
                c.part.position=hit.point+hit.normal*.009f;
                c.velocity=Vector3.Reflect(c.velocity,hit.normal)*.36f;
                if(++c.bounces==3) c.part.rotation=Quaternion.Euler(90,nextBrass*43,0);
            }
            else c.part.position+=step;
        }
    }
}
