using System.Collections.Generic;
using UnityEngine;

// The twelve windows of the nave seen from inside: leaded glass with a border, small panes and a plain cross.
// One mesh and one drawing. The coloured blocks that the scene holds there are left out by ChurchExterior.
public sealed partial class WatchView
{
    void BuildChurchGlass()
    {
        const int Wide=192,High=416;
        const float Half=1.32f,Low=1.86f,Spring=5.86f,Width=2.68f,Tall=Spring+1.75f-Low;
        var pixels=new Color32[Wide*High];
        var random=new System.Random(77);
        var shade=new float[64*64];
        for(int i=0;i<shade.Length;i++) shade[i]=(float)random.NextDouble();
        Color smoke=new(.30f,.33f,.31f),amber=new(.50f,.33f,.12f),blood=new(.36f,.055f,.035f),sea=new(.10f,.19f,.23f),lead=new(.035f,.035f,.04f);
        for(int j=0;j<High;j++)
            for(int i=0;i<Wide;i++)
            {
                // Metres from the middle and from the sill.
                float x=((i+.5f)/Wide*2-1)*Half,y=(j+.5f)/High*Tall,side=Mathf.Abs(x);
                // Small panes stand on their point.
                float p=(x+y*.62f)/.27f,q=(x-y*.62f)/.27f;
                int a=Mathf.FloorToInt(p),b=Mathf.FloorToInt(q);
                float seam=Mathf.Min(Mathf.Min(p-a,1-p+a),Mathf.Min(q-b,1-q+b))*.22f;
                float grain=shade[(a&63)*64+(b&63)];
                var colour=grain<.10f?amber:grain>.94f?sea:smoke;
                float own=.74f+.42f*shade[(b*7&63)*64+(a*5&63)];
                if(side>1.08f || y<.24f)
                {
                    // Border of upright panes.
                    float along=side>1.08f?y:x+2,part=along/.38f;
                    int k=Mathf.FloorToInt(part);
                    seam=Mathf.Min(Mathf.Min(part-k,1-part+k)*.38f,Mathf.Abs(side>1.08f?side-1.08f:y-.24f));
                    colour=(k&1)==0?blood:amber;
                    own=.7f+.4f*shade[(k&63)*64+(x>0?3:9)];
                }
                else
                {
                    // A cross in the upper half.
                    float ring=new Vector2(x,y-3.1f).magnitude;
                    bool cross=side<.13f && y>1.5f && y<3.95f || side<.58f && Mathf.Abs(y-3.1f)<.13f;
                    if(cross)
                    {
                        colour=amber;
                        own=1.1f;
                        seam=Mathf.Min(side<.13f && y>1.5f && y<3.95f?.13f-side:1,Mathf.Abs(y-3.1f)<.13f?.13f-Mathf.Abs(y-3.1f):1);
                    }
                    else if(ring<.78f)
                    {
                        colour=ring<.40f?sea:blood;
                        seam=Mathf.Min(seam,Mathf.Min(Mathf.Abs(ring-.40f),.78f-ring));
                    }
                }
                // Iron bars across, and dirt that has run down.
                float bar=Mathf.Abs(Mathf.Repeat(y,.8f)-.4f);
                float dirt=.62f+.38f*Mathf.Clamp01(y/1.1f)*(.82f+.18f*Mathf.PerlinNoise(i*.11f,j*.018f));
                var c=colour*(own*dirt);
                c=Color.Lerp(lead,c,Mathf.Clamp01((seam-.008f)/.012f));
                if(bar<.022f) c=lead;
                c.a=1;
                pixels[j*Wide+i]=c;
            }
        var drawing=new Texture2D(Wide,High,TextureFormat.RGBA32,true){name="Leaded glass",wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
        drawing.SetPixels32(pixels);
        drawing.Apply(true,true);

        List<Vector3> points=new(),normals=new();
        List<Vector2> uv=new();
        var corners=new List<int>();
        for(int w=0;w<12;w++)
        {
            float side=w%2==0?-1:1,middle=5.8f+w/2*4.8f;
            int start=points.Count;
            void Add(float x,float y)
            {
                points.Add(new(middle+x,y,side*5.035f));
                normals.Add(Vector3.back*side);
                // Windows that face each other are not each other's mirror image.
                uv.Add(new(.5f+(w/2%2==0?x:-x)/(Half*2),(y-Low)/Tall));
            }
            Add(0,Spring);
            Add(-Half,Low);Add(Half,Low);
            // The same pointed line as the stone arch of the scene.
            for(int i=20;i>=0;i--)
            {
                float t=(i-10)*.1f,q=.34f+.66f*Mathf.Abs(t);
                Add(Mathf.Clamp(Width*t*.5f,-Half,Half),Spring+Width*.69f*Mathf.Sqrt(Mathf.Max(0,1-q*q)));
            }
            int count=points.Count-start;
            for(int i=1;i<count;i++)
            {
                int a=start,b=start+i,c=start+(i+1<count?i+1:1);
                if(Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),normals[a])<0) (b,c)=(c,b);
                corners.Add(a);corners.Add(b);corners.Add(c);
            }
        }
        var mesh=new Mesh{name="Nave windows"};
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(corners,0);
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        var frame=Group(northWindows,"Nave windows",NightWatch.SurveyChurch);
        frame.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        var node=Group(frame,"Leaded glass",Vector3.zero).gameObject;
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=node.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var look=new Material(VillageSurface("Ivory")){name="Leaded glass",color=Color.white,mainTexture=drawing};
        look.SetTexture("_BumpMap",null);
        look.DisableKeyword("_NORMALMAP");
        look.SetFloat("_Smoothness",.62f);
        renderer.sharedMaterial=look;
    }
}
