using UnityEngine;

// WS-8 T8.1: code-synthesised sound bank. Every clip is generated once, offline, at
// 44.1 kHz mono in the constructor — no recorded samples, no audio assets on disk.
// The synthesis is deterministic (System.Random with fixed seeds) and the whole bank
// is built in a few tens of milliseconds (logged as "OPLOO audio ms=...").
//
// Recipes: gunshot = 2 ms bright noise transient + band-passed noise body sweeping
// down + falling low sine thump + low-passed tail with a 66 ms slap-back; zombie
// voice = saw/noise pulse train through three drifting formants with pitch contour,
// rasp and hiss (4 variants); footsteps on wood / paving / grass / gravel; reload
// foley (mag out, mag in, bolt rack); bullet impacts; meaty hit and headshot crack;
// drop chime; wind bed loop and distant crow / dog / church bell one-shots.
//
// Inner loops are written for startup cost: filter coefficients update per 32-sample
// block, envelopes decay by a multiply per sample, and saturation is a rational
// soft-clip rather than Tanh.
public sealed class SoundBank
{
    public const int Rate=44100;

    // Gun classes. The catalogue order is frozen (Gear.cs): op12, spark, cinder,
    // vespers, eclipse, k12, wolf, duin, brak, peel, donder, reiger.
    public enum GunClass { Pistol, Smg, Shotgun, Rifle, Lmg, Heavy, Sniper }
    public enum Surface { Wood, Paving, Grass, Gravel }

    static readonly GunClass[] Roster =
    {
        GunClass.Pistol, GunClass.Smg, GunClass.Shotgun, GunClass.Rifle,
        GunClass.Lmg, GunClass.Pistol, GunClass.Heavy, GunClass.Smg,
        GunClass.Rifle, GunClass.Rifle, GunClass.Shotgun, GunClass.Sniper
    };

    public readonly AudioClip[] Guns=new AudioClip[Roster.Length];
    public readonly AudioClip[] Voices=new AudioClip[4];
    public readonly AudioClip[] Steps=new AudioClip[4];
    public readonly AudioClip MagOut,MagIn,Bolt,ImpactStone,ImpactSoft,HitFlesh,Headshot,Heartbeat,Chime;
    public readonly AudioClip Wind,Crow,Dog,Bell;
    public readonly double SynthMs;
    public const int ClipCount=12+4+4+9+4;

    // Class assigned to catalogue index i (the table above follows the frozen order;
    // InitAudio logs how many catalogue entries still agree with it).
    public static GunClass RosterClass(int index)=>Roster[Mathf.Clamp(index,0,Roster.Length-1)];

