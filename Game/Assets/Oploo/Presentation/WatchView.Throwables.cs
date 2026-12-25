using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Flashbangs and smoke on screen. A smoke cloud has to hide the same people from everyone, so it has
// its own mesh and does not thin out on the lower graphics levels like the smoke of Fx does.
public sealed partial class WatchView
{
    sealed class CanView
    {
        public Transform root;
        public Transform[] skins;
        public byte id;
        public bool used,seen,bounced;
        public Vector3 last;
        public float drop;
    }
    sealed class Smoke
    {
        public byte id;
        public Vector3 point;
        public float age;
        public bool seen;
    }
    const int Puffs=24,MostClouds=16;
    readonly List<CanView> canViews=new();
    readonly List<Smoke> smokes=new();
    Mesh smokeMesh;
    MeshRenderer smokeSheet;
    Vector3[] smokeCorner;
    Color[] smokeInk;
    Vector2[] smokeCell;
    readonly Vector3[] puffAt=new Vector3[Puffs*MostClouds];
    readonly float[] puffFar=new float[Puffs*MostClouds],puffSize=new float[Puffs*MostClouds],puffTurn=new float[Puffs*MostClouds];
    readonly Color[] puffTint=new Color[Puffs*MostClouds];
    readonly int[] puffOrder=new int[Puffs*MostClouds];
    Material canGrey,canGreen,canBand;
    // How deep the camera is in smoke, 0 to 1.
    internal float SmokeCover {get;private set;}

    void DrawThrowables(NightWatch state,float dt)
    {
        foreach(var c in canViews) c.seen=false;
        foreach(var can in state.Cans) ShowCan(can,dt);
        foreach(var c in canViews) if(c.used && !c.seen){c.used=false;c.root.gameObject.SetActive(false);}

        foreach(var s in smokes) s.seen=false;
        foreach(var cloud in state.Clouds)
        {
            Smoke known=null;
            foreach(var s in smokes) if(s.id==cloud.id){known=s;break;}
            if(known==null)
            {
                if(smokes.Count>=MostClouds) continue;
                smokes.Add(known=new Smoke{id=cloud.id,point=cloud.point,age=cloud.age});
                if(cloud.age<.6f && bank!=null) Carry(bank.Pick("smoke_pop"),cloud.point,.85f,Random.Range(.95f,1.05f),45);
            }
            known.seen=true;
            known.age+=dt;
        }
        for(int i=smokes.Count-1;i>=0;i--) if(!smokes[i].seen) smokes.RemoveAt(i);
        DrawSmoke();
    }

    void ShowCan(NightWatch.Can can,float dt)
    {
        CanView shown=null,free=null;
        foreach(var c in canViews)
        {
            if(c.used && c.id==can.id){shown=c;break;}
            if(!c.used) free??=c;
        }
        if(shown==null)
        {
            shown=free;
            if(shown==null) canViews.Add(shown=BuildCan());
            shown.used=true;shown.bounced=false;shown.id=can.id;shown.drop=0;
            shown.root.position=shown.last=can.body.position;
            shown.root.gameObject.SetActive(true);
            for(int i=0;i<2;i++) shown.skins[i].gameObject.SetActive(i==(can.kind==NightWatch.Throw.Flash?0:1));
            if(bank!=null) Near("throw",can.body.position,.6f);
        }
        shown.seen=true;
        // Guests hear of it twenty times a second, so it glides from one report to the next.
        var at=Vector3.Lerp(shown.root.position,can.body.position,1-Mathf.Exp(-26*dt));
        float rise=can.body.position.y-shown.last.y;
        var moved=can.body.position-shown.last;
        if(moved.sqrMagnitude>1e-6f)
        {
            if(rise>.004f && shown.drop<-.012f && bank!=null) Near("nade_bounce",can.body.position,.5f,Random.Range(1.1f,1.25f));
            shown.drop=rise;
            shown.last=can.body.position;
            shown.root.Rotate(moved.magnitude*300,moved.magnitude*90,0,Space.Self);
        }
        shown.root.position=at;
    }
    CanView BuildCan()
    {
        if(canGrey==null)
        {
            Material Paint(Color tint)=>new(boots){color=tint};
            canGrey=Paint(new Color(.42f,.44f,.46f));
            canGreen=Paint(new Color(.23f,.29f,.2f));
            canBand=Paint(new Color(.86f,.84f,.76f));
        }
        var view=new CanView{root=Group(root,"Can",Vector3.zero),skins=new Transform[2]};
        for(int i=0;i<2;i++)
        {
            var skin=view.skins[i]=Group(view.root,i==0?"Flash":"Smoke",Vector3.zero);
            var body=i==0?canGrey:canGreen;
            // A cylinder is two metres tall in its own size.
            Shape(skin,"Body",Vector3.zero,new(.058f,.066f,.058f),body,PrimitiveType.Cylinder);
            Shape(skin,"Band",Vector3.up*(i==0?.034f:.02f),new(.0595f,i==0?.006f:.012f,.0595f),canBand,PrimitiveType.Cylinder);
            Shape(skin,"Cap",Vector3.up*.076f,new(.034f,.012f,.034f),canGrey,PrimitiveType.Cylinder);
            Shape(skin,"Lever",new(.024f,.05f,0),new(.007f,.07f,.014f),canBand);
        }
        return view;
    }

