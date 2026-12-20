using System.Collections.Generic;
using UnityEngine;

// WS-4: dedicated gun atlas. A 4x4 grid of 256 px tiles (1024 px) holding blued
// steel, parkerized steel, worn aluminium, brushed stainless, walnut, checkered
// walnut, bright and worn brass, the glow strip, dark polymer, glove leather,
// coat cloth, worn steel and rubber. Albedo (sRGB), tangent-space normal and
// metal/smoothness (R = metallic, A = smoothness) are generated once at runtime
// from hash noise, the same way WeatheredMesh builds the cast atlas.
internal static class OplooGunAtlas
{
    public const int Blued=0,Parked=1,Aluminium=2,Stainless=3,Walnut=4,Checkered=5,Brass=6,BrassWorn=7,
        Glow=8,Polymer=9,Leather=10,Sleeve=11,WornSteel=12,Rubber=13,Spare=14,Plain=15;
    const int Size=1024,Tile=256;
    static Material cached;

    // Shared URP Lit material carrying the atlas. `source` is only a fallback when
    // the URP Lit shader cannot be found by name.
    public static Material GunMaterial(Material source)
    {
        if(cached!=null) return cached;
        var albedo=new Color32[Size*Size];
        var normal=new Color32[Size*Size];
        var gloss=new Color32[Size*Size];
        var height=new float[Tile*Tile];
        var metal=new float[Tile*Tile];
        var smooth=new float[Tile*Tile];
        for(int t=0;t<16;t++)
        {
            int tx=(t&3)*Tile, ty=(t>>2)*Tile;
            float strength=1.6f;
            for(int y=0;y<Tile;y++)
            for(int x=0;x<Tile;x++)
            {
                Sample(t,x,y,(x+.5f)/Tile,(y+.5f)/Tile,out Color colour,out float h,out float m,out float s,out float r);
                int i=y*Tile+x;
                height[i]=h;metal[i]=m;smooth[i]=s;strength=r;
                colour.a=1f;
                albedo[(ty+y)*Size+tx+x]=colour;
            }
            for(int y=0;y<Tile;y++)
            for(int x=0;x<Tile;x++)
            {
                int xm=x>0?x-1:Tile-1, xp=x<Tile-1?x+1:0, ym=y>0?y-1:Tile-1, yp=y<Tile-1?y+1:0;
                float dx=(height[y*Tile+xp]-height[y*Tile+xm])*strength*2.4f;
                float dy=(height[yp*Tile+x]-height[ym*Tile+x])*strength*2.4f;
                var n=new Vector3(-dx,-dy,1f).normalized;
                int i=(ty+y)*Size+tx+x;
                normal[i]=new Color32((byte)Mathf.Clamp(n.x*127.5f+127.5f,0f,255f),
                    (byte)Mathf.Clamp(n.y*127.5f+127.5f,0f,255f),(byte)Mathf.Clamp(n.z*127.5f+127.5f,0f,255f),255);
                gloss[i]=new Color32((byte)(Mathf.Clamp01(metal[y*Tile+x])*255f),0,0,
                    (byte)(Mathf.Clamp01(smooth[y*Tile+x])*255f));
            }
        }
        var texAlbedo=new Texture2D(Size,Size,TextureFormat.RGBA32,true,false){
            name="Oploo gun albedo",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=8};
        texAlbedo.SetPixels32(albedo);texAlbedo.Apply(true,true);
        var texNormal=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true){
            name="Oploo gun normal",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=8};
        texNormal.SetPixels32(normal);texNormal.Apply(true,true);
        var texGloss=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true){
            name="Oploo gun metal-smoothness",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=8};
        texGloss.SetPixels32(gloss);texGloss.Apply(true,true);
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        var mat=lit!=null?new Material(lit):new Material(source);
        mat.name="Oploo gun atlas";
        mat.color=Color.white;
        mat.mainTexture=texAlbedo;
        mat.mainTextureScale=Vector2.one;
        mat.mainTextureOffset=Vector2.zero;
        mat.SetTexture("_BaseMap",texAlbedo);
        mat.SetColor("_BaseColor",Color.white);
        mat.SetTexture("_BumpMap",texNormal);
        mat.SetFloat("_BumpScale",1.05f);
        mat.SetTexture("_MetallicGlossMap",texGloss);
        mat.SetFloat("_Metallic",1f);
        mat.SetFloat("_Smoothness",1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        cached=mat;
        return mat;
    }

    // Projects every vertex of a loaded gun mesh onto its atlas tile (planar
    // projection along the dominant axis of the vertex normal) and rebuilds the
    // tangents the normal map needs. The tile per vertex comes from the OBJ's
    // neutral UV marker (u = (tile + .5) / 16 written by make_guns.py, so a V flip
    // cannot hurt it); when the marker is missing the submesh's fallback tile is
    // used. The mesh must be an instance copy.
    public static void RewriteUv(Mesh mesh,int[] tiles)
    {
        var verts=mesh.vertices;
        var norms=mesh.normals;
        var marker=mesh.uv;
        bool marked=marker!=null && marker.Length==verts.Length;
        int count=verts.Length;
        var uv=new Vector2[count];
        var done=new bool[count];
        int subs=Mathf.Min(mesh.subMeshCount,tiles.Length);
        for(int s=0;s<subs;s++)
        {
            var indices=mesh.GetTriangles(s);
            for(int k=0;k<indices.Length;k++)
            {
                int i=indices[k];
                if(done[i]) continue;
                done[i]=true;
                int tile=marked?Mathf.Clamp((int)(marker[i].x*16f),0,15):tiles[s];
                int tx=tile&3, ty=tile>>2;
                Vector3 p=verts[i];
                Vector3 n=i<norms.Length?norms[i]:Vector3.forward;
                float ax=Mathf.Abs(n.x),ay=Mathf.Abs(n.y),az=Mathf.Abs(n.z);
                float u,v;
                if(az>=ax && az>=ay){ u=p.x; v=p.y; }
                else if(ay>=ax){ u=p.z; v=p.x; }
                else { u=p.z; v=p.y; }
                const float density=9f, pad=.06f, span=.88f;
                float fu=u*density-Mathf.Floor(u*density), fv=v*density-Mathf.Floor(v*density);
                uv[i]=new Vector2(((tx+pad+span*fu)*.25f),((ty+pad+span*fv)*.25f));
            }
        }
        mesh.uv=uv;
        mesh.RecalculateTangents();
    }

    static float Hash(int x,int y,int seed)
    {
        unchecked
        {
            uint h=(uint)(x*374761393+y*668265263+seed*1274126177);
            h=(h^(h>>13))*1274126177u;
            h^=h>>16;
            return (h&0xFFFFFF)/16777215f;
        }
    }

    static float Value(float x,float y,int px,int py,int seed)
    {
        int x0=Mathf.FloorToInt(x),y0=Mathf.FloorToInt(y);
        float fx=x-x0,fy=y-y0;
        fx=fx*fx*(3f-2f*fx);fy=fy*fy*(3f-2f*fy);
        int xa=((x0%px)+px)%px,xb=(xa+1)%px;
        int ya=((y0%py)+py)%py,yb=(ya+1)%py;
        float a=Hash(xa,ya,seed),b=Hash(xb,ya,seed),c=Hash(xa,yb,seed),d=Hash(xb,yb,seed);
        return Mathf.Lerp(Mathf.Lerp(a,b,fx),Mathf.Lerp(c,d,fx),fy);
    }

    // One atlas pixel: albedo, height (0..1 for the normal pass), metallic,
    // smoothness and the relief strength of the tile's normal map.
    static void Sample(int tile,int px,int py,float u,float v,out Color alb,out float h,out float metal,out float smooth,out float relief)
    {
        alb=new Color(.45f,.45f,.45f,1f);h=.5f;metal=0f;smooth=.35f;relief=1.6f;
        switch(tile)
        {
            case Blued:
            {
                float n1=Value(u*4,v*4,4,4,11),n2=Value(u*5,v*48,5,48,12),n3=Value(u*28,v*28,28,28,13);
                float tone=.80f+.28f*n1+.14f*n2+.07f*(n3-.5f);
                float wear=Mathf.SmoothStep(.60f,.86f,n1*.72f+n2*.28f);
                // Lifted out of near-black: blued steel sat at .145/.162/.192 with 95% metal, so it
                // only showed sky reflections and read as a silhouette at night. More albedo, a
                // little less metal and more smoothness lets the bevels and serrations catch lamps.
                alb=new Color(.205f*tone,.225f*tone,.265f*tone,1f);
                alb=Color.Lerp(alb,new Color(.45f,.47f,.51f,1f),wear*.5f);
                h=.5f+.18f*n2+.10f*(n3-.5f)-.12f*wear;
                metal=.86f;smooth=.65f+.12f*n2-.16f*wear;relief=1.3f;
                break;
            }
            case Parked:
            {
                float n1=Value(u*5,v*5,5,5,21),n2=Value(u*40,v*40,40,40,22),n3=Value(u*16,v*16,16,16,23);
                float tone=.84f+.24f*n1+.14f*(n2-.5f)+.08f*(n3-.5f);
                alb=new Color(.245f*tone,.255f*tone,.250f*tone,1f);
                h=.5f+.30f*(n2-.5f)+.22f*(n3-.5f);
                metal=.62f;smooth=.33f+.10f*n2+.05f*n1;relief=2.1f;
                break;
            }
            case Aluminium:
            {
                float n1=Value(u*4,v*4,4,4,31),n2=Value(u*3,v*56,3,56,32),n3=Value(u*30,v*30,30,30,33);
                float tone=.86f+.18f*n1+.10f*(n2-.5f)+.06f*(n3-.5f);
                float scuff=Mathf.SmoothStep(.74f,.92f,Value(u*9,v*9,9,9,34));
                alb=new Color(.56f*tone,.57f*tone,.585f*tone,1f);
                alb=Color.Lerp(alb,new Color(.74f,.75f,.76f,1f),scuff*.55f);
                h=.5f+.22f*(n2-.5f)+.10f*(n3-.5f)-.10f*scuff;
                metal=.92f;smooth=.46f+.12f*n2-.14f*scuff;relief=1.5f;
                break;
            }
            case Stainless:
            {
                float n1=Value(u*3,v*3,3,3,41),n2=Value(u*2,v*64,2,64,42),n3=Value(u*24,v*24,24,24,43);
                float tone=.88f+.12f*n1+.08f*(n2-.5f);
                alb=new Color(.67f*tone,.68f*tone,.70f*tone,1f);
                h=.5f+.28f*(n2-.5f)+.08f*(n3-.5f);
                metal=.96f;smooth=.66f+.12f*n2-.08f*n3;relief=1.4f;
                break;
            }
            case Walnut:
            {
                float drift=Value(u*2,v*2,2,2,51),warp=Value(u*6,v*2,6,2,52),fine=Value(u*40,v*24,40,24,53);
                float rings=.5f+.5f*Mathf.Sin((v*5f+drift*2.2f+.45f*warp)*6.2831853f);
                float streak=.65f+.35f*Value(u*3,v*14,3,14,54);
                float tone=.80f+.16f*drift+.10f*(fine-.5f);
                var dark=new Color(.23f,.115f,.06f,1f);
                var light=new Color(.50f,.29f,.155f,1f);
                alb=Color.Lerp(dark,light,Mathf.Clamp01(.30f+.55f*rings*streak))*(tone*1.05f);
                alb.a=1f;
                h=.5f+.24f*(rings-.5f)*streak+.12f*(fine-.5f);
                metal=0f;smooth=.34f+.10f*rings+.05f*fine;relief=1.7f;
                break;
            }
            case Checkered:
            {
                float n1=Value(u*3,v*3,3,3,61);
                float d=Mathf.Abs(Mathf.Sin((u+v)*Mathf.PI*16f)*Mathf.Sin((u-v)*Mathf.PI*16f));
                float tone=.78f+.24f*n1;
                var groove=new Color(.105f,.06f,.035f,1f);
                var tip=new Color(.34f,.20f,.115f,1f);
                alb=Color.Lerp(groove,tip,Mathf.Clamp01(d*1.25f))*(tone*1.05f);
                alb.a=1f;
                h=.25f+.55f*d;
                metal=0f;smooth=.26f+.10f*d;relief=3.1f;
                break;
            }
            case Brass:
            {
                float n1=Value(u*4,v*4,4,4,71),n2=Value(u*20,v*20,20,20,72),n3=Value(u*5,v*5,5,5,73);
                float tarnish=Mathf.SmoothStep(.70f,.92f,n3);
                float tone=.90f+.12f*n1+.06f*(n2-.5f);
                alb=new Color(.74f,.57f,.25f,1f)*tone;
                alb=Color.Lerp(alb,new Color(.40f,.30f,.13f,1f),tarnish*.6f);
                alb.a=1f;
                h=.5f+.12f*(n2-.5f)-.1f*tarnish;
                metal=1f;smooth=.72f+.08f*n2-.28f*tarnish;relief=1.1f;
                break;
            }
            case BrassWorn:
            {
                float n1=Value(u*5,v*5,5,5,81),n2=Value(u*22,v*22,22,22,82);
                float tone=.84f+.2f*n1+.08f*(n2-.5f);
                alb=new Color(.50f,.385f,.175f,1f)*tone;
                alb.a=1f;
                h=.5f+.16f*(n2-.5f);
                metal=1f;smooth=.48f+.10f*n2;relief=1.4f;
                break;
            }
            case Glow:
            {
                float n=Value(u*8,v*8,8,8,91);
                alb=new Color(.92f,.80f,.62f,1f)*(.9f+.1f*n);
                h=.5f;smooth=.5f;metal=0f;relief=1f;
                break;
            }
            case Polymer:
            {
                float n1=Value(u*5,v*5,5,5,101),n2=Value(u*46,v*46,46,46,102),n3=Value(u*12,v*12,12,12,103);
                float tone=.86f+.22f*n1+.16f*(n2-.5f);
                alb=new Color(.140f*tone,.148f*tone,.165f*tone,1f);
                h=.5f+.36f*(n2-.5f)+.16f*(n3-.5f);
                metal=0f;smooth=.34f+.09f*n1+.05f*n2;relief=2.3f;
                break;
            }
            case Leather:
            {
                float n1=Value(u*3,v*3,3,3,111),n2=Value(u*24,v*24,24,24,112),n3=Value(u*9,v*9,9,9,113);
                float tone=.74f+.34f*n1+.18f*(n2-.5f);
                alb=new Color(.148f,.108f,.084f,1f)*tone;
                alb.a=1f;
                h=.5f+.26f*(n1-.5f)+.20f*(n3-.5f)+.16f*(n2-.5f);
                metal=0f;smooth=.30f+.12f*(1f-n2);relief=2.4f;
                break;
            }
            case Sleeve:
            {
                float n1=Value(u*4,v*4,4,4,121),n2=Value(u*9,v*9,9,9,122);
                float weave=((px+py)&3)==0?.90f:((px&1)==0?1.02f:1f);
                float tone=(.84f+.22f*n1+.10f*(n2-.5f))*weave;
                alb=new Color(.125f,.150f,.205f,1f)*tone;
                alb.a=1f;
                h=.5f+.18f*(weave-.96f)+.14f*(n1-.5f);
                metal=0f;smooth=.10f+.05f*n1;relief=2.0f;
                break;
            }
            case WornSteel:
            {
                float n1=Value(u*5,v*5,5,5,131),n2=Value(u*3,v*52,3,52,132),n3=Value(u*30,v*30,30,30,133);
                float tone=.84f+.16f*n1+.12f*(n2-.5f);
                alb=new Color(.40f*tone,.42f*tone,.45f*tone,1f);
                alb=Color.Lerp(alb,new Color(.62f,.64f,.66f,1f),Mathf.SmoothStep(.72f,.9f,n1)*.5f);
                h=.5f+.20f*(n2-.5f)+.08f*(n3-.5f);
                metal=.95f;smooth=.40f+.12f*n2;relief=1.5f;
                break;
            }
            case Rubber:
            {
                float n1=Value(u*8,v*8,8,8,141),n2=Value(u*40,v*40,40,40,142);
                alb=new Color(.078f,.078f,.086f,1f)*(.9f+.25f*n1);
                h=.5f+.24f*(n2-.5f)+.10f*(n1-.5f);
                metal=0f;smooth=.21f+.06f*n1;relief=2.2f;
                break;
            }
            default:
            {
                float n1=Value(u*6,v*6,6,6,151),n2=Value(u*24,v*24,24,24,152);
                float tone=.82f+.24f*n1+.10f*(n2-.5f);
                alb=new Color(.42f*tone,.42f*tone,.43f*tone,1f);
                h=.5f+.18f*(n2-.5f);metal=.6f;smooth=.4f;relief=1.4f;
                break;
            }
        }
    }
}

