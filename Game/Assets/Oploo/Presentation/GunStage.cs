using System.Collections.Generic;
using UnityEngine;

// Pictures of the guns and attachments for the menus, taken from the models of the game itself. A new
// gun or attachment therefore needs no picture of its own. The studio is far below the village.
internal sealed class GunStage
{
    // Behind every picture, light enough for a black gun. The page shows it until the picture is there.
    internal static readonly Color Backdrop=new(.255f,.245f,.238f);
    static readonly Vector3 Studio=new(0,-400,0);
    // A little from above and from the front, with the muzzle to the right.
    static readonly Vector3 Side=new(1,.16f,.13f),Corner=new(1,.42f,.75f);
    const float Away=4;

    readonly Light sun;
    readonly Dictionary<(int subject,int width),RenderTexture> pictures=new();
    Transform root;
    Camera lens;
    int taken=-1;
    // Scripted captures want everything at once; a player gets one new picture every frame.
    internal bool Hurry;

    internal GunStage(Light sun)=>this.sun=sun;

    // The shape is the width of the frame divided by its height, so that a picture fills its frame.
    internal Texture Gun(int index,NightWatch.Mod mod,float shape,int preview=-1,bool thumbnail=false)
    {
        int finish=preview<0?OplooSave.Current.FinishFor(index):preview;
        int subject=(index*64+finish)*16+(int)mod;
        // Only retain the last inspection image as the pointer crosses the swatches.
        if(preview>=0 && subject!=lastPreview)
        {
            if(pictures.Remove((lastPreview,lastWidth),out var previous)) Drop(previous);
            lastPreview=subject;
            lastWidth=Mathf.RoundToInt(shape*384);
        }
        return Take(subject,shape,thumbnail?96:preview<0?256:384,Side,parent=>BuildGun(parent,index,mod,finish),preview>=0 && GunMesh.Glitters(finish));
    }
    int lastPreview=-100,lastWidth;
    static void BuildGun(Transform parent,int index,NightWatch.Mod mod,int finish)
    {
        var gun=GunMesh.Get(NightWatch.Catalogue[index].Key);
        var model=gun.Build(parent,"Gun");
        if(finish>0) gun.Dress(model,false,false,finish);
        if(mod==NightWatch.Mod.None) return;
        var fitting=WatchView.BuildFitting(parent,mod);
        fitting.gameObject.SetActive(WatchView.Attach(fitting,model,gun,index,mod));
    }
    internal Texture Fitting(NightWatch.Mod mod,float shape)=>Take(-(int)mod,shape,128,Corner,parent=>
    {
        // The variable scope is the scope that every sniper rifle carries.
        var fitting=WatchView.BuildFitting(parent,mod==NightWatch.Mod.Zoom?NightWatch.Mod.Scope:mod);
        var riser=fitting.Find("Riser");
        if(riser) riser.gameObject.SetActive(false);
    });

    Transform inspection;
    int inspectionId;
    float refreshAt;