    public SoundBank()
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<Guns.Length;i++)
            Guns[i]=Make("Shot "+i,GunSound(new System.Random(8100+i*37),Tone(Roster[i],i)));
        for(int i=0;i<Voices.Length;i++)
            Voices[i]=Make("Voice "+i,ZombieVoice(new System.Random(4200+i*53),i));
        for(int s=0;s<Steps.Length;s++)
            Steps[s]=Make("Step "+s,StepSound(new System.Random(700+s*11),(Surface)s));
        MagOut=Make("Mag out",MagOutClip(new System.Random(31)));
        MagIn=Make("Mag in",MagInClip(new System.Random(47)));
        Bolt=Make("Bolt",BoltClip(new System.Random(59)));
        ImpactStone=Make("Impact stone",ImpactStoneClip(new System.Random(71)));
        ImpactSoft=Make("Impact soft",ImpactSoftClip(new System.Random(83)));
        HitFlesh=Make("Meat hit",FleshClip(new System.Random(97)));
        Headshot=Make("Head crack",CrackClip(new System.Random(103)));
        Heartbeat=Make("Heartbeat",HeartClip(new System.Random(113)));
        Chime=Make("Pickup chime",ChimeClip(new System.Random(127)));
        Wind=Make("Wind bed",WindClip(new System.Random(139)));
        Crow=Make("Crow",CrowClip(new System.Random(151)));
        Dog=Make("Dog",DogClip(new System.Random(163)));
        Bell=Make("Church bell",BellClip(new System.Random(179)));
        clock.Stop();
        SynthMs=clock.Elapsed.TotalMilliseconds;
        Debug.Log($"OPLOO audio ms={SynthMs:0.0} clips={ClipCount} rate={Rate}");
    }

    // ------------------------------------------------------------------ shared DSP

    // Per-sample multiplier for an exponential decay with time constant `seconds`.
    static float Decay(float seconds)=>Mathf.Exp(-1f/(seconds*Rate));

    // One-pole low-pass; a = 1-exp(-2*pi*fc/fs).
    static float OnePole(ref float state,float x,float a)
    {
        state+=(x-state)*a;
        return state;
    }

    // Band-pass prewarp for the TPT state-variable filter.
    static float G(float hz)=>Mathf.Tan(Mathf.PI*Mathf.Clamp(hz,20f,19000f)/Rate);

    // TPT state-variable filter (Zavalishin): band-pass output, k = 1/Q, g = G(fc).
    // Coefficients are set per block; the per-sample path has no divisions.
    struct Svf
    {
        float ic1,ic2,a1,a2,a3,k;
        public void Set(float g,float q)
        {
            k=q;
            a1=1f/(1f+g*(g+q));
            a2=g*a1;
            a3=g*a2;
        }
        public float Band(float x,out float low,out float high)
        {
            float v3=x-ic2;
            float v1=a1*ic1+a2*v3;
            float v2=ic2+a2*ic1+a3*v3;
            ic1=2f*v1-ic1;
            ic2=2f*v2-ic2;
            low=v2;
            high=x-k*v1-v2;
            return v1;
        }
        public float Band(float x)=>Band(x,out _,out _);
    }

    static float Thump(float t,float hz,float decay)=>Mathf.Sin(2f*Mathf.PI*hz*t)*Mathf.Exp(-t/decay);

    // Rational tanh: saturates at +-1, no Math.Exp/Tanh in the inner loops.
    static float Clip(float x)
    {
        if(x>3f) return 1f;
        if(x<-3f) return -1f;
        float x2=x*x;
        return x*(27f+x2)/(27f+9f*x2);
    }

    // Peak-normalise to .92, fade the last 2 ms, upload as a 44.1 kHz mono clip.
    static AudioClip Make(string name,float[] data)
    {
        float peak=0f;
        for(int i=0;i<data.Length;i++)
        {
            if(float.IsNaN(data[i]) || float.IsInfinity(data[i])) data[i]=0f;
            float a=data[i]<0?-data[i]:data[i];
            if(a>peak) peak=a;
        }
        if(peak>1e-4f)
        {
            float gain=.92f/peak;
            for(int i=0;i<data.Length;i++) data[i]*=gain;
        }
        int fade=Mathf.Min(data.Length,88);
        for(int i=0;i<fade;i++) data[data.Length-1-i]*=i/(float)fade;
        var clip=AudioClip.Create(name,data.Length,1,Rate,false);
        if(!clip.SetData(data,0)) Debug.LogWarning("OPLOO audio SetData failed for "+name);
        return clip;
    }

    // ------------------------------------------------------------------ gunshots

    struct GunShape
    {
        public float ThumpHz,ThumpDecay,BodyHigh,BodyLow,BodyDecay,TailDecay,Length,Drive,ThumpGain,TailGain;
        public GunShape(float thumpHz,float thumpDecay,float bodyHigh,float bodyLow,float bodyDecay,float tailDecay,
            float length,float drive,float thumpGain,float tailGain)
        {
            ThumpHz=thumpHz;ThumpDecay=thumpDecay;BodyHigh=bodyHigh;BodyLow=bodyLow;BodyDecay=bodyDecay;
            TailDecay=tailDecay;Length=length;Drive=drive;ThumpGain=thumpGain;TailGain=tailGain;
        }
    }

    static GunShape Shape(GunClass kind)=>kind switch
    {
        GunClass.Pistol  => new GunShape(95,.050f,2200,450,.045f,.22f,.55f,1.8f,1.5f,.55f),
        GunClass.Smg     => new GunShape(112,.032f,2600,650,.030f,.16f,.42f,1.5f,1.1f,.45f),
        GunClass.Shotgun => new GunShape(56,.090f,1100,190,.110f,.46f,1.05f,2.6f,2.2f,.80f),
        GunClass.Rifle   => new GunShape(82,.060f,2000,420,.060f,.30f,.72f,2.0f,1.7f,.60f),
        GunClass.Lmg     => new GunShape(70,.070f,1700,340,.075f,.36f,.82f,2.1f,1.9f,.65f),
        GunClass.Heavy   => new GunShape(66,.075f,1500,280,.085f,.40f,.85f,2.4f,2.0f,.70f),
        _                => new GunShape(46,.110f,1500,160,.140f,.62f,1.50f,2.8f,2.6f,.90f),
    };

    // Per-gun detune (-6 %..+6 %) so two guns of one class do not sound identical.
    static GunShape Tone(GunClass kind,int index)
    {
        var s=Shape(kind);
        float det=1f+.02f*((index*5)%7-3);
        s.ThumpHz*=det;
        s.BodyHigh*=det;
        s.BodyLow*=det;
        return s;
    }

    static float[] GunSound(System.Random rng,GunShape s)
    {
        int n=(int)(Rate*s.Length);
        var d=new float[n];
        var body=new Svf();
        body.Set(G(s.BodyHigh),.8f);
        var tail=new Svf();
        tail.Set(G(950f),1.7f);
        var echo=new float[(int)(.066f*Rate)];   // 66 ms slap-back of the body
        int at=0;
        float phase=0,lp=0;
        float crackEnv=1f,crackStep=Decay(.0011f);
        float bodyEnv=0f,bodyStep=Decay(s.BodyDecay);
        float thumpEnv=1f,thumpStep=Decay(s.ThumpDecay),pitchEnv=1f,pitchStep=Decay(.018f);
        float tailEnv=0f,tailStep=Decay(s.TailDecay);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                float u=Mathf.Clamp01(t/.16f);
                body.Set(G(Mathf.Lerp(s.BodyHigh,s.BodyLow,u*u)),.8f);
            }
            float noise=(float)rng.NextDouble()*2-1;
            // 2 ms bright crack: differentiated white noise.
            float low=OnePole(ref lp,noise,.55f);
            float crack=(noise-low)*crackEnv*1.35f;
            crackEnv*=crackStep;
            // Body: white noise through a band-pass sweeping down, 1.5 ms attack.
            float band=body.Band(noise);
            bodyEnv=t<.0015f?t/.0015f:bodyEnv*bodyStep;
            // Thump: falling low sine under the body.
            phase+=2f*Mathf.PI*s.ThumpHz*(1f+.9f*pitchEnv)/Rate;
            pitchEnv*=pitchStep;
            float thump=Mathf.Sin(phase)*thumpEnv;
            thumpEnv*=thumpStep;
            // Tail: low-passed air plus the body echoed back off the street.
            float back=echo[at];
            echo[at]=band;
            if(++at==echo.Length) at=0;
            tailEnv=t<.012f?t/.012f:tailEnv*tailStep;
            float air=tail.Band(noise)*tailEnv;
            float x=crack+band*bodyEnv*1.15f+thump*s.ThumpGain+air*s.TailGain+back*tailEnv*.4f;
            d[i]=Clip(x*s.Drive);
        }
        return d;
    }

    // ------------------------------------------------------------------ zombie voices

    static float[] ZombieVoice(System.Random rng,int variant)
    {
        float length=new[]{.95f,1.18f,.85f,1.35f}[variant&3];
        float f0=new[]{96f,80f,112f,70f}[variant&3], f1=new[]{122f,104f,142f,92f}[variant&3];
        float fBase=new[]{640f,540f,720f,480f}[variant&3];
        int n=(int)(Rate*length);
        var d=new float[n];
        var form1=new Svf();
        var form2=new Svf();
        var form3=new Svf();
        var hiss=new Svf();
        form1.Set(G(fBase),.55f);
        form2.Set(G(fBase*2.05f),.9f);
        form3.Set(G(fBase*4.1f),1.4f);
        hiss.Set(G(2300f),1.2f);
        float phase=0,jitter=0,pitch=0;
        float rasp=5.2f+variant*.6f;      // syllable gate rate
        float wobble=1.5f+variant*.27f;
        float vSeed=variant*1.7f;
        float attack=0,release=0,gate=0,breath=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                // Slow contours are evaluated once per 32-sample block (sub-ms resolution).
                float u=t/length;
                float open=Mathf.Sin(Mathf.PI*u);
                float fA=fBase*(.82f+.36f*open);
                form1.Set(G(fA),.55f);
                form2.Set(G(fA*2.05f),.9f);
                form3.Set(G(fA*4.1f),1.4f);
                pitch=Mathf.Lerp(f0,f1,Mathf.SmoothStep(0,1,u))+Mathf.Sin(u*11f+vSeed)*f0*.06f;
                attack=Mathf.Clamp01(t/.06f);
                release=Mathf.Clamp01((length-t)/.14f);
                gate=.62f+.38f*Mathf.Sin(2f*Mathf.PI*rasp*t+variant*2.1f);
                breath=.72f+.28f*Mathf.Sin(2f*Mathf.PI*wobble*t+1.1f);
            }
            jitter=Mathf.Clamp(OnePole(ref jitter,(float)rng.NextDouble()*2-1,.045f)*5f,-.3f,.3f);
            phase+=pitch*(1f+jitter)/Rate;
            phase-=Mathf.Floor(phase);
            float saw=phase*2f-1f;
            float noise=(float)rng.NextDouble()*2-1;
            float source=saw*.8f+noise*.3f;
            float v1=form1.Band(source);
            float v2=form2.Band(source);
            float v3=form3.Band(source);
            float air=hiss.Band(noise)*Mathf.Abs(saw);
            float env=attack*release*gate*breath;
            d[i]=Clip((v1+v2*.55f+v3*.26f+air*.4f)*1.8f*env);
        }
        return d;
    }

    // ------------------------------------------------------------------ footsteps

    static float[] StepSound(System.Random rng,Surface surface)
    {
        float length=surface==Surface.Grass?.27f:surface==Surface.Gravel?.29f:surface==Surface.Wood?.22f:.20f;
        int n=(int)(Rate*length);
        var d=new float[n];
        var body=new Svf();
        float lp=0;
        float[] grains={0f,.017f,.034f,.052f,.071f};
        switch(surface)
        {
            case Surface.Wood: body.Set(G(430f),1.1f); break;
            case Surface.Paving: body.Set(G(1750f),.9f); break;
            case Surface.Gravel: body.Set(G(2700f),1.15f); break;
        }
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float x;
            if(surface==Surface.Grass)
            {
                // Soft swoosh: low-passed noise, slow attack, no click.
                float soft=OnePole(ref lp,noise,.16f);
                x=soft*Mathf.Min(1f,t/.014f)*Mathf.Exp(-t/.07f)*2.4f+noise*Mathf.Exp(-t/.012f)*.12f;
            }
            else if(surface==Surface.Gravel)
            {
                // Crunch: five short grain bursts over a light thud.
                float crunch=0f;
                for(int k=0;k<grains.Length;k++)
                {
                    float dt=t-grains[k];
                    if(dt<0f) continue;
                    crunch+=Mathf.Min(1f,dt/.0012f)*Mathf.Exp(-dt/.009f)*(k==2?1f:.72f);
                }
                float band=body.Band(noise);
                float low=OnePole(ref lp,noise,.15f);
                x=band*crunch*.9f+low*Mathf.Exp(-t/.02f)*.55f+Thump(t,126f,.026f)*.5f;
            }
            else if(surface==Surface.Wood)
            {
                // Hollow board: short band-passed tok plus a knock at 185 Hz.
                float tok=body.Band(noise)*Mathf.Min(1f,t/.002f)*Mathf.Exp(-t/.032f);
                x=tok*1.6f+Thump(t,185f,.03f)*.85f+Thump(t,150f,.045f)*.5f+noise*Mathf.Exp(-t/.0016f)*.3f;
            }
            else
            {
                // Paving: bright tick over a short low tap.
                float tick=body.Band(noise)*Mathf.Min(1f,t/.0012f)*Mathf.Exp(-t/.018f);
                x=tick*1.7f+Thump(t,115f,.03f)*.75f+noise*Mathf.Exp(-t/.0015f)*.35f;
            }
            d[i]=Clip(x*1.3f);
        }
        return d;
    }

    // ------------------------------------------------------------------ reload foley

    static float[] MagOutClip(System.Random rng)
    {
        int n=(int)(Rate*.22f);
        var d=new float[n];
        var slide=new Svf();
        slide.Set(G(1700f),2.2f);
        float lp=0;
        float clickEnv=1f,clickStep=Decay(.0022f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0) slide.Set(G(Mathf.Lerp(1700f,700f,Mathf.Clamp01(t/.09f))),2.2f);
            float noise=(float)rng.NextDouble()*2-1;
            float low=OnePole(ref lp,noise,.5f);
            float click=(noise-low)*clickEnv*1.3f;
            clickEnv*=clickStep;
            float body=slide.Band(noise)*Mathf.Min(1f,t/.01f)*Mathf.Exp(-t/.05f)*1.6f;
            float clack=Thump(t,220f,.028f)*.9f;
            d[i]=Clip((click*1.1f+body+clack)*1.2f);
        }
        return d;
    }

    static float[] MagInClip(System.Random rng)
    {
        int n=(int)(Rate*.24f);
        var d=new float[n];
        var body=new Svf();
        body.Set(G(880f),1f);
        float lp=0;
        float clickEnv=1f,clickStep=Decay(.0018f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float low=OnePole(ref lp,noise,.55f);
            float click=(noise-low)*clickEnv*1.2f;
            clickEnv*=clickStep;
            float seat=body.Band(noise)*Mathf.Min(1f,t/.002f)*Mathf.Exp(-t/.02f)*1.7f;
            float clunk=Thump(t,150f,.05f)*1.5f;
            d[i]=Clip((click+seat+clunk)*1.3f);
        }
        return d;
    }

    static float[] BoltClip(System.Random rng)
    {
        int n=(int)(Rate*.32f);
        var d=new float[n];
        var metal=new Svf();
        metal.Set(G(1900f),1.4f);
        const float second=.12f;
        float aEnv=1f,aStep=Decay(.006f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0) metal.Set(G(t<second?1900f:2400f),1.4f);
            float noise=(float)rng.NextDouble()*2-1;
            float a=aEnv;
            aEnv*=aStep;
            float b=t>second?Mathf.Exp(-(t-second)/.008f):0f;
            float band=metal.Band(noise);
            float ring=Thump(t,3400f,.02f)*.35f+Thump(t,2600f,.026f)*.25f;
            float thud=t>second?Thump(t-second,210f,.03f)*1.2f:0f;
            d[i]=Clip((noise*a*1.4f+band*(a+b*1.2f)*1.6f+thud+ring*.5f)*1.2f);
        }
        return d;
    }

    // ------------------------------------------------------------------ hits and impacts

    static float[] ImpactStoneClip(System.Random rng)
    {
        int n=(int)(Rate*.22f);
        var d=new float[n];
        var hit=new Svf();
        var dust=new Svf();
        hit.Set(G(1500f),1.2f);
        dust.Set(G(600f),1.4f);
        float lp=0;
        float crackEnv=1f,crackStep=Decay(.0028f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float low=OnePole(ref lp,noise,.55f);
            float crack=(noise-low)*crackEnv*1.5f;
            crackEnv*=crackStep;
            float chip=hit.Band(noise)*Mathf.Min(1f,t/.001f)*Mathf.Exp(-t/.022f)*1.8f;
            float puff=dust.Band(noise)*Mathf.Min(1f,t/.012f)*Mathf.Exp(-t/.07f)*.7f;
            float thud=Thump(t,320f,.02f)*.8f;
            d[i]=Clip((crack+chip+puff+thud)*1.2f);
        }
        return d;
    }

    static float[] ImpactSoftClip(System.Random rng)
    {
        int n=(int)(Rate*.2f);
        var d=new float[n];
        var body=new Svf();
        body.Set(G(680f),1.1f);
        float lp=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float band=body.Band(noise)*Mathf.Min(1f,t/.003f)*Mathf.Exp(-t/.035f)*1.6f;
            float low=OnePole(ref lp,noise,.1f)*Mathf.Min(1f,t/.008f)*Mathf.Exp(-t/.06f)*1.2f;
            float thud=Thump(t,175f,.03f)*.9f;
            d[i]=Clip((band+low+thud)*1.2f);
        }
        return d;
    }

    static float[] FleshClip(System.Random rng)
    {
        int n=(int)(Rate*.24f);
        var d=new float[n];
        var wet=new Svf();
        wet.Set(G(340f),.8f);
        float lp=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float squelch=wet.Band(noise)*Mathf.Min(1f,t/.004f)*Mathf.Exp(-t/.05f)*1.4f;
            float low=OnePole(ref lp,noise,.09f)*Mathf.Min(1f,t/.006f)*Mathf.Exp(-t/.45f)*1.5f;
            float thud=Thump(t,88f*(1f+.5f*Mathf.Exp(-t/.02f)),.075f)*1.5f;
            d[i]=Clip((squelch+low+thud)*1.4f);
        }
        return d;
    }

    static float[] CrackClip(System.Random rng)
    {
        int n=(int)(Rate*.3f);
        var d=new float[n];
        var crack=new Svf();
        var wet=new Svf();
        crack.Set(G(1900f),1.3f);
        wet.Set(G(480f),.8f);
        float lp=0;
        float snapEnv=1f,snapStep=Decay(.002f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float low=OnePole(ref lp,noise,.5f);
            float snap=(noise-low)*snapEnv*1.6f;
            snapEnv*=snapStep;
            float bone=crack.Band(noise)*Mathf.Min(1f,t/.0008f)*Mathf.Exp(-t/.012f)*1.8f;
            float gore=wet.Band(noise)*Mathf.Min(1f,t/.015f)*Mathf.Exp(-t/.07f)*1.1f;
            float thud=Thump(t,110f,.05f)*1.1f;
            d[i]=Clip((snap+bone+gore+thud)*1.3f);
        }
        return d;
    }

    static float[] HeartClip(System.Random rng)
    {
        int n=(int)(Rate*.45f);
        var d=new float[n];
        float rumble=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            rumble=OnePole(ref rumble,noise,.02f);
            float x=Thump(t,58f,.08f)+(t>.18f?.85f*Thump(t-.18f,54f,.07f):0f)+rumble*1.2f*Mathf.Exp(-t/.16f);
            d[i]=Clip(x*1.3f);
        }
        return d;
    }

    // ------------------------------------------------------------------ pickup chime

    // Rising two-note bell (B5 -> E6): the power-up "ding". Each note is three bell
    // partials with multiplicative envelopes.
    static float[] ChimeClip(System.Random rng)
    {
        const float length=1.05f, second=.11f;
        int n=(int)(Rate*length);
        var d=new float[n];
        float[] hz={987.77f,987.77f*2.01f,1318.51f,1318.51f*2.01f};
        float[] amp={1f,.34f,.85f,.29f};
        float[] decay={.42f,.21f,.5f,.25f};
        float[] env=new float[hz.Length];
        float[] step=new float[hz.Length];
        var phase=new float[hz.Length];
        for(int p=0;p<hz.Length;p++){env[p]=1f;step[p]=Decay(decay[p]);}
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float x=0f;
            for(int p=0;p<hz.Length;p++)
            {
                if(p>=2 && t<second) continue;
                phase[p]+=2f*Mathf.PI*hz[p]/Rate;
                float e=p>=2?env[p]*Mathf.Min(1f,(t-second)/.004f):env[p]*Mathf.Min(1f,t/.004f);
                x+=amp[p]*Mathf.Sin(phase[p])*e;
                env[p]*=step[p];
            }
            d[i]=x;
        }
        return d;
    }

    // ------------------------------------------------------------------ ambience

    // 6 s wind bed: low rumble + airy band under slow gusts whose periods divide the
    // loop length; the last 0.5 s is cross-faded into the head so the loop is seamless.
    static float[] WindClip(System.Random rng)
    {
        const float length=6f, fadeSeconds=.5f;
        int n=(int)(Rate*length), fade=(int)(Rate*fadeSeconds), total=n+fade;
        var raw=new float[total];
        var air=new Svf();
        var hiss=new Svf();
        air.Set(G(1150f),.8f);
        hiss.Set(G(3200f),1.1f);
        float rum=0,gust=0;
        for(int i=0;i<total;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                // Gusts: whole cycles of 7 s so the loop point is continuous.
                gust=.55f+.22f*Mathf.Sin(2f*Mathf.PI*t/length)
                    +.14f*Mathf.Sin(2f*Mathf.PI*3f*t/length+1f)
                    +.09f*Mathf.Sin(2f*Mathf.PI*5f*t/length+2.2f);
            }
            float noise=(float)rng.NextDouble()*2-1;
            rum=OnePole(ref rum,noise,.022f);
            float breath=air.Band(noise);
            float hissBand=hiss.Band(noise);
            raw[i]=rum*1.4f*gust+breath*(.25f+.75f*gust)*.75f+hissBand*(.2f+.5f*gust)*.3f;
        }
        var d=new float[n];
        for(int i=0;i<n;i++)
        {
            if(i<fade)
            {
                float u=i/(float)fade;
                d[i]=raw[i]*u+raw[n+i]*(1f-u);
            }
            else d[i]=raw[i];
        }
        return d;
    }

    // Distant crow: two harsh "kaw" calls, saw ~720 Hz falling into a 52 Hz rasp, muffled.
    static float[] CrowClip(System.Random rng)
    {
        int n=(int)(Rate*.78f);
        var d=new float[n];
        var form=new Svf();
        form.Set(G(1350f),2.4f);
        float lp=0;
        float[] start={0f,.33f};
        const float caw=.2f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float x=0f;
            for(int c=0;c<start.Length;c++)
            {
                float u=t-start[c];
                if(u<0f || u>caw) continue;
                float v=u/caw;
                float ph=(720f+c*40f)*u-.5f*250f*u*v*v;
                ph-=Mathf.Floor(ph);
                float saw=ph*2f-1f;
                float band=form.Band(saw*.85f+noise*.25f);
                float rasp=.55f+.45f*Mathf.Sin(2f*Mathf.PI*52f*u+c);
                float env=Mathf.Min(1f,u/.012f)*Mathf.SmoothStep(0,1,Mathf.Clamp01((caw-u)/.05f));
                x+=band*env*rasp*(c==0?1f:.85f);
            }
            float soft=OnePole(ref lp,x,.35f);
            d[i]=Clip(soft*2.2f);
        }
        return d;
    }

    // Distant dog: three short falling barks through a 720 Hz band, muffled.
    static float[] DogClip(System.Random rng)
    {
        int n=(int)(Rate*.95f);
        var d=new float[n];
        var form=new Svf();
        form.Set(G(720f),1.1f);
        float lp=0;
        float[] start={0f,.27f,.5f};
        const float bark=.15f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rng.NextDouble()*2-1;
            float x=0f;
            for(int b=0;b<start.Length;b++)
            {
                float u=t-start[b];
                if(u<0f || u>bark) continue;
                float v=u/bark;
                float ph=(240f-b*8f)*u-.5f*120f*u*v;
                ph-=Mathf.Floor(ph);
                float saw=ph*2f-1f;
                float body=form.Band(saw*.7f+noise*.55f);
                float env=Mathf.Min(1f,u/.008f)*Mathf.Exp(-u/.055f)*Mathf.SmoothStep(0,1,Mathf.Clamp01((bark-u)/.02f));
                x+=body*env*(b==2?.8f:1f);
            }
            float soft=OnePole(ref lp,x,.28f);
            d[i]=Clip(soft*2.4f);
        }
        return d;
    }

    // Tower bell: four classic partials (hum, prime, tierce, nominal) on G3 with slow
    // beating and a clapper strike, muffled for distance.
    static float[] BellClip(System.Random rng)
    {
        const float length=3.2f;
        int n=(int)(Rate*length);
        var d=new float[n];
        float[] ratio={.5f,1f,1.2f,2f};
        float[] amp={.62f,1f,.42f,.38f};
        float[] decay={.55f,.85f,1.35f,2.1f};
        float[] beatRate={.71f,.93f,1.17f,1.71f};
        float[] beat=new float[ratio.Length];
        float[] env=new float[ratio.Length];
        float[] step=new float[ratio.Length];
        var phase=new float[ratio.Length];
        const float baseHz=196f;
        for(int p=0;p<ratio.Length;p++){env[p]=1f;step[p]=Decay(decay[p]);}
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&63)==0)
                for(int p=0;p<ratio.Length;p++) beat[p]=1f+.12f*Mathf.Sin(2f*Mathf.PI*beatRate[p]*t);
            float x=0f;
            for(int p=0;p<ratio.Length;p++)
            {
                phase[p]+=2f*Mathf.PI*baseHz*ratio[p]/Rate;
                x+=amp[p]*Mathf.Sin(phase[p])*beat[p]*env[p];
                env[p]*=step[p];
            }
            float strike=(float)rng.NextDouble()*2f-1f;
            x+=strike*Mathf.Exp(-t/.012f)*1.2f;
            float gate=Mathf.Min(1f,t/.006f)*Mathf.SmoothStep(0,1,Mathf.Clamp01((length-t)/.5f));
            d[i]=Clip(x*.7f*gate);
        }
        return d;
    }
}
