using UnityEngine;
using System.Collections.Generic;

// Shared materials and a reusable cast. No navigation or health rules here.
public sealed partial class WatchView
{
    readonly Transform root;
    readonly Material boots,trim;
    readonly Hollow.Wardrobe wardrobe;
    readonly Transform actor;
    readonly List<Hollow> cast=new();
    readonly List<Hound> hounds=new();
    Material houndFur,houndDark,houndBone,houndEye,houndEmber;
    readonly Transform blaster,slash;
    readonly GameObject flash;
    int shots;
    readonly AudioSource sound;
    readonly AudioClip zap;
    AudioClip click;                     // SupplyView's purchase confirm (kept as before)
    AudioSource[] nearby;
    int channel;

    void PlayNearby(AudioClip clip,Vector3 position,float volume,float pitch)
    {
        // Near emitters use the filtered voices (0..FilteredVoices-1) first, far ones the
        // unfiltered rest; each range falls back to the other when every voice is busy.
        bool near=Vector3.Distance(actor.position+Vector3.up*1.52f,position)<FilteredRange;
        int first=near?0:FilteredVoices;
        int count=near?FilteredVoices:nearby.Length-FilteredVoices;
        if(PlayNearbyRange(first,count,clip,position,volume,pitch)) return;
        PlayNearbyRange(near?FilteredVoices:0,near?nearby.Length-FilteredVoices:FilteredVoices,clip,position,volume,pitch);
    }

    bool PlayNearbyRange(int first,int count,AudioClip clip,Vector3 position,float volume,float pitch)
    {
        for(int i=0;i<count;i++)
        {
            channel=first+(channel+1)%count;
            var emitter=nearby[channel];
            if(emitter.isPlaying) continue;
            emitter.transform.position=position;
            emitter.pitch=pitch;
            MixEmitter(channel,position);
            emitter.PlayOneShot(clip,volume);
            return true;
        }
        return false;
    }
    int cleared;
    float lastReload,voiceTimer;
    Vector3 lastPosition;
    float movement,phase;
    float previousHurt;
    readonly PorchDoor porch;

    static Transform Shape(Transform parent,string name,Vector3 position,Vector3 size,Material mat,PrimitiveType type=PrimitiveType.Cube)
    {
        var item=GameObject.CreatePrimitive(type);
        item.name=name;
        var collider=item.GetComponent<Collider>();
        collider.enabled=false;
        Object.Destroy(collider);
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;
        item.transform.localScale=size;
        item.GetComponent<Renderer>().sharedMaterial=mat;
        return item.transform;
    }

    static AudioClip Tone(string name,float frequency,float length,float grit=0)
    {
        int n=(int)(44100*length);
        var data=new float[n];
        var rng=new System.Random(n);
        float rumble=0;
        for(int i=0;i<n;i++)
        {
            float t=i/44100f, phase=t*frequency*2*Mathf.PI;
            float noise=(float)rng.NextDouble()*2-1;
            rumble=Mathf.Lerp(rumble,noise,.08f);
            phase*=1-.24f*t/length;
            float body=.4f*Mathf.Sin(phase)+.2f*Mathf.Sin(phase*2.02f)+.12f*Mathf.Sin(phase*2.73f);
            float attack=Mathf.Min(1,t*(length>.5f?10:500));
            data[i]=attack*Mathf.Exp(-5*t/length)*Mathf.Clamp(body+grit*(rumble*2+noise*Mathf.Exp(-90*t)),-1,1);
        }
        var clip=AudioClip.Create(name,n,1,44100,false);
        clip.SetData(data,0);
        return clip;
    }

