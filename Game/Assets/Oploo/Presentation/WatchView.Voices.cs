using UnityEngine;

// What survivors say and breathe, what the horde sounds like from a distance, and the sounds that
// belong to a place in the village.
public sealed partial class WatchView
{
    // ---- lines. The men share an actor at a pitch of their own; the woman has her own actress.
    internal float VoiceLevel=1;
    readonly float[] spokeAt=new float[8];
    float anyoneSpoke;
    bool wasReloading,wasDown,wasThrown,voiceReady;
    internal void Speak(int slot,string line,Vector3? from=null,float chance=1)
    {
        if(bank==null || VoiceLevel<=0 || Random.value>chance) return;
        int who=slot&7;
        // Nobody talks over themselves, and a squad never talks all at once. A cry for help always comes through.
        bool urgent=line=="vo_medic";
        if(Time.time<spokeAt[who] || !urgent && Time.time<anyoneSpoke) return;
        bool woman=HollowMesh.Woman(slot);
        var clip=bank.Pick(woman?"vof"+line.Substring(2):line);
        if(clip==null) return;
        float pitch=(woman?1:.94f+.045f*(slot&3))*Random.Range(.985f,1.015f);
        spokeAt[who]=Time.time+clip.length+(urgent?6:9);
        anyoneSpoke=Time.time+clip.length+2.5f;
        if(from is Vector3 at) Carry(clip,at+Vector3.up*1.5f,.8f*VoiceLevel,pitch,48);
        else PlayFlat(clip,.42f*VoiceLevel,pitch,16000);
    }

    int OwnVoice=>ownSlot;
    int ownSlot;
    internal void SetOwnVoice(int slot)=>ownSlot=slot;

    void VoiceAudio(NightWatch state,NightWatch.Walker near,float nearDistance,float dt)
    {
        bool reloading=state.Reload>0,thrown=state.frag.active && !state.Cooking;
        bool company=state.InSquad && !state.Versus;
        if(voiceReady && !state.Out)
        {
            // Alone, they only mutter now and then.
            if(reloading && !wasReloading && near!=null && nearDistance<8) Speak(OwnVoice,"vo_reload",null,company?.6f:.16f);
            if(thrown && !wasThrown) Speak(OwnVoice,"vo_grenade",null,company?.8f:.3f);
            if(state.Down && !wasDown && company) Speak(OwnVoice,"vo_medic");
            if(wasDown && !state.Down && company) Speak(OwnVoice,"vo_cover",null,.6f);
        }
        voiceReady=true;
        wasReloading=reloading;wasDown=state.Down;wasThrown=thrown;
        Breathing(state,dt);
        Horde(state,dt);
    }

    // ---- breath: out of breath after a long run, and short and heavy when nearly down
    AudioSource breathing;
    float effort,breathGain;
    void Breathing(NightWatch state,float dt)
    {
        effort=Mathf.Clamp(effort+(runSprint && runInput>.1f?dt/9:-dt/5),0,1);
        float hurt=state.Out || state.Health<=0?0:Mathf.InverseLerp(.42f,.15f,state.Health/(float)Mathf.Max(1,state.MaxHealth));
        float want=state.Out?0:Mathf.Max(hurt*.34f,Mathf.InverseLerp(.55f,1,effort)*.15f);
        breathGain=Mathf.MoveTowards(breathGain,want,dt*.3f);
        if(breathing==null)
        {
            if(breathGain<=0 || !bank.Has("breath_loop")) return;
            breathing=Loop(root,"breath_loop",0);
        }
        breathing.pitch=Mathf.Lerp(.96f,1.08f,hurt);
        Run(breathing,breathGain*effectsGain*Mathf.Clamp01(VoiceLevel*2));
    }

    // ---- many throats at once. The nearest walkers have voices of their own; this is the rest of them.
    AudioSource horde;
    float hordeGain;
    Vector3 hordeWay;
    void Horde(NightWatch state,float dt)
    {
        if(state.Versus || !bank.Has("horde_loop")){if(horde!=null) horde.Stop();return;}
        float crowd=0;
        var middle=Vector3.zero;
        foreach(var e in state.Enemies)
        {
            if(e.pig || e.sparrow) continue;
            var way=e.position-actor.position;
            float d=way.magnitude;
            if(d>48) continue;
            float share=Mathf.InverseLerp(48,12,d);
            crowd+=share;
            middle+=way/Mathf.Max(1,d)*share;
        }
        float want=Mathf.Clamp01((crowd-1.5f)/11);
        hordeGain=Mathf.MoveTowards(hordeGain,want,dt*.22f);
        if(horde==null)
        {
            if(hordeGain<=0) return;
            horde=Loop(root,"horde_loop",30);
            horde.spatialBlend=.72f;
            horde.gameObject.AddComponent<AudioLowPassFilter>();
        }
        if(crowd>0) hordeWay=Vector3.Lerp(hordeWay,middle/crowd,1-Mathf.Exp(-2*dt));
        horde.transform.position=actor.position+Vector3.up+hordeWay*7;
        horde.GetComponent<AudioLowPassFilter>().cutoffFrequency=Mathf.Lerp(Enclosed?900:2600,Enclosed?2200:7500,hordeGain);
        Run(horde,Mathf.Sqrt(hordeGain)*.36f*effectsGain);
    }

    // ---- places
    sealed class Landmark
    {
        public string role;
        public Vector3 at;
        public float reach,level;
        public AudioSource source;
    }
    Landmark[] landmarks;
    AudioSource stream,crickets;
    float streamAt,cricketGain,callTimer=20,clockTimer=70,farTimer=45;
    Vector3 streamPoint;

