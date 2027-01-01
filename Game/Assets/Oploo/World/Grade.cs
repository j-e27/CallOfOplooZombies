using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// One coherent grade per time of day (ACES, split-tone, bloom, vignette, grain) plus the
// shadow pool that lets the few lamps nearest the player throw soft shadows.
internal sealed class Grade
{
    readonly Volume volume;
    readonly Tonemapping tone;
    readonly ColorAdjustments adjust;
    readonly ShadowsMidtonesHighlights split;
    readonly Bloom bloom;
    readonly Vignette vignette;
    readonly FilmGrain grain;
    readonly ChromaticAberration chroma;
    readonly LensDistortion lens;
    readonly SurfaceCacheGIVolumeOverride bounce;
    readonly ScreenSpaceReflectionVolumeSettings mirror;
    readonly ScreenSpaceAmbientOcclusionVolumeOverride corners;
    GraphicsLevel level;
    float glow=1;
    float dusk;
    // 0 = normal grade, 1 = sparrow round: a red ember filter, hotter bloom, a blood-red
    // vignette and heavier grain. Driven by VillageWalk.LateUpdate from watch.SparrowRound.
    float sparrow,lastSparrow=-1f;
    float hurtPulse,lastHurt;
    // How close to going down, 0 to 1: the colours drain away.
    float danger;
    float timer;
    Light[] lamps;
    // Two nearest lamps keep the soft-shadow look while halving the additional-light
    // shadow atlas slices (6 cube faces per shadowed point light).
    const int PoolSize=2;
    readonly Light[] active=new Light[PoolSize];
    readonly Light[] best=new Light[PoolSize];
    readonly float[] bestSq=new float[PoolSize];

