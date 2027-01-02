using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Built-in presets. PlayerOptions applies overrides to a copy for Custom.
internal sealed class GraphicsLevel
{
    internal string Name;
    // Share of the screen resolution, samples per pixel for smooth edges, and detail of far objects.
    internal float Scale=1,Detail=2;
    internal int Samples=2;
    // Also smooths the jagged steps inside pictures: thin branches, wires and glints (SMAA).
    internal bool Smooth;
    // The most lines the scene is drawn in, however large the screen. Text stays sharp.
    internal int Lines=int.MaxValue;
    // How far one can see, as a share of the usual fog, and metres within which zombies have full detail.
    internal float Sight=1,Crowd=13;
    // Place in the renderer list of PC_RPAsset: ambient occlusion and mirrors, ambient occlusion, or none.
    // How the ambient occlusion is made is in Grade, because Unity ignores the values in those files.
    // Switching the effect off in one renderer does not work: the build leaves out the shaders for that.
    internal int Renderer;
    // How many points of the shadow map decide how dark one point gets.
    internal SoftShadowQuality Edges=SoftShadowQuality.High;
    // Sunlight that bounces off streets and walls into the shade, worked out beforehand. See Bounce.
    internal bool Bounce;
    // Wet ground, water and glass mirror what stands around them, not only the sky.
    internal bool Reflections,ScreenReflections=true,FSR;
    internal int TargetFPS,MinimumLines=540,SunSteps=7;
    internal AntialiasingQuality Smoothing=AntialiasingQuality.High;
    internal GraphicsLevel Copy()=> (GraphicsLevel)MemberwiseClone();
    // Sun shadows: metres, cascades and map size. Lamps: how many near the player throw shadows.
    internal float Shadows=56;
    internal int Cascades=3,ShadowMap=2048,Lamps=2;
    // Metres of grass blades around the player, more than Lawn.Close, or none at all.
    internal float Grass=22;
    // Share of the smoke, sparks and drops that can be in the air at once.
    internal float Particles=1;
    // Dead villagers that stay on the ground, for this many seconds.
    internal int Bodies=16;
    internal float Rest=20;
    // Of those, how many remain at the side of the street until the next round. With them, blood and
    // bullet holes stay as well.
    internal int Remains=6;
    // House fires with real flames, nearest first. Others only glow. Every ray through a flame costs a lot.
    internal int Fires=10;
    internal bool Bloom=true,Mirrors=true;
    // Paints solid things with OplooPlain instead of URP's Lit, and leaves out the mist and the
    // copy of the screen that water looks through. By far the largest saving without a graphics card.
    internal bool Plain;
    // Light that hangs in the air, and the specks of dust in it.
    internal bool Beams=true,Dust=true;
    // Depth in the joints of brick, paving and roof tiles.
    internal bool Relief=true;
    // Textures at half size, and sharp textures at a slant.
    internal bool SmallTextures;
    internal AnisotropicFiltering Slant=AnisotropicFiltering.ForceEnable;

    internal static readonly GraphicsLevel[] All=
    {
        // For laptops without a graphics card of their own.
        new(){Name="Very low",Scale=.75f,Lines=720,TargetFPS=60,MinimumLines=400,Detail=.7f,Sight=.6f,Crowd=4,Samples=1,Renderer=2,Shadows=0,Cascades=2,ShadowMap=1024,Lamps=0,Grass=0,Particles=.35f,Bodies=4,Rest=4,Remains=0,Fires=0,
            Bloom=false,Mirrors=false,Plain=true,Beams=false,Dust=false,Relief=false,SmallTextures=true,Slant=AnisotropicFiltering.Disable},
        new(){Name="Low",Scale=.8f,TargetFPS=60,Detail=1.15f,Crowd=8,Relief=false,Samples=1,Renderer=2,Shadows=24,Edges=SoftShadowQuality.Low,Cascades=1,ShadowMap=1024,Lamps=0,Grass=0,Particles=.6f,Bodies=6,Rest=8,Remains=0,Fires=2,
            Bloom=false,Mirrors=false,Beams=false,Dust=false,Slant=AnisotropicFiltering.Enable},
        new(){Name="Medium",Scale=.8f,FSR=true,TargetFPS=60,MinimumLines=648,Detail=1.5f,Renderer=1,Crowd=10,SunSteps=4,Shadows=34,Edges=SoftShadowQuality.Medium,Cascades=2,Lamps=1,Grass=10,Bodies=10,Rest=14,Remains=2,Fires=4,Slant=AnisotropicFiltering.Enable},
        new(){Name="High",Scale=.85f,FSR=true,TargetFPS=60,MinimumLines=720,Detail=1.75f,Renderer=1,SunSteps=6,Smoothing=AntialiasingQuality.Medium,Shadows=42,Edges=SoftShadowQuality.Medium,Cascades=2,Lamps=1,Grass=16,Smooth=true,Reflections=true,Bounce=true,ScreenReflections=false,Bodies=14,Remains=4,Fires=7},
        // Everything on. Most values are those in PC_RPAsset and QualitySettings. A tenth fewer lines, made sharp again.
        new(){Name="Ultra",Scale=.9f,FSR=true,Smooth=true,Reflections=true,Bounce=true}
    };
    internal static int Highest=>All.Length-1;
    internal static GraphicsLevel Current{get;private set;}=All[^1];
    static Camera seen;
    // Windows draws with the processor: there is no graphics card at all, or no driver for it.
    internal static readonly bool Software=SystemInfo.graphicsDeviceName.Contains("Basic Render") || SystemInfo.graphicsDeviceName.Contains("Basic Display");
    internal static bool Bounces=>Current.Bounce && Current.Shadows>0 && !Without("light");

