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
        if(reload<0)
        {
            // Millimetres at the grip, independent of the sights and ballistic axis.
            var grip=action.right;
            var (outward,drop,roll,curl)=state.Current.Key switch
            {
                "op12"=>(4f,3f,-3f,.11f), "k12"=>(7f,3f,-2f,.19f),
                "wolf"=>(5f,4f,-3f,.14f), "vijf"=>(6f,3f,-2f,.16f),
                "zak"=>(8f,2f,-1f,.21f), "straal"=>(5f,3f,-2f,.16f),
                "haak"=>(3f,3f,-3f,.10f), "eclipse"=>(6f,2f,-1f,.18f),
                "kort" or "msmc"=>(6f,3f,-2f,.16f),
                "hamer" or "schar" or "zaag"=>(5f,4f,-3f,.13f),
                "spark" or "duin" or "prik" or "pijp"=>(4f,3f,-2f,.12f),
                "trom" or "oud" or "valk" or "galm"=>(5f,3f,-2f,.14f),
                "brak" or "peel" or "donder" or "storm" or "vespers"=>(4f,4f,-3f,.12f),
                "cinder" or "dubbel"=>(2f,2f,2f,.07f),
                "eik" or "boer" or "licht"=>(2f,3f,1f,.08f),
                "kanon" or "reiger" or "sperwer"=>(4f,2f,-1f,.14f),
                "buis" or "boog" or "haan" or "zwerm" or "wiek"=>(2f,2f,-1f,.07f),
                _=>(3f,3f,-2f,.1f)
            };
            float blend=.35f+.65f*ads;
            grip.turn*=Quaternion.Euler((action.wrist?-2:3)*blend,0,roll*blend);
            grip.at+=new Vector3(outward,-drop,0)*(.001f*blend);
            for(int i=1;i<15;i++)
            {
                if(i is >=3 and <=5) continue; // preserve the firing animation
                var q=grip.fingers[i];
                grip.fingers[i]=Quaternion.Slerp(q,q*q,curl*blend*(i<3?1:.6f));
            }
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
        public bool shell;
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
        c.shell=shell;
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
                if(c.bounces<2) BrassLands(hit.point,c.shell,c.velocity.magnitude);
                c.velocity=Vector3.Reflect(c.velocity,hit.normal)*.36f;
                if(++c.bounces==3) c.part.rotation=Quaternion.Euler(90,nextBrass*43,0);
            }
            else c.part.position+=step;
        }
    }
}