    // ---- the flash itself
    void FlashAt(Vector3 p)
    {
        fx?.FlashBurst(p);
        if(bank!=null) Carry(bank.Pick("flash_bang"),p,1,Random.Range(.96f,1.04f),75);
    }
    // The whistle in your ears, louder the longer you are blinded.
    internal void Ringing(float seconds)=>Flat("flash_ring",Mathf.Clamp01(seconds/NightWatch.FlashTime)*.7f);

    // ---- smoke

    // The same cloud for everyone: the puffs follow from the number of the can.
    static float Chance(int seed)
    {
        uint x=(uint)seed*0x9E3779B9u;
        x^=x>>15;x*=0x85EBCA6Bu;x^=x>>13;x*=0xC2B2AE35u;x^=x>>16;
        return x/4294967296f;
    }
    internal static float SmokeStrength(float age)=>
        Mathf.SmoothStep(0,1,age/.9f)*Mathf.SmoothStep(0,1,(NightWatch.SmokeLife-age)/2.4f);

    void DrawSmoke()
    {
        SmokeCover=0;
        if(smokes.Count==0){if(smokeSheet) smokeSheet.enabled=false;return;}
        if(!smokeSheet) BuildSmoke();
        var eye=lens.transform.position;
        int count=0;
        foreach(var s in smokes)
        {
            float strength=SmokeStrength(s.age),grown=1-Mathf.Exp(-s.age*3.2f);
            float inside=1-Mathf.InverseLerp(.62f,1.02f,Vector3.Distance(eye,s.point+Vector3.up)/(NightWatch.SmokeRadius*Mathf.Max(.2f,grown)));
            SmokeCover=Mathf.Max(SmokeCover,inside*strength);
            for(int i=0;i<Puffs;i++)
            {
                int seed=s.id*131+i*7;
                // Spread evenly over the floor, and lower towards the edge.
                float turn=i*2.39996f+Chance(seed)*.6f+s.age*.05f,out01=Mathf.Sqrt((i+.5f)/Puffs);
                float reach=out01*(NightWatch.SmokeRadius-1.05f)*grown;
                float height=Mathf.Lerp(.35f,Mathf.Lerp(2.15f,1.15f,out01),Chance(seed+1))+.07f*Mathf.Sin(s.age*.8f+i);
                puffAt[count]=s.point+new Vector3(Mathf.Cos(turn)*reach,height*grown,Mathf.Sin(turn)*reach);
                puffSize[count]=Mathf.Lerp(2.7f,3.5f,Chance(seed+2))*Mathf.Lerp(.25f,1,grown);
                puffTurn[count]=Chance(seed+3)*6.283f+s.age*(Chance(seed+4)-.5f)*.35f;
                float grey=Mathf.Lerp(.60f,.74f,Chance(seed+5));
                float far=Vector3.Distance(eye,puffAt[count]);
                // A sheet that passes through the eye would flicker. The colour over the screen takes its place.
                puffTint[count]=new Color(grey,grey*1.005f,grey*1.02f,.9f*strength*Mathf.InverseLerp(.35f,1.3f,far));
                puffFar[count]=-far;
                puffOrder[count]=count;
                count++;
            }
        }
        System.Array.Sort(puffFar,puffOrder,0,count);
        Vector3 right=lens.transform.right,up=lens.transform.up;
        for(int k=0;k<puffAt.Length;k++)
        {
            if(k>=count){for(int c=0;c<4;c++) smokeCorner[k*4+c]=eye;continue;}
            int i=puffOrder[k];
            float half=puffSize[i]*.5f,cos=Mathf.Cos(puffTurn[i])*half,sin=Mathf.Sin(puffTurn[i])*half;
            Vector3 a=right*cos+up*sin,b=up*cos-right*sin;
            smokeCorner[k*4]=puffAt[i]-a-b;smokeCorner[k*4+1]=puffAt[i]+a-b;
            smokeCorner[k*4+2]=puffAt[i]-a+b;smokeCorner[k*4+3]=puffAt[i]+a+b;
            for(int c=0;c<4;c++) smokeInk[k*4+c]=puffTint[i];
        }
        smokeMesh.SetVertices(smokeCorner);
        smokeMesh.SetColors(smokeInk);
        smokeSheet.enabled=true;
    }
    void BuildSmoke()
    {
        int n=puffAt.Length;
        smokeCorner=new Vector3[n*4];smokeInk=new Color[n*4];smokeCell=new Vector2[n*4];
        var faces=new int[n*6];
        for(int k=0;k<n;k++)
        {
            smokeCell[k*4]=Vector2.zero;smokeCell[k*4+1]=Vector2.right;smokeCell[k*4+2]=Vector2.up;smokeCell[k*4+3]=Vector2.one;
            int[] corner={0,2,1,1,2,3};
            for(int c=0;c<6;c++) faces[k*6+c]=k*4+corner[c];
        }
        smokeMesh=new Mesh{name="Smoke grenades"};
        smokeMesh.MarkDynamic();
        smokeMesh.SetVertices(smokeCorner);
        smokeMesh.SetUVs(0,smokeCell);
        smokeMesh.SetColors(smokeInk);
        smokeMesh.SetTriangles(faces,0);
        // It is redrawn around the camera every frame, so it is always in view.
        smokeMesh.bounds=new Bounds(Vector3.zero,Vector3.one*2000);
        var sheet=new GameObject("Smoke grenades");
        sheet.transform.SetParent(root,false);
        sheet.AddComponent<MeshFilter>().sharedMesh=smokeMesh;
        smokeSheet=sheet.AddComponent<MeshRenderer>();
        smokeSheet.shadowCastingMode=ShadowCastingMode.Off;
        smokeSheet.receiveShadows=false;
        smokeSheet.sharedMaterial=fx.SmokeMaterial(SmokePuff());
    }
    // Smoother and denser than the puffs of Fx, whose blocks show when a few dozen large ones overlap.
    static Texture2D SmokePuff()
    {
        const int N=128;
        var puff=new Texture2D(N,N,TextureFormat.RGBA32,true,false){name="Smoke puff",wrapMode=TextureWrapMode.Clamp};
        var ink=new Color32[N*N];
        for(int y=0;y<N;y++)
        for(int x=0;x<N;x++)
        {
            float u=(x+.5f)/N*2-1,v=(y+.5f)/N*2-1;
            float billow=Mathf.PerlinNoise(u*2.1f+9,v*2.1f+4)*.6f+Mathf.PerlinNoise(u*5+31,v*5+17)*.4f;
            float edge=Mathf.Clamp01((1-Mathf.Sqrt(u*u+v*v))*1.9f+(billow-.5f)*.5f)*Mathf.Clamp01((1-Mathf.Sqrt(u*u+v*v))*6);
            byte light=(byte)(255*Mathf.Lerp(.80f,1,Mathf.Clamp01(billow+v*.15f)));
            ink[y*N+x]=new Color32(light,light,light,(byte)(255*Mathf.SmoothStep(0,1,edge)));
        }
        puff.SetPixels32(ink);
        puff.Apply(true,true);
        return puff;
    }
}