    Texture Take(int subjectName,float shape,int height,Vector3 from,System.Action<Transform> build,bool animate=false)
    {
        int width=Mathf.Clamp(Mathf.RoundToInt(height*shape),height/2,height*8);
        var name=(subjectName,width);
        // The graphics card can lose a picture, for instance when the window changes.
        if(pictures.TryGetValue(name,out var known))
        {
            if(known && known.IsCreated())
            {
                if(!animate || Time.unscaledTime<refreshAt || taken==Time.frameCount) return known;
            }
            else
            {
                Drop(known);
                pictures.Remove(name);
                known=null;
            }
        }
        if(!Hurry && taken==Time.frameCount) return null;
        taken=Time.frameCount;
        if(!root) Build();
        // Keep one inspection model and redraw its existing texture at 24 Hz.
        if(inspection && inspectionId!=subjectName && animate)
        {
            Object.Destroy(inspection.gameObject);
            inspection=null;
        }
        var subject=animate?inspection:null;
        if(!subject)
        {
            subject=new GameObject("Subject").transform;
            subject.SetParent(root,false);
            build(subject);
            if(animate){inspection=subject;inspectionId=subjectName;}
        }
        if(animate) refreshAt=Time.unscaledTime+1f/24;
        subject.gameObject.SetActive(true);
        var sheet=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var picture=known?known:new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
            {name="Gun picture",useMipMap=true,autoGenerateMips=true,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
        // The light of the village is borrowed for a moment, because every graphics level has a sun.
        var previousTarget=RenderTexture.active;
        var (turned,tint,strength,shade)=(sun.transform.rotation,sun.color,sun.intensity,sun.shadows);
        root.gameObject.SetActive(true);
        try
        {
            Frame(subject,from,width/(float)height);
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.75f,-.62f,-.35f));
            sun.color=new Color(1,.97f,.92f);
            sun.intensity=2.6f;
            sun.shadows=LightShadows.None;
            lens.targetTexture=sheet;
            GraphicsLevel.Portrait(lens);
            Graphics.Blit(sheet,picture);
        }
        finally
        {
            RenderTexture.active=previousTarget;
            lens.targetTexture=null;
            sun.transform.rotation=turned;
            sun.color=tint;sun.intensity=strength;sun.shadows=shade;
            subject.gameObject.SetActive(false);
            if(!animate) Object.Destroy(subject.gameObject);
            root.gameObject.SetActive(false);
            RenderTexture.ReleaseTemporary(sheet);
        }
        pictures[name]=picture;
        return picture;
    }
    void Build()
    {
        root=new GameObject("Gun studio").transform;
        root.position=Studio;
        lens=new GameObject("Gun camera").AddComponent<Camera>();
        lens.transform.SetParent(root,false);
        lens.enabled=false;
        lens.orthographic=true;
        lens.nearClipPlane=.05f;lens.farClipPlane=Away*2;
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=Backdrop;
        lens.allowHDR=false;
        // Cool light from behind draws the outline of a dark gun.
        foreach(var (at,strength) in new[]{(new Vector3(-1.1f,1.2f,.5f),3.2f),(new Vector3(1.3f,-.9f,-.6f),1.1f)})
        {
            var lamp=new GameObject("Studio lamp").AddComponent<Light>();
            lamp.transform.SetParent(root,false);
            lamp.transform.localPosition=at;
            lamp.type=LightType.Point;
            lamp.color=new Color(.8f,.89f,1);
            lamp.range=5;
            lamp.intensity=strength;
            lamp.shadows=LightShadows.None;
        }
    }
    // Fits everything that shows, whatever its size.
    void Frame(Transform subject,Vector3 from,float shape)
    {
        var view=lens.transform;
        view.rotation=Quaternion.LookRotation(-from);
        view.position=root.position;
        Vector3 low=Vector3.one*1e6f,high=-low;
        var outlines=GunMesh.Get("kit").outlines;
        void Include(Transform part,Vector3 point)
        {
            var at=view.InverseTransformPoint(part.TransformPoint(point));
            low=Vector3.Min(low,at);high=Vector3.Max(high,at);
        }
        foreach(var skin in subject.GetComponentsInChildren<MeshRenderer>())
        {
            if(!skin.enabled) continue;
            var mesh=skin.GetComponent<MeshFilter>().sharedMesh;
            if(outlines.TryGetValue(mesh,out var points))
            {
                foreach(var point in points) Include(skin.transform,point);
                continue;
            }
            var box=mesh.bounds;
            for(int i=0;i<8;i++)
                Include(skin.transform,box.center+Vector3.Scale(box.extents,new Vector3((i&1)*2-1,(i&2)-1,(i&4)*.5f-1)));
        }
        var middle=(low+high)*.5f;
        view.position=view.TransformPoint(middle-Vector3.forward*Away);
        lens.orthographicSize=Mathf.Max(high.y-low.y,(high.x-low.x)/shape)*.54f;
    }

    // Everything is taken again when the page opens another time.
    internal void Clear()
    {
        foreach(var picture in pictures.Values) Drop(picture);
        pictures.Clear();
        if(inspection) Object.Destroy(inspection.gameObject);
        inspection=null;
    }
    static void Drop(RenderTexture picture)
    {
        if(!picture) return;
        picture.Release();
        Object.Destroy(picture);
    }
}
