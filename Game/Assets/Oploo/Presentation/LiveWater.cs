using UnityEngine;

// The water before the pump runs. A cable has snapped off the lamp post in the crossing and its bare end
// hangs in the water. It strikes in bursts: thin branching discharges run over the surface and up the
// legs of whoever stands there, and the water around them lights up.
public sealed partial class WatchView
{
    static readonly Vector3 LivePost=new(-24,0,-56),LiveEnd=new(-25.3f,CrossingLevel,-57.5f);
    sealed class Filament
    {
        public LineRenderer trunk,twig,glow;
        public Vector3 from,to;
        public float left,redraw,power;
        public bool body;
    }
    readonly Filament[] filaments=new Filament[6];
    readonly Vector3[] jag=new Vector3[17];
    readonly Vector4[] volts=new Vector4[3];
    static readonly string[] voltNames={"_VoltA","_VoltB","_VoltC"};
    GameObject liveWire;
    int nextFilament,nextVolt;
    float strikeAt,burstEnds,shockAt;

    void BuildLiveWater(Material rubber,Material copper)
    {
        liveWire=Group(district,"Live discharge",Vector3.zero).gameObject;
        // The cable itself stays, dead, after the water is gone.
        HouseMesh cable=new(),bare=new();
        Vector3 top=LivePost+new Vector3(-.06f,3.1f,0),low=LiveEnd+new Vector3(.24f,.14f,.24f);
        Vector3 Hang(float t)
        {
            // Hangs almost straight down the post and swings out over the water at the end.
            var p=Vector3.Lerp(top,low,Mathf.Pow(t,2.2f));
            p.y=Mathf.Lerp(top.y,low.y,1-Mathf.Pow(1-t,1.5f))+.05f*Mathf.Sin(t*9);
            return p;
        }
        for(int i=0;i<26;i++) cable.Tube(Hang(i/26f),Hang((i+1)/26f),.022f,.022f,7);
        foreach(float y in new[]{2.96f,3.12f}) cable.Tube(LivePost+Vector3.up*y,LivePost+Vector3.up*(y+.05f),.075f,.075f,10);
        for(int i=0;i<5;i++)
        {
            var spread=Quaternion.Euler(0,i*72,0)*new Vector3(.05f,0,0);
            bare.Tube(low,LiveEnd+spread*.6f+new Vector3(.06f,.03f,.06f),.006f,.005f,5);
            bare.Tube(LiveEnd+spread*.6f+new Vector3(.06f,.03f,.06f),LiveEnd+spread+Vector3.down*.03f,.005f,.003f,5);
        }
        cable.Attach(district,"Snapped cable",rubber);
        bare.Attach(district,"Bare wires",copper);

        fx??=new Fx(root,lens);
        Material core=fx.Filament(3.4f),halo=fx.Filament(.55f);
        LineRenderer Line(string name,Material mat,float width)
        {
            var line=Group(liveWire.transform,name,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial=mat;
            line.useWorldSpace=true;
            line.widthMultiplier=width;
            line.widthCurve=new AnimationCurve(new Keyframe(0,1),new Keyframe(.7f,.6f),new Keyframe(1,.15f));
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;
            line.numCornerVertices=0;
            line.enabled=false;
            return line;
        }
        for(int i=0;i<filaments.Length;i++)
            filaments[i]=new Filament{trunk=Line("Discharge",core,.022f),twig=Line("Branch",core,.012f),glow=Line("Discharge glow",halo,.17f)};
    }

    // A crooked line between two points. Halves the pieces and pushes each middle aside, less and less.
    void Crooked(Vector3 from,Vector3 to,float swing,bool body)
    {
        jag[0]=from;jag[16]=to;
        for(int half=8;half>0;half/=2,swing*=.55f)
        for(int i=half;i<16;i+=half*2)
        {
            var push=Random.insideUnitSphere*swing;
            if(!body) push.y=Mathf.Abs(push.y)*.3f;
            jag[i]=(jag[i-half]+jag[i+half])*.5f+push;
        }
        if(body) return;
        // Runs over the water, with a short hop here and there.
        for(int i=0;i<17;i++) jag[i].y=Mathf.Max(jag[i].y,CrossingLevel+.012f);
    }
    void Redraw(Filament f)
    {
        float length=(f.to-f.from).magnitude;
        Crooked(f.from,f.to,length*.2f,f.body);
        f.trunk.positionCount=f.glow.positionCount=17;
        f.trunk.SetPositions(jag);f.glow.SetPositions(jag);
        int fork=Random.Range(4,11);
        var way=Quaternion.Euler(0,Random.Range(25f,60f)*(Random.value<.5f?-1:1),0)*(f.to-f.from)*Random.Range(.25f,.5f);
        var root=jag[fork];
        Crooked(root,root+way,length*.09f,f.body);
        f.twig.positionCount=17;
        f.twig.SetPositions(jag);
        float bright=f.power*Random.Range(.55f,1f);
        f.trunk.startColor=f.trunk.endColor=f.twig.startColor=f.twig.endColor=new Color(.80f,.90f,1,bright);
        f.glow.startColor=f.glow.endColor=new Color(.20f,.42f,1,bright);
        f.redraw=Random.Range(.025f,.05f);
    }
    void Discharge(Vector3 from,Vector3 to,float power,bool body=false)
    {
        var f=filaments[nextFilament];
        nextFilament=(nextFilament+1)%filaments.Length;
        f.from=from;f.to=to;f.power=power;f.body=body;f.left=Random.Range(.07f,.17f);
        f.trunk.enabled=f.twig.enabled=f.glow.enabled=true;
        Redraw(f);
        var middle=Vector3.Lerp(from,to,body?0:.35f);
        volts[nextVolt]=new Vector4(middle.x,middle.z,power*.9f,body?.9f:1.1f+.5f*(to-from).magnitude);
        nextVolt=(nextVolt+1)%volts.Length;
    }
    // A spot on the live half, close to this one if possible.
    static Vector3 LiveSpot(Vector3 near,float reach)
    {
        for(int i=0;i<12;i++)
        {
            var turn=Random.insideUnitCircle.normalized*Random.Range(.35f*reach,reach);
            var p=new Vector3(near.x+turn.x,CrossingLevel,near.z+turn.y);
            if(NightWatch.LivePool(p)) return p;
        }
        return new Vector3(near.x,CrossingLevel,near.z);
    }

    void DrawLiveWater(NightWatch state,float dt)
    {
        bool live=state.Powered && !state.Drained;
        if(!live)
        {
            if(!liveWire.activeSelf) return;
            liveWire.SetActive(false);
            for(int i=0;i<volts.Length;i++){volts[i]=new(0,0,0,1);crossing.SetVector(voltNames[i],volts[i]);}
            foreach(var f in filaments){f.left=0;f.trunk.enabled=f.twig.enabled=f.glow.enabled=false;}
            return;
        }
        if(!liveWire.activeSelf) liveWire.SetActive(true);
        foreach(var f in filaments)
        {
            if(f.left<=0) continue;
            f.left-=dt;
            if(f.left<=0) f.trunk.enabled=f.twig.enabled=f.glow.enabled=false;
            else if((f.redraw-=dt)<=0) Redraw(f);
        }
        for(int i=0;i<volts.Length;i++)
        {
            volts[i].z*=Mathf.Exp(-9*dt);
            crossing.SetVector(voltNames[i],volts[i]);
        }
        if((actor.position-LiveEnd).sqrMagnitude>40*40) return;
        float now=Time.time;
        if(now>=strikeAt)
        {
            // A few strikes shortly after each other, then a pause.
            if(now>=burstEnds)
            {
                burstEnds=now+Random.Range(.25f,.8f);
                var tip=LiveEnd+Vector3.up*.02f;
                fx.WaterSpark(tip,1);
                if(bank!=null) Near("electric",tip,.45f,Random.Range(.9f,1.1f));
            }
            bool far=Random.value<.4f;
            var from=far?LiveSpot(new(-25.4f,0,-58),4.6f):LiveEnd;
            Discharge(from,LiveSpot(from,far?1.5f:2.6f),Random.Range(.6f,1));
            strikeAt=now+Random.Range(.05f,.14f);
            if(strikeAt>=burstEnds) strikeAt=now+Random.Range(.35f,1.1f);
        }
        if(now<shockAt) return;
        shockAt=now+Random.Range(.09f,.2f);
        // Up the legs of one walker that stands in it.
        int count=state.Enemies.Count;
        for(int i=0,k=count>0?Random.Range(0,count):0;i<count;i++)
        {
            var e=state.Enemies[(i+k)%count];
            if(e.sparrow || e.entry>=0 || !NightWatch.LivePool(e.position)) continue;
            var foot=new Vector3(e.position.x,CrossingLevel,e.position.z);
            var side=Random.insideUnitCircle*.2f;
            Discharge(foot+new Vector3(side.x*2,0,side.y*2),foot+new Vector3(side.x,e.crawler || e.pig?.35f:Random.Range(.5f,1.25f),side.y),.8f,true);
            if(Random.value<.35f) fx.WaterSpark(foot,.5f);
            break;
        }
    }
}