    public Grade(Transform owner)
    {
        var go=new GameObject("Oploo grade");
        go.transform.SetParent(owner,false);
        volume=go.AddComponent<Volume>();
        volume.isGlobal=true;
        volume.priority=5;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile=profile;
        tone=profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        adjust=profile.Add<ColorAdjustments>(true);
        adjust.postExposure.Override(0);
        adjust.contrast.Override(12);
        adjust.saturation.Override(-8);
        split=profile.Add<ShadowsMidtonesHighlights>(true);
        bloom=profile.Add<Bloom>(true);
        // Bloom is kept low and above 1.0: the muzzle-flash cards and lamp bulbs are far brighter
        // than the scene and the old .35 @ 1.0 night setting blew the flash into a solid white star.
        // The clamp keeps the flash in check, so the lamps can have a soft halo at night.
        bloom.clamp.Override(3.2f);
        bloom.highQualityFiltering.Override(false);
        bloom.maxIterations.Override(5);
        vignette=profile.Add<Vignette>(true);
        grain=profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin2);
        grain.response.Override(.8f);
        chroma=profile.Add<ChromaticAberration>(true);
        lens=profile.Add<LensDistortion>(true);
        lens.scale.Override(1f);
        bounce=profile.Add<SurfaceCacheGIVolumeOverride>(true);
        // Shade in corners, at half the resolution. Every value counts here: the defaults are another, slower method.
        corners=profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
        corners.mode=ScreenSpaceAmbientOcclusionMode.SSAO;
        corners.quality=ScreenSpaceAmbientOcclusionQuality.Custom;
        corners.method=ScreenSpaceAmbientOcclusionNoiseMethod.BlueNoise;
        corners.sampleCount=ScreenSpaceAmbientOcclusionSampleCount.Medium;
        corners.normalQuality=ScreenSpaceAmbientOcclusionNormalQuality.Medium;
        corners.radius=.3f;
        corners.directLightingStrength=.25f;
        corners.downsample=true;
        mirror=profile.Add<ScreenSpaceReflectionVolumeSettings>(true);
        // Only what is really smooth, such as wet paving and glass, is worth following a ray for.
        mirror.minimumSmoothness.Override(.3f);
        mirror.smoothnessFadeStart.Override(.4f);
        // Bricks blur what they mirror, so a quarter of the lines is enough.
        mirror.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Quarter);
        mirror.maxRaySteps.Override(40);
        mirror.roughnessFilter.Override(ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.BoxBlur);
        Level();
        Apply(0);
    }

    // Bounced light and reflections follow the quality level.
    void Level()
    {
        level=GraphicsLevel.Current;
        // An effect that is not active falls back on the profile of the project, which has bloom. So it stays, at zero.
        glow=level.Bloom?1:0;
        bloom.intensity.Override(0);
        bloom.downscale.Override(level==GraphicsLevel.All[^1]?BloomDownscaleMode.Half:BloomDownscaleMode.Quarter);
        grain.active=level.Bloom;
        // Mirrors need the direction of every surface beforehand, which means drawing the scene once more. Without
        // them the shade can wait for the finished picture. It then also covers sunlit spots, so it is lighter.
        bool late=GraphicsLevel.Drawn==1;
        corners.afterOpaque=late;
        corners.depthSource=late?ScreenSpaceAmbientOcclusionDepthSource.Depth:ScreenSpaceAmbientOcclusionDepthSource.DepthNormals;
        corners.blurQuality=late?ScreenSpaceAmbientOcclusionBlurQuality.Medium:ScreenSpaceAmbientOcclusionBlurQuality.High;
        corners.intensity=late?.3f:.4f;
        corners.falloffDistance=late?50:100;
        bounce.enabled.Override(GraphicsLevel.Bounces);
        bounce.lightTransportRenderingLayerMask.Override(GraphicsLevel.Bouncer);
        if(GraphicsLevel.Rays>0) bounce.ApplyPreset((SurfaceCacheGIVolumeOverride.PresetQuality)(GraphicsLevel.Rays-1));
        // Without this everything far away would lie in the dark.
        bounce.volumeDistanceFallback.Override(true);
        mirror.mode.Override(GraphicsLevel.Traced?ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly:ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
    }

    // Called whenever the time-of-day blend changes (ApplyLight). dawn/dusk are the same curve.
    public void Apply(float value,bool stays=true)
    {
        dusk=Mathf.Clamp01(value);
        // Changing the renderer costs a frame or two, so not for the short day between two rounds.
        if(GraphicsLevel.Dampen(dusk>.04f || !stays)) Level();
        Push();
    }

    // Writes every graded parameter: the accepted day/night base, shifted toward the
    // sparrow-round look by the smoothed sparrow blend.
    void Push()
    {
        float d=dusk,h=Mathf.SmoothStep(0f,1f,sparrow);
        // Day: a red sunset with golden highlights and neutral shadows. Night: teal shadows, amber highlights.
        var filter=Color.Lerp(new Color(1f,.985f,.955f),new Color(1f,.98f,.95f),d);
        var shadows=Vector4.Lerp(new Vector4(1f,.98f,1.02f,0),new Vector4(.97f,.99f,1.02f,0),d);
        var midtones=Vector4.Lerp(new Vector4(1f,1f,1f,0),new Vector4(1f,.995f,.99f,0),d);
        var highlights=Vector4.Lerp(new Vector4(1.06f,1.01f,.94f,0),new Vector4(1.07f,1.01f,.92f,0),d);
        adjust.postExposure.Override(Mathf.Lerp(.42f,.86f,d)+.10f*h);
        adjust.contrast.Override(Mathf.Lerp(7f,9f,d)+2f*h+7f*danger);
        adjust.saturation.Override(Mathf.Lerp(Mathf.Lerp(-4f,-17f,d)+4f*h,-62f,danger));
        adjust.colorFilter.Override(Color.Lerp(filter,new Color(1.08f,.87f,.79f),h));
        split.shadows.Override(Vector4.Lerp(shadows,new Vector4(1.08f,.84f,.78f,0),h));
        split.midtones.Override(Vector4.Lerp(midtones,new Vector4(1.06f,.92f,.88f,0),h));
        split.highlights.Override(Vector4.Lerp(highlights,new Vector4(1.16f,.97f,.80f,0),h));
        bloom.intensity.Override((Mathf.Lerp(.06f,.27f,d)+.05f*h)*glow);
        bloom.threshold.Override(Mathf.Lerp(1.22f,.96f,d)-.04f*h);
        bloom.scatter.Override(Mathf.Lerp(.58f,.66f,d));
        vignette.intensity.Override(Mathf.Lerp(Mathf.Lerp(.10f,.19f,d),.30f,h));
        vignette.smoothness.Override(Mathf.Lerp(Mathf.Lerp(.34f,.44f,d),.52f,h));
        vignette.color.Override(Color.Lerp(new Color(0f,0f,0f,1f),new Color(.45f,.07f,.03f,1f),h));
        grain.intensity.Override(Mathf.Lerp(.045f,.073f,d)+.012f*h);
        lastSparrow=h;
    }

    // Every frame: hurt + sparrow-round grade, and the rotating lamp shadow pool.
    public void Tick(Transform view,float hurt,float dt,float sparrowRound=0f,float near=0f)
    {
        if(level!=GraphicsLevel.Current){Level();Push();}
        sparrow=Mathf.Clamp01(sparrowRound);
        bool fading=Mathf.Abs(near-danger)>.004f || near!=danger && (near==0 || near==1);
        if(fading) danger=near;
        if(fading || Mathf.Abs(sparrow-lastSparrow)>.0005f) Push();
        if(hurt>lastHurt) hurtPulse=1;
        lastHurt=hurt;
        hurtPulse=Mathf.MoveTowards(hurtPulse,0,dt*2.6f);
        chroma.intensity.Override(.28f*hurtPulse);
        lens.intensity.Override(-.095f*hurtPulse);

        if(level.Lamps==0 && active[0]==null && active[1]==null) return;
        timer-=dt;
        if(timer>0) return;
        timer=.25f;
        if(lamps==null)
        {
            var all=Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            var list=new List<Light>(all.Length);
            foreach(var l in all)
            {
                if(l.type!=LightType.Point && l.type!=LightType.Spot) continue;
                // The bus lamp hangs over a roof that it has to shine through.
                if(Fleeting(l) || l.name=="Bus light") continue;
                list.Add(l);
            }
            lamps=list.ToArray();
        }
        // Pick the two nearest lit lamps. Reset everyone else first so no stale shadow maps remain.
        System.Array.Clear(best,0,best.Length);
        for(int i=0;i<PoolSize;i++) bestSq[i]=float.MaxValue;
        var from=view.position;
        foreach(var l in lamps)
        {
            if(l==null || !l.isActiveAndEnabled || l.intensity<.15f) continue;
            float distanceSq=(l.transform.position-from).sqrMagnitude;
            float radiusSq=l.range*l.range;
            // Shadows from further away are too faint to see and cost a picture of the scene for each side of the lamp.
            if(distanceSq>radiusSq*2.25f) continue;
            // Relative distance favours lamps that cover the view. Keep the
            // incumbent through small changes near the middle of a doorway.
            float sq=distanceSq/Mathf.Max(1,radiusSq);
            if(System.Array.IndexOf(active,l)>=0) sq*=.82f;
            if(sq>=bestSq[PoolSize-1]) continue;
            int at=PoolSize-1;
            while(at>0 && sq<bestSq[at-1]){bestSq[at]=bestSq[at-1];best[at]=best[at-1];at--;}
            bestSq[at]=sq;best[at]=l;
        }
        // Lower quality levels let fewer lamps throw shadows, or none.
        for(int i=GraphicsLevel.Current.Lamps;i<PoolSize;i++) best[i]=null;
        for(int i=0;i<PoolSize;i++)
        {
            if(active[i]!=null && System.Array.IndexOf(best,active[i])<0) SetShadow(active[i],false);
            if(best[i]!=null && System.Array.IndexOf(active,best[i])<0) SetShadow(best[i],true);
        }
        System.Array.Copy(best,active,PoolSize);
    }

    // Short gun and pickup pulses should never displace a room shadow, nor light the walls by way of others.
    internal static bool Fleeting(Light l)=>l.name=="Muzzle light" || l.name=="Hand light" || l.name=="Display light" ||
        l.name=="Sparrow light" || l.name.StartsWith("Fx light ") || l.name.StartsWith("Drop light ");

    static void SetShadow(Light l,bool on)
    {
        l.shadows=on?LightShadows.Soft:LightShadows.None;
        if(on)
        {
            l.shadowStrength=.68f;
            l.shadowBias=.05f;
            l.shadowNormalBias=.4f;
            l.shadowNearPlane=.2f;
        }
    }
}