// Lofted tube accumulator for the gloved hands/sleeves. Ring frames follow the
// tube path; UVs land in one atlas tile so the hands share the gun material.
internal sealed class GunLimb
{
    readonly List<Vector3> verts=new();
    readonly List<Vector3> normals=new();
    readonly List<Vector2> uvs=new();
    readonly List<int> tris=new();

    // radii = half-width along the ring's right axis, upRadii (optional) = half-height
    // along its up axis; both default to `radii`.
    public void Tube(Vector3[] path,float[] radii,float[] upRadii,int sides,int tile)
    {
        int start=verts.Count;
        int rings=path.Length;
        int tx=tile&3,ty=tile>>2;
        const float pad=.07f,span=.86f;
        var prevRight=Vector3.right;
        for(int i=0;i<rings;i++)
        {
            Vector3 tan=i==0?path[1]-path[0]:i==rings-1?path[i]-path[i-1]:path[i+1]-path[i-1];
            if(tan.sqrMagnitude<1e-10f) tan=Vector3.forward;
            tan.Normalize();
            Vector3 up=Mathf.Abs(tan.y)>.9f?Vector3.forward:Vector3.up;
            Vector3 right=Vector3.Cross(up,tan).normalized;
            up=Vector3.Cross(tan,right).normalized;
            if(i>0 && Vector3.Dot(right,prevRight)<0f){ right=-right; up=-up; }
            prevRight=right;
            float rx=radii[i],ry=upRadii!=null?upRadii[i]:radii[i];
            float vv=pad+span*(rings>1?i/(float)(rings-1):0f);
            for(int k=0;k<sides;k++)
            {
                float a=k*2f*Mathf.PI/sides;
                Vector3 circle=right*Mathf.Cos(a)*rx+up*Mathf.Sin(a)*ry;
                Vector3 dir=(circle).sqrMagnitude>1e-12f?circle.normalized:right;
                verts.Add(path[i]+circle);
                normals.Add(dir);
                uvs.Add(new Vector2((tx+pad+span*(k/(float)sides))*.25f,(ty+vv)*.25f));
            }
        }
        for(int i=0;i<rings-1;i++)
        for(int k=0;k<sides;k++)
        {
            int k1=(k+1)%sides;
            int a=start+i*sides+k,b=start+i*sides+k1,c=start+(i+1)*sides+k,d=start+(i+1)*sides+k1;
            tris.Add(a);tris.Add(b);tris.Add(c);
            tris.Add(b);tris.Add(d);tris.Add(c);
        }
        for(int e=0;e<2;e++)
        {
            int ring=e==0?0:rings-1;
            Vector3 centre=Vector3.zero;
            for(int k=0;k<sides;k++) centre+=verts[start+ring*sides+k];
            centre/=sides;
            Vector3 nrm=(e==0?path[0]-path[1]:path[rings-1]-path[rings-2]).normalized;
            int ci=verts.Count;
            verts.Add(centre);
            normals.Add(nrm);
            uvs.Add(new Vector2((tx+pad+span*.5f)*.25f,(ty+pad+span*(e==0?.1f:.9f))*.25f));
            for(int k=0;k<sides;k++)
            {
                int k1=(k+1)%sides;
                int a=start+ring*sides+k,b=start+ring*sides+k1;
                if(e==0){ tris.Add(ci);tris.Add(b);tris.Add(a); }
                else { tris.Add(ci);tris.Add(a);tris.Add(b); }
            }
        }
    }

    // Flat quad facing Cross(right,up), UV 0..1 over the quad.
    public void Quad(Vector3 centre,Vector3 right,Vector3 up,float halfU,float halfV,int tile)
    {
        right=right.normalized*halfU;
        up=up.normalized*halfV;
        int start=verts.Count;
        Vector3 nrm=Vector3.Cross(right,up).normalized;
        float tx=(tile&3)*.25f,ty=(tile>>2)*.25f;
        verts.Add(centre-right-up);verts.Add(centre+right-up);verts.Add(centre+right+up);verts.Add(centre-right+up);
        for(int i=0;i<4;i++) normals.Add(nrm);
        uvs.Add(new Vector2(tx+.02f,ty+.02f));uvs.Add(new Vector2(tx+.23f,ty+.02f));
        uvs.Add(new Vector2(tx+.23f,ty+.23f));uvs.Add(new Vector2(tx+.02f,ty+.23f));
        tris.Add(start);tris.Add(start+1);tris.Add(start+2);
        tris.Add(start);tris.Add(start+2);tris.Add(start+3);
    }

    public Mesh Build(string name)
    {
        var mesh=new Mesh{name=name};
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uvs);
        mesh.SetTriangles(tris,0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}