    internal WatchView(VillageWalk player,Aftermath aftermath)
    {
        var source=player.GetComponentInChildren<Renderer>().sharedMaterial;
        Material Paint(string code,bool lit=false)
        {
            ColorUtility.TryParseHtmlString("#"+code,out var colour);
            var m=new Material(source){color=colour};
            if(lit){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",colour*2);m.color=colour*3;}
            return m;
        }
        porch=Object.FindAnyObjectByType<PorchDoor>();
        actor=player.transform;
        boots=Paint("252633");

        trim=Paint("E5A94A");
        // Hellhound coat: charred brown with a darker ruff, bone teeth/claws and glowing
        // ember seams (ribs, maw, tail tip) alongside the lit eyes.
        houndFur=Paint("3C2C21");
        houndDark=Paint("191310");
        houndBone=Paint("DED2B0");
        houndEye=Paint("FF4A12",true);
        houndEmber=Paint("FF6A1E",true);
        houndEmber.SetColor("_EmissionColor",new Color(1f,.36f,.11f)*1.9f);
        houndEmber.color=new Color(.65f,.25f,.12f);
        wardrobe=new Hollow.Wardrobe(source,Paint("80D9FF",true));
        var amber=Paint("FFA43C",true);
        root=new GameObject("Night watch").transform;
        sound=root.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake=false;
        sound.spatialBlend=0;
        zap=Tone("Starter",134,.26f,.94f);   // GearView.voices[0]; all other clips come from SoundBank
        click=Tone("Latch",1230,.067f,.66f); // SupplyView purchase confirm
        InitAudio(player);
        var rig=player.transform;
        Shape(rig,"Satchel",new(0,1.16f,-.226f),new(.39f,.46f,.15f),boots);
        Shape(rig,"Pocket",new(0,1.08f,-.319f),new(.31f,.2f,.078f),trim);
        Shape(rig,"Reflector",new(0,1.30f,-.306f),new(.31f,.045f,.021f),amber);
        for(int i=0;i<2;i++)
        {
            Shape(player.limbs[i],"Shoe",new(0,-.755f,.05f),new(.215f,.16f,.34f),boots);
            Shape(player.limbs[i+2],"Glove",new(0,-.54f,0),new(.168f,.187f,.18f),boots);
        }
        BuildMill(Paint("403C36"),Paint("D0B06C"),Paint("62FFE3",true),amber);
        Cordons(Paint("827D72"),Paint("333942"),Paint("FF6620",true),Paint("928465"),Paint("345566"));
        BuildChurch(Paint("342C29"),Paint("AD8550"),amber,Paint("74FFE4",true));
        BuildSites(Paint("6C4126"),Paint("203933"),Paint("A52F21"),Paint("EFD8A4",true),amber);
        BuildRewards(Paint("19242A"),Paint("CBFFE1",true),Paint("CDA866"),new[]{Paint("EF5621"),Paint("D19D41"),Paint("20806B"),
            Paint("FF9B3C",true),Paint("7CFF9B",true)});
        blaster=new GameObject("Starter").transform;
        blaster.SetParent(player.view.transform,false);
        blaster.localScale=Vector3.one*.36f;
        slash=new GameObject("Melee").transform;
        slash.SetParent(player.view.transform,false);
        slash.gameObject.SetActive(false);
        var steel=Paint("B7C7CA");
        Shape(slash,"Sleeve",new(0,-.055f,-.062f),new(.067f,.082f,.19f),boots,PrimitiveType.Sphere);
        Shape(slash,"Glove",Vector3.zero,new(.069f,.079f,.081f),boots,PrimitiveType.Sphere);
        Shape(slash,"Trim",new(0,.039f,0),new(.016f,.008f,.061f),trim);
        Shape(slash,"Blade",new(0,.095f,.004f),new(.006f,.111f,.032f),steel);
        Shape(slash,"Tip",new(0,.151f,.011f),new(.006f,.052f,.018f),steel).localRotation=Quaternion.Euler(18,0,0);
        BuildGear(Paint("22242B"),Paint("855133"),Paint("CDA866"),new[]{amber,Paint("44D9FF",true),Paint("FF5620",true),Paint("FFE070",true),Paint("C181FF",true)});
        flash=new GameObject("Spark");
        flash.transform.SetParent(blaster,false);
        flash.transform.localPosition=new Vector3(0,.03f,.30f);
        lens=player.view;
        BuildViewmodel(Paint("363840"),boots,trim);
        BuildViewModel();
        BuildDefences(Paint("345566"),aftermath);
        BuildFlames();
        BuildVillageLook(player.compactVillage);
        DrapeAll();
        Hide();
    }


    Hollow portrait;
    readonly NightWatch.Walker visitor=new(){slot=1};
    public void Title(Transform camera)
    {
        if(portrait==null)
        {
            portrait=new Hollow(actor.parent,wardrobe);
            var glow=new GameObject("Ember light").AddComponent<Light>();
            glow.transform.SetParent(portrait.body,false);
            glow.transform.localPosition=new(.43f,1.76f,.63f);
            glow.color=new Color(1,.51f,.28f);
            glow.range=1.6f;
            glow.intensity=.31f;
            glow.shadows=LightShadows.None;
        }
        visitor.heading=(-camera.forward-camera.right*.43f);
        visitor.heading.y=0;
        visitor.age=1+Time.unscaledTime*.09f;
        visitor.position=camera.position+camera.forward*.89f+camera.right*.5f;
        visitor.position.y=.03f;
        portrait.Pose(visitor,1,5);
    }

    public void Hide()
    {
        if(portrait!=null) portrait.body.gameObject.SetActive(false);
        porch.SetAccess(false,false);
        root.gameObject.SetActive(false);
        blaster.gameObject.SetActive(false);
        slash.gameObject.SetActive(false);
        shots=cleared=0;
        previousHurt=lastReload=voiceTimer=movement=phase=0;
        AudioReset();
        ResetViewModel();
        lastPosition=actor.position;
        foreach(var f in cast) f.body.gameObject.SetActive(false);
        foreach(var h in hounds) h.Deactivate();
    }

    public void Draw(NightWatch state,float aim=0)
    {
        bool fired=DrawHooks(state);
        root.gameObject.SetActive(true);
        for(int i=0;i<signals.Count;i++)
        {
            var lamp=signals[i];
            lamp.enabled=(lamp.transform.position-actor.position).sqrMagnitude<225;
            if(lamp.enabled) lamp.intensity=Mathf.Sin(Time.time*5+i)>.54f?6:.35f;
        }
        DrawSites(state);
        DrawDefences(state);
        DrawRewards(state);
        NightWatch.Walker closest=null;
        float closestSq=121;
        int used=0,houndUsed=0,houndLights=0;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            var e=state.Enemies[i];
            float sq=(actor.position-e.position).sqrMagnitude;
            if(e.hound)
            {
                if(houndUsed==hounds.Count) hounds.Add(new Hound(root,houndFur,houndDark,houndBone,houndEye,houndEmber,houndUsed));
                // At most three hounds carry an ember light, and only inside 30 m, so a big
                // co-op pack never floods URP's additional-light list.
                bool lit=e.hp>0 && houndLights<3 && sq<900f;
                if(lit) houndLights++;
                hounds[houndUsed++].Pose(e,Mathf.Sqrt(sq),lit);
                continue;
            }
            if(used==cast.Count) cast.Add(new Hollow(root,wardrobe));
            cast[used].Pose(e,state.Round,Mathf.Sqrt(sq));
            if(sq<closestSq && e.age>.65f){closestSq=sq;closest=e;}
            if(cast[used].Stepped && sq<144)   // audio: zombie steps audible within ~12 m
                AudioFootstep(e.position,e.slot,e.runner);
            used++;
        }
        for(int i=0;i<state.Fallen.Count;i++)
        {
            var fallen=state.Fallen[i];
            if(fallen.hound)
            {
                if(houndUsed==hounds.Count) hounds.Add(new Hound(root,houndFur,houndDark,houndBone,houndEye,houndEmber,houndUsed));
                hounds[houndUsed++].Pose(fallen,Vector3.Distance(actor.position,fallen.position),false);
                continue;
            }
            if(used==cast.Count) cast.Add(new Hollow(root,wardrobe));
            cast[used++].Pose(fallen,state.Round,Vector3.Distance(actor.position,fallen.position));
        }
        for(int i=used;i<cast.Count;i++) cast[i].body.gameObject.SetActive(false);
        for(int i=houndUsed;i<hounds.Count;i++) hounds[i].Deactivate();
        blaster.gameObject.SetActive(!state.Scoped(aim));
        DrawAudio(state,closest,Time.deltaTime);
        float kick=Mathf.Clamp01(state.Cooldown/state.FireDelay);
        float dip=Mathf.Sin(Mathf.PI*state.Reload/state.ReloadDuration);
        float distance=Vector3.Distance(lastPosition,actor.position);
        lastPosition=actor.position;
        phase+=distance*3.4f;
        movement=Mathf.MoveTowards(movement,distance>.001f?1:0,Time.deltaTime*8);
        float bob=movement*(1-aim);
        var resting=Vector3.Lerp(new(.177f,-.151f,.516f),new(0,-.081f,.568f),aim);
        slash.gameObject.SetActive(state.MeleeTime>0);
        if(state.MeleeTime>0)
        {
            float t=1-state.MeleeTime/.52f;
            float sweep=Mathf.SmoothStep(0,1,Mathf.Min(1,t*1.65f));
            float rise=Mathf.Sin(Mathf.PI*Mathf.Pow(t,.65f));
            slash.localPosition=new(.21f-.35f*sweep,-.32f+.224f*rise,.18f+.13f*rise);
            slash.localRotation=Quaternion.Euler(48,58,18+72*sweep);
            resting.y-=.53f*rise;
        }
        PoseViewModel(state,aim,kick,dip,bob,resting,Time.deltaTime);

        MuzzleWorld=flash.transform.position;
        if(fired) FxShot(MuzzleWorld,state.Ammo<=1 && state.Reserve>0);
        DrawFlames(Time.time);
    }
}