    void VillageAudio(NightWatch state,bool inside,float dt)
    {
        landmarks??=new Landmark[]
        {
            new(){role="mill_loop",at=MillCentre+Vector3.up*3.4f,reach=19,level=.5f},
            new(){role="wheel_loop",at=Watermill.Centre+Watermill.N*.9f+Vector3.up*.9f,reach=24,level=.46f},
            new(){role="gate_loop",at=NightWatch.Sites[(int)NightWatch.Site.Shortcut],reach=15,level=.24f}
        };
        float outside=Enclosed?.4f:1;
        foreach(var mark in landmarks)
        {
            // Nothing to play for a place on the other side of the village.
            bool close=(mark.at-actor.position).sqrMagnitude<mark.reach*mark.reach;
            if(mark.source==null)
            {
                if(!close || !bank.Has(mark.role)) continue;
                mark.source=Loop(root,mark.role,mark.reach);
                mark.source.transform.position=mark.at;
            }
            Run(mark.source,close?mark.level*windVolume*effectsGain*(mark.role=="mill_loop"?1:outside):0);
        }
        Stream(outside,dt);

        float dusk=Shader.GetGlobalFloat("_OplooDusk"),rain=Shader.GetGlobalFloat("_OplooRain");
        cricketGain=Mathf.MoveTowards(cricketGain,space==EchoSpace.Field?dusk*(1-rain):space==EchoSpace.Street?dusk*(1-rain)*.35f:0,dt*.25f);
        if(crickets==null && cricketGain>0 && bank.Has("night_loop")) crickets=Loop(root,"night_loop",0);
        if(crickets!=null) Run(crickets,cricketGain*.075f*windVolume);

        // Animals, the clock in the tower and people who were not as lucky as you.
        callTimer-=dt;
        if(callTimer<=0)
        {
            callTimer=Random.Range(24f,58f);
            string call=dusk>.5f?"amb_owl":Random.value<.62f?"amb_cow":Random.value<.6f?"amb_sheep":"amb_rooster";
            Distant(call,Random.Range(.05f,.09f)*outside,inside?1500:5200,Random.Range(-.65f,.65f));
        }
        clockTimer-=dt;
        if(clockTimer<=0)
        {
            clockTimer=Random.Range(210f,290f);
            float far=Vector3.Distance(actor.position,NightWatch.ChurchOrigin);
            Distant("amb_clock",Mathf.Lerp(.3f,.07f,Mathf.InverseLerp(15,170,far))*outside,Mathf.Lerp(9000,2200,Mathf.InverseLerp(15,150,far))*(inside?.4f:1),PanTo(NightWatch.ChurchOrigin));
        }
        // In a match between players, a far shot would only mislead.
        if(state.Versus) return;
        farTimer-=dt;
        if(farTimer>0) return;
        farTimer=Random.Range(70f,150f);
        float pan=Random.Range(-.7f,.7f);
        if(Random.value<.5f){Distant("amb_scream",Random.Range(.05f,.085f)*outside,inside?1200:3400,pan);return;}
        int weight=Random.Range(0,3),count=Random.Range(2,6);
        for(int i=0;i<count;i++)
            ScheduleEcho(bank.Pick(farRoles[weight]),.05f+i*Random.Range(.28f,.55f),.06f*outside,Random.Range(.94f,1.02f),inside?700:1500,pan);
    }

    void Distant(string role,float volume,float cutoff,float pan)
        =>PlayFlat(bank.Pick(role),volume,Random.Range(.95f,1.05f),cutoff,pan);

    // The water sounds from the nearest bank of the stream around the Watermolen.
    void Stream(float outside,float dt)
    {
        streamAt-=dt;
        if(streamAt<=0)
        {
            streamAt=.4f;
            float best=float.MaxValue;
            var eye=new Vector2(actor.position.x,actor.position.z);
            var shore=Wading.Stream;
            for(int i=0,j=shore.Length-1;i<shore.Length;j=i++)
            {
                Vector2 a=shore[j],edge=shore[i]-a;
                var p=a+edge*Mathf.Clamp01(Vector2.Dot(eye-a,edge)/edge.sqrMagnitude);
                float sq=(p-eye).sqrMagnitude;
                if(sq<best){best=sq;streamPoint=new(p.x,.1f,p.y);}
            }
        }
        const float reach=15;
        bool close=(streamPoint-actor.position).sqrMagnitude<reach*reach;
        if(stream==null)
        {
            if(!close || !bank.Has("stream_loop")) return;
            stream=Loop(root,"stream_loop",reach);
            stream.transform.position=streamPoint;
        }
        stream.transform.position=Vector3.Lerp(stream.transform.position,streamPoint,1-Mathf.Exp(-3*dt));
        Run(stream,close?.34f*windVolume*outside:0);
    }

    void ResetVoices()
    {
        voiceReady=false;
        effort=breathGain=hordeGain=cricketGain=anyoneSpoke=0;
        System.Array.Clear(spokeAt,0,spokeAt.Length);
        callTimer=Random.Range(14f,30f);
        clockTimer=Random.Range(60f,120f);
        farTimer=Random.Range(40f,80f);
        if(breathing!=null) breathing.Stop();
        if(horde!=null) horde.Stop();
        if(stream!=null) stream.Stop();
        if(crickets!=null) crickets.Stop();
        if(landmarks!=null) foreach(var mark in landmarks) if(mark.source!=null) mark.source.Stop();
    }
}
