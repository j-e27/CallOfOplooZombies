using UnityEngine;
using UnityEngine.Rendering.Universal;

// The five quality levels in Settings, Display. This table is the only place that decides what a
// level draws. Grade, Lawn, Haze and Fx look at Current, and the shaders at _OplooPlain.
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
    // Place in the renderer list of PC_RPAsset: full ambient occlusion, half resolution, or none.
    // Switching the effect off in one renderer does not work: the build leaves out the shaders for that.
    internal int Renderer;
    // Light that bounces off walls and ground, followed with rays: 0 is none, 1 to 4 finer. Only on
    // cards that trace rays themselves. Elsewhere the shade keeps the even light of the sky.
    // Every level has it off, because it made the game lose the graphics card (docs/open-points.md).
    // To work on it, start with -oplooBounce and this number.
    internal int Bounce;
    // Wet ground, water and glass mirror what stands around them, not only the sky.
    internal bool Reflections;
    // Sun shadows: metres, cascades and map size. Lamps: how many near the player throw shadows.
    internal float Shadows=64;
    internal int Cascades=4,ShadowMap=2048,Lamps=2;
    // Metres of grass blades around the player, more than Lawn.Close, or none at all.
    internal float Grass=22;
    // Share of the smoke, sparks and drops that can be in the air at once.
    internal float Particles=1;
    // Dead villagers that stay on the ground, for this many seconds.
    internal int Bodies=16;
    internal float Rest=20;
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
        new(){Name="Very low",Scale=.6f,Lines=480,Detail=.7f,Sight=.7f,Crowd=4,Samples=1,Renderer=2,Shadows=0,Cascades=2,ShadowMap=1024,Lamps=0,Grass=0,Particles=.35f,Bodies=4,Rest=4,
            Bloom=false,Mirrors=false,Plain=true,Beams=false,Dust=false,Relief=false,SmallTextures=true,Slant=AnisotropicFiltering.Disable},
        new(){Name="Low",Scale=.75f,Detail=1.25f,Samples=1,Renderer=2,Shadows=26,Cascades=2,ShadowMap=1024,Lamps=0,Grass=0,Particles=.6f,Bodies=6,Rest=8,
            Bloom=false,Mirrors=false,Beams=false,Dust=false,Slant=AnisotropicFiltering.Enable},
        new(){Name="Medium",Scale=.9f,Detail=1.5f,Renderer=1,Shadows=42,Cascades=2,Lamps=1,Grass=12,Bodies=10,Rest=14,Slant=AnisotropicFiltering.Enable},
        new(){Name="High",Detail=1.75f,Renderer=1,Shadows=54,Grass=17,Smooth=true,Reflections=true,Bodies=14},
        // Everything on. Most values are those in PC_RPAsset and QualitySettings.
        new(){Name="Ultra",Samples=4,Smooth=true,Reflections=true}
    };
    internal static int Highest=>All.Length-1;
    internal static GraphicsLevel Current{get;private set;}=All[^1];
    static Camera seen;
    // The renderer that follows bounced light.
    const int Bouncing=3;
    internal static bool Bounces=>Rays>0 && !Application.isEditor && SystemInfo.supportsInlineRayTracing && !Without("light");

    // Tests skip the player's options and run at the highest level, unless -oplooQuality 1 to 5 is given.
    internal static int Asked
    {
        get
        {
            var args=System.Environment.GetCommandLineArgs();
            int at=System.Array.IndexOf(args,"-oplooQuality");
            return at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int level)?Mathf.Clamp(level-1,0,Highest):-1;
        }
    }

    static int asked=-1;
    internal static int Rays
    {
        get
        {
            if(asked<0)
            {
                var args=System.Environment.GetCommandLineArgs();
                int at=System.Array.IndexOf(args,"-oplooBounce");
                asked=at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int rays)?Mathf.Clamp(rays,0,4):0;
            }
            return asked>0?asked:Current.Bounce;
        }
    }

    // Finds which effect causes a problem: -oplooWithout light,mirrors leaves those out of any level.
    // The names are light, mirrors, probes, fill, smooth and samples.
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
        var level=All[index];
        if(level==Current && camera==seen) return;
        Current=level;
        seen=camera;
        Shader.SetGlobalFloat("_OplooPlain",level.Plain?2:level.Mirrors?0:1);
        // In the editor these would be saved into the project.
        if(Application.isEditor) return;
        QualitySettings.lodBias=level.Detail;
        QualitySettings.anisotropicFiltering=level.Slant;
        QualitySettings.globalTextureMipmapLimit=level.SmallTextures?1:0;
        if(level.Plain) Aftermath.ShareRooms();
        Paint();
        var data=camera.GetUniversalAdditionalCameraData();
        data.SetRenderer(Bounces?Bouncing:level.Renderer);
        Fill.Follow(camera);
        data.requiresColorOption=level.Plain?CameraOverrideOption.Off:CameraOverrideOption.UsePipelineSettings;
        data.antialiasing=level.Smooth && !Without("smooth")?AntialiasingMode.SubpixelMorphologicalAntiAliasing:AntialiasingMode.None;
        data.antialiasingQuality=AntialiasingQuality.High;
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

    // Sets the share of the resolution for the present size of the window.
    internal static float Fit(Camera camera)
    {
        float scale=Mathf.Min(Current.Scale,(float)Current.Lines/Mathf.Max(1,camera.pixelHeight));
        var pipeline=UniversalRenderPipeline.asset;
        if(pipeline && !Application.isEditor && !Mathf.Approximately(pipeline.renderScale,scale)) pipeline.renderScale=scale;
        return scale;
    }

    // Gives every material the shader of this level. Weapons and the like arrive later, so a match
    // calls this again when it starts.
    static Shader lit,plain;
    internal static void Paint()
    {
        if(Application.isEditor) return;
        Trace();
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

    // Bounced light only looks at what is marked with this layer: solid things and steady lamps that were
    // there when the match began. Leaves, sparks, muzzle flashes and what the player holds stay out, as do
    // meshes without a single triangle, which it cannot read. The first layer remains for ordinary light.
    internal const uint Bouncer=4;
    static void Trace()
    {
        if(!Bounces) return;
        var materials=new System.Collections.Generic.List<Material>();
        int loose=0,empty=0;
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            bool solid=false;
            renderer.GetSharedMaterials(materials);
            foreach(var m in materials) solid|=m && m.FindPass("Meta")>=0;
            solid&=!(seen && renderer.transform.IsChildOf(seen.transform));
            if(solid && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
            {
                ulong indices=0;
                for(int i=0;i<filter.sharedMesh.subMeshCount;i++) indices+=filter.sharedMesh.GetIndexCount(i);
                if(indices==0){solid=false;empty++;}
            }
            if(!solid) loose++;
            uint layer=solid?1|Bouncer:1;
            if(renderer.renderingLayerMask!=layer) renderer.renderingLayerMask=layer;
        }
        foreach(var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if(!Grade.Fleeting(light)) light.renderingLayerMask=(int)(1|Bouncer);
        Debug.Log($"Bounced light leaves out {loose} meshes, {empty} of them empty");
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