    // Tests skip the player's options and run at the highest level, unless -oplooQuality 1 to 5 is given.
    internal static int Asked
    {
        get
        {
            var args=System.Environment.GetCommandLineArgs();
            int at=System.Array.IndexOf(args,"-oplooQuality");
            if(at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int level)) return Mathf.Clamp(level-1,0,Highest);
            // Pictures have to be comparable, whatever the player chose on this computer.
            return System.Array.IndexOf(args,"-oplooRuins")>=0 || System.Array.IndexOf(args,"-oplooGlass")>=0 || System.Array.IndexOf(args,"-oplooMap")>=0?Highest:-1;
        }
    }

    // Finds which effect causes a problem: -oplooWithout light,mirrors leaves those out of any level.
    // The names are light, mirrors, probes, smooth, samples and small (colours worked out per pixel of the window).
    static string[] without;
    internal static bool Without(string effect)
    {
        if(without==null)
        {
            var args=System.Environment.GetCommandLineArgs();
            int at=System.Array.IndexOf(args,"-oplooWithout");
            without=at>=0 && at+1<args.Length?args[at+1].Split(','):System.Array.Empty<string>();
            if(without.Length>0) Debug.Log("Drawing without "+string.Join(", ",without));
        }
        return System.Array.IndexOf(without,effect)>=0;
    }

    internal static void Use(int index,Camera camera)
    {
        Use(All[index],camera);
    }

    internal static void Use(GraphicsLevel level,Camera camera)
    {
        if(level==Current && camera==seen) return;
        Current=level;
        reduction=0;
        samples=0;
        selected=null;
        Shader.SetGlobalFloat("_OplooLightSteps",level.SunSteps);
        seen=camera;
        if(last==null && !Application.isEditor)
        {
            last=new Last();
            nearest=new Nearest();
            RenderPipelineManager.beginCameraRendering+=Finish;
        }
        Shader.SetGlobalFloat("_OplooPlain",level.Plain?2:level.Mirrors?0:1);
        // In the editor these would be saved into the project.
        if(Application.isEditor) return;
        QualitySettings.lodBias=level.Detail;
        QualitySettings.anisotropicFiltering=level.Slant;
        QualitySettings.globalTextureMipmapLimit=level.SmallTextures?1:0;
        if(level.Plain) Aftermath.ShareRooms();
        Paint();
        Smalls.Fit(camera,level.Detail);
        foreach(var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if(light.type==LightType.Directional) light.GetUniversalAdditionalLightData().softShadowQuality=level.Edges;
        var data=camera.GetUniversalAdditionalCameraData();
        data.SetRenderer(Drawn);
        data.requiresColorOption=level.Plain?CameraOverrideOption.Off:CameraOverrideOption.UsePipelineSettings;
        data.antialiasing=level.Smooth && !Without("smooth")?AntialiasingMode.SubpixelMorphologicalAntiAliasing:AntialiasingMode.None;
        data.antialiasingQuality=level.Smoothing;
        // Only bloom can spread an invalid pixel over the screen.
        data.stopNaN=level.Bloom;
        var pipeline=UniversalRenderPipeline.asset;
        if(!pipeline) return;
        pipeline.msaaSampleCount=Without("samples")?1:level.Samples;
        // Leaves use the samples for a soft rim.
        Shader.SetGlobalFloat("_OplooCoverage",level.Samples>1 && !Without("samples")?1:0);
        pipeline.shadowDistance=level.Shadows;
        pipeline.shadowCascadeCount=level.Cascades;
        pipeline.mainLightShadowmapResolution=level.ShadowMap;
        Fit(camera);
    }

    // Screen reflections need the whole scene drawn once more beforehand. By day nothing outside is wet, and
    // the pictures of the surroundings do. So the camera then uses the renderer without them.
    static bool wet=true;
    internal static bool Traced=>Current.Renderer==0 && Current.Reflections && Current.ScreenReflections && wet && !Without("mirrors");
    internal static int Drawn=>Current.Renderer==0 && !Traced?1:Current.Renderer;
    internal static bool Dampen(bool on)
    {
        if(wet==on) return false;
        wet=on;
        if(seen && !Application.isEditor) seen.GetUniversalAdditionalCameraData().SetRenderer(Drawn);
        return true;
    }

    // URP works out the colours, the vignette and the like while it enlarges the picture, so for every pixel of
    // the window. With any pass after that step it does so at the size of the scene, and enlarges the picture
    // in a simple step of its own. Without a graphics card that saves a large part of the frame.
    sealed class Last : ScriptableRenderPass
    {
        internal Last()=>renderPassEvent=RenderPassEvent.AfterRenderingPostProcessing;
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame){}
    }
    static Last last;

    // Hands the lamps nearest to the player to OplooLamps.hlsl. A lamp that loses its place to another fades out first.
    sealed class Nearest : ScriptableRenderPass
    {
        const int Most=8,Room=12;
        static readonly int places=Shader.PropertyToID("_OplooLampAt"),tones=Shader.PropertyToID("_OplooLampTone"),
            ways=Shader.PropertyToID("_OplooLampWay"),amount=Shader.PropertyToID("_OplooLampCount");
        readonly Vector4[] at=new Vector4[Room],tone=new Vector4[Room],way=new Vector4[Room];
        readonly System.Collections.Generic.List<(float rank,int index)> order=new();
        // How much every lamp in view shines, in this frame and the one before.
        System.Collections.Generic.Dictionary<Light,float> shares=new(),before=new();
        internal Nearest()=>renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var lamps=frame.Get<UniversalLightData>().visibleLights;
            var eye=frame.Get<UniversalCameraData>().camera.transform.position;
            order.Clear();
            for(int i=0;i<lamps.Length;i++)
            {
                var lamp=lamps[i];
                if(lamp.lightType!=LightType.Point && lamp.lightType!=LightType.Spot || lamp.finalColor.maxColorComponent<.004f) continue;
                Vector3 place=lamp.localToWorldMatrix.GetColumn(3);
                order.Add(((place-eye).sqrMagnitude/(lamp.range*lamp.range),i));
            }
            order.Sort((a,b)=>a.rank.CompareTo(b.rank));
            bool main=frame.Get<UniversalCameraData>().camera==seen;
            if(main)
            {
                (shares,before)=(before,shares);
                shares.Clear();
            }
            int count=0;
            for(int i=0;i<order.Count;i++)
            {
                var lamp=lamps[order[i].index];
                float share=i<Most?1:0;
                if(main)
                {
                    // One that has just come into view has nothing to fade from.
                    if(before.TryGetValue(lamp.light,out float old)) share=Mathf.MoveTowards(old,share,Time.unscaledDeltaTime*3);
                    shares[lamp.light]=share;
                }
                if(share<=0 || count==Room) continue;
                Vector3 place=lamp.localToWorldMatrix.GetColumn(3),forward=lamp.localToWorldMatrix.GetColumn(2);
                float scale=0,offset=1;
                if(lamp.lightType==LightType.Spot)
                {
                    // The same cone as URP makes.
                    float outer=Mathf.Cos(lamp.spotAngle*.5f*Mathf.Deg2Rad),inner=Mathf.Cos(lamp.light.innerSpotAngle*.5f*Mathf.Deg2Rad);
                    scale=1/Mathf.Max(.001f,inner-outer);
                    offset=-outer*scale;
                }
                at[count]=new(place.x,place.y,place.z,1/(lamp.range*lamp.range));
                tone[count]=new(lamp.finalColor.r*share,lamp.finalColor.g*share,lamp.finalColor.b*share,offset);
                way[count++]=new(-forward.x,-forward.y,-forward.z,scale);
            }
            Shader.SetGlobalVectorArray(places,at);
            Shader.SetGlobalVectorArray(tones,tone);
            Shader.SetGlobalVectorArray(ways,way);
            Shader.SetGlobalFloat(amount,count);
        }
    }
    static Nearest nearest;
    static void Finish(ScriptableRenderContext context,Camera camera)
    {
        if(!Current.Plain) return;
        var renderer=camera.GetUniversalAdditionalCameraData().scriptableRenderer;
        renderer.EnqueuePass(nearest);
        if(camera==seen && !Without("small") && UniversalRenderPipeline.asset.renderScale<.95f) renderer.EnqueuePass(last);
    }

    // A camera for small pictures in the menus: the plain renderer, no shadows, and always sharp.
    internal static void Portrait(Camera camera)
    {
        var data=camera.GetUniversalAdditionalCameraData();
        data.SetRenderer(All[0].Renderer);
        data.renderPostProcessing=false;
        data.renderShadows=false;
        data.requiresColorOption=CameraOverrideOption.Off;
        data.requiresDepthOption=CameraOverrideOption.Off;
        var pipeline=UniversalRenderPipeline.asset;
        float scale=pipeline?pipeline.renderScale:1;
        bool sharpen=pipeline && !Application.isEditor && scale<1;
        if(sharpen) pipeline.renderScale=1;
        try {camera.Render();}
        finally {if(sharpen) pipeline.renderScale=scale;}
    }

    static UniversalRenderPipeline selected;
    static readonly FrameTiming[] timing=new FrameTiming[1];
    static ulong stamp;
    static int samples;
    static float reduction;
    static double total;
    // Use GPU time only. Waiting for the CPU, a frame cap or vertical sync must not cost detail.
    internal static void Adapt(Camera camera)
    {
        if(Current.TargetFPS==0 || Application.isEditor) return;
        FrameTimingManager.CaptureFrameTimings();
        if(FrameTimingManager.GetLatestTimings(1,timing)==0) return;
        var frame=timing[0];
        if(frame.frameStartTimestamp==stamp || !(frame.gpuFrameTime>0 && frame.gpuFrameTime<1000)) return;
        stamp=frame.frameStartTimestamp;
        if(samples==0) total=0;
        total+=frame.gpuFrameTime;
        // Half a second is enough to judge a slow computer.
        if(++samples<30 && (samples<8 || total<500)) return;
        double load=total/samples*Current.TargetFPS/1000;
        samples=0;
        reduction=NextReduction(load,reduction,Maximum(camera.pixelHeight),Current.MinimumLines,camera.pixelHeight);
    }

    internal static float NextReduction(double load,float previous,float ceiling,int minimum,int height)
    {
        float floor=Mathf.Min(ceiling,Mathf.Max(.1f,(float)minimum/Mathf.Max(1,height)));
        return Mathf.Clamp(previous+(load>1.6?.1f:load>1.05?.05f:load<.80?-.05f:0),0,ceiling-floor);
    }

    static float Maximum(int height)=>Mathf.Clamp((float)Current.Lines/Mathf.Max(1,height),.1f,Current.Scale);

    // Sets the share of the resolution for the present size of the window.
    internal static float Fit(Camera camera)
    {
        float maximum=Maximum(camera.pixelHeight);
        float scale=maximum-NextReduction(1,reduction,maximum,Current.MinimumLines,camera.pixelHeight);
        if(!Application.isEditor && UnityEngine.Rendering.RenderPipelineManager.currentPipeline is UniversalRenderPipeline urp && selected!=urp)
        {
            if((Current.FSR && urp.SetUpscaler("amd.fsr1")) || urp.SetUpscaler("unity.bilinear")) selected=urp;
        }
        var pipeline=UniversalRenderPipeline.asset;
        if(!pipeline || Application.isEditor) return scale;
        if(!Mathf.Approximately(pipeline.renderScale,scale)) pipeline.renderScale=scale;
        // The usual .92 makes twigs, grain and light beams break up into dots.
        pipeline.fsrOverrideSharpness=true;
        pipeline.fsrSharpness=.6f;
        return scale;
    }

    // Gives every material the shader of this level. Weapons and the like arrive later, so a match
    // calls this again when it starts.
    static Shader lit,plain;
    internal static void Paint()
    {
        if(Application.isEditor) return;
        Smalls.Sort();
        var level=Current;
        if(!plain) plain=Resources.Load<Shader>("OplooPlain");
        // Copies made for the night or in another colour have their own switch.
        foreach(var material in Resources.FindObjectsOfTypeAll<Material>())
        {
            var shader=material.shader;
            if(level.Plain && plain && shader.name=="Universal Render Pipeline/Lit" &&
               material.GetFloat("_Surface")<.5f && material.GetFloat("_AlphaClip")<.5f)
            {
                lit=shader;
                Swap(material,plain);
            }
            else if(!level.Plain && lit && shader==plain) Swap(material,lit);
            if(!material.HasProperty("_ParallaxMap") || !material.GetTexture("_ParallaxMap")) continue;
            if(level.Relief) material.EnableKeyword("_PARALLAXMAP");
            else material.DisableKeyword("_PARALLAXMAP");
        }
    }

    // The keywords belong to Lit, so they are put back by name.
    static void Swap(Material material,Shader shader)
    {
        int queue=material.renderQueue;
        var keywords=material.shaderKeywords;
        material.shader=shader;
        material.shaderKeywords=keywords;
        if(material.renderQueue!=queue) material.renderQueue=queue;
    }
}
