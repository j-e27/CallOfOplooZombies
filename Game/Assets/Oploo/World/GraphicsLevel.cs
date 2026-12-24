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
    // Place in the renderer list of PC_RPAsset: full ambient occlusion, half resolution, or none.
    // Switching the effect off in one renderer does not work: the build leaves out the shaders for that.
    internal int Renderer;
    // Sun shadows: metres, cascades and map size. Lamps: how many near the player throw shadows.
    internal float Shadows=64;
    internal int Cascades=4,ShadowMap=2048,Lamps=2;
    // Metres of grass blades around the player, more than Lawn.Close, or none at all.
    internal float Grass=22;
    // Share of the smoke, sparks and drops that can be in the air at once.
    internal float Particles=1;
    internal bool Bloom=true,Mirrors=true,Mist=true;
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
        new(){Name="Very low",Scale=.6f,Detail=1,Samples=1,Renderer=2,Shadows=0,Cascades=2,ShadowMap=1024,Lamps=0,Grass=0,Particles=.35f,
            Bloom=false,Mirrors=false,Mist=false,Beams=false,Dust=false,Relief=false,SmallTextures=true,Slant=AnisotropicFiltering.Disable},
        new(){Name="Low",Scale=.75f,Detail=1.25f,Samples=1,Renderer=2,Shadows=26,Cascades=2,ShadowMap=1024,Lamps=0,Grass=0,Particles=.6f,
            Bloom=false,Mirrors=false,Beams=false,Dust=false,Slant=AnisotropicFiltering.Enable},
        new(){Name="Medium",Scale=.9f,Detail=1.5f,Renderer=1,Shadows=42,Cascades=2,Lamps=1,Grass=12,Slant=AnisotropicFiltering.Enable},
        new(){Name="High",Detail=1.75f,Renderer=1,Shadows=54,Grass=17},
        // Everything on. These are the values in PC_RPAsset and QualitySettings.
        new(){Name="Ultra"}
    };
    internal static int Highest=>All.Length-1;
    internal static GraphicsLevel Current{get;private set;}=All[^1];
    static Camera seen;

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

    internal static void Use(int index,Camera camera)
    {
        var level=All[index];
        if(level==Current && camera==seen) return;
        Current=level;
        seen=camera;
        Shader.SetGlobalFloat("_OplooPlain",level.Mirrors?0:level.Mist?1:2);
        // In the editor these would be saved into the project.
        if(Application.isEditor) return;
        QualitySettings.lodBias=level.Detail;
        QualitySettings.anisotropicFiltering=level.Slant;
        QualitySettings.globalTextureMipmapLimit=level.SmallTextures?1:0;
        // Copies made for the night or in another colour have their own switch.
        foreach(var material in Resources.FindObjectsOfTypeAll<Material>())
        {
            if(!material.HasProperty("_ParallaxMap") || !material.GetTexture("_ParallaxMap")) continue;
            if(level.Relief) material.EnableKeyword("_PARALLAXMAP");
            else material.DisableKeyword("_PARALLAXMAP");
        }
        var pipeline=UniversalRenderPipeline.asset;
        if(!pipeline) return;
        pipeline.renderScale=level.Scale;
        pipeline.msaaSampleCount=level.Samples;
        pipeline.shadowDistance=level.Shadows;
        pipeline.shadowCascadeCount=level.Cascades;
        pipeline.mainLightShadowmapResolution=level.ShadowMap;
        camera.GetUniversalAdditionalCameraData().SetRenderer(level.Renderer);
    }
}
