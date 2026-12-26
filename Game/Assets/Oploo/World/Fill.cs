using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Keeps rooms and tree crowns readable on the levels that follow bounced light. It works on the
// picture of the shade, between the pass that makes it and the ones that draw with it.
internal sealed class Fill : ScriptableRenderPass
{
    // How much of the even light stays where no other light comes.
    const float Share=.6f;
    static readonly int shade=Shader.PropertyToID("_Shade"),normals=Shader.PropertyToID("_Normals"),size=Shader.PropertyToID("_Size"),
        sky=Shader.PropertyToID("_Sky"),equator=Shader.PropertyToID("_Equator"),ground=Shader.PropertyToID("_Ground"),share=Shader.PropertyToID("_Share");
    // URP does not hand this picture out by itself.
    static readonly Func<UniversalResourceData,TextureHandle> picture=Find();
    static Fill pass;
    static Camera owner;
    readonly ComputeShader shader;

    sealed class Data
    {
        public ComputeShader shader;
        public TextureHandle shade,normals;
        public Vector2Int size;
        public Color sky,equator,ground;
    }

    Fill(ComputeShader shader)
    {
        this.shader=shader;
        renderPassEvent=RenderPassEvent.AfterRenderingPrePasses+2;
        ConfigureInput(ScriptableRenderPassInput.Normal);
    }

    static Func<UniversalResourceData,TextureHandle> Find()
    {
        var getter=typeof(UniversalResourceData).GetMethod("get_irradianceTexture",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        if(getter!=null) return (Func<UniversalResourceData,TextureHandle>)Delegate.CreateDelegate(typeof(Func<UniversalResourceData,TextureHandle>),getter);
        Debug.LogWarning("Bounced light has no even light added in dark places");
        return null;
    }

    // Follows the camera of the player from now on.
    internal static void Follow(Camera camera)
    {
        owner=camera;
        RenderPipelineManager.beginCameraRendering-=Add;
        if(!GraphicsLevel.Bounces || GraphicsLevel.Without("fill") || picture==null) return;
        pass??=new Fill(Resources.Load<ComputeShader>("OplooFill"));
        if(pass.shader) RenderPipelineManager.beginCameraRendering+=Add;
    }

    static void Add(ScriptableRenderContext context,Camera camera)
    {
        if(camera==owner) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
    {
        var resources=frame.Get<UniversalResourceData>();
        var light=picture(resources);
        if(!light.IsValid() || !resources.cameraNormalsTexture.IsValid()) return;
        var target=frame.Get<UniversalCameraData>().cameraTargetDescriptor;
        using var builder=graph.AddComputePass<Data>("Oploo fill light",out var data);
        data.shader=shader;
        data.shade=light;
        data.normals=resources.cameraNormalsTexture;
        data.size=new Vector2Int(target.width,target.height);
        data.sky=RenderSettings.ambientSkyColor.linear;
        data.equator=RenderSettings.ambientEquatorColor.linear;
        data.ground=RenderSettings.ambientGroundColor.linear;
        builder.UseTexture(light,AccessFlags.ReadWrite);
        builder.UseTexture(data.normals,AccessFlags.Read);
        builder.SetRenderFunc(static (Data d,ComputeGraphContext context)=>
        {
            var cmd=context.cmd;
            cmd.SetComputeTextureParam(d.shader,0,Fill.shade,d.shade);
            cmd.SetComputeTextureParam(d.shader,0,Fill.normals,d.normals);
            cmd.SetComputeVectorParam(d.shader,Fill.size,new Vector4(d.size.x,d.size.y));
            cmd.SetComputeVectorParam(d.shader,Fill.sky,d.sky);
            cmd.SetComputeVectorParam(d.shader,Fill.equator,d.equator);
            cmd.SetComputeVectorParam(d.shader,Fill.ground,d.ground);
            cmd.SetComputeFloatParam(d.shader,Fill.share,Share);
            cmd.DispatchCompute(d.shader,0,(d.size.x+7)/8,(d.size.y+7)/8,1);
        });
    }
}
