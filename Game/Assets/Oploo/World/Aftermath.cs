using UnityEngine;
using System.Collections.Generic;

// Static dressing has no colliders. The original surveyed geometry still owns navigation.
internal sealed class Aftermath
{
    readonly GameObject root=new("Aftermath");
    readonly Light[] pools=new Light[3];
    readonly Mesh ash;
    // Only the two nearby, permanent wrecks get individual flying embers.
    const int EmbersPerFire=14, SparksPerFire=5, FireflyCount=110;
    const int PerFire=EmbersPerFire+SparksPerFire, Count=2*PerFire+FireflyCount;
    // Habitats for fireflies: x min, x max, z min, z max. All outdoors, clear of the indoor boxes.
    //   east garden (House.cs: hedge to x 45.5, south hedge z -27.5)
    //   south lawn outside the kitchen (House.cs grass strip x 19.35..27.35, z -27.4..-22.4)
    //   front verge between Grotestraat and the porch
    //   graveyard in both worlds: survey position (churchyard fence x 65..86, z 141..169 from
    //   Editor/ChurchRooms.cs) and the compact village position after CompactVillage.Shift
    //   (-11, 0, -110): fence x 54..75, z 31..59, memorials x 58..68.5, z 37..48.5.
    static readonly Vector4[] Habitats=
    {
        new(28.4f,45.2f,-27.2f,-14.2f),new(19.6f,27.2f,-27.3f,-22.5f),new(1.6f,8.8f,-33f,-8f),
        new(66.2f,85.2f,143.2f,167.5f),new(56.2f,74.2f,33.2f,57.2f)
    };

    // Indoor boxes, verified against the generators: nothing (ember, spark, trinket) may appear
    // inside them.
    // House rooms (Editor/House.cs): living room x 9.27..19.25, z -27.45..-14.95; kitchen
    // x 19.25..27.36, z -22.24..-13.6; ceiling at 3.1, roof above.
    const float HouseWest=9.2f, HouseSplit=19.3f, HouseEast=27.45f, HouseEave=3.6f;
    const float LivingSouth=-27.55f, LivingNorth=-14.9f, KitchenSouth=-22.3f, KitchenNorth=-13.55f;
    // Church nave and tower in its oriented frame (NightWatch.ChurchOrigin/Nave/Aisle):
    // OpenChurch keeps a from -2.03 to 35.2, walls at +-5.31, trusses at 9.3. The survey
    // (walk/menu) world keeps the church at SurveyChurch (29.9, 0, 143.02), the compact
    // village at ChurchOrigin (18.9, 0, 33.02); both are checked.
    const float NaveRear=-2.2f, NaveFront=35.6f, NaveHalfWidth=5.6f, NaveTrusses=9.5f;
    static readonly Vector3 SurveyNaveOrigin=new(29.9f,0,143.02f);
    // Mill ground floor (Editor/MillInterior.cs): octagon radius 3.93 round (-42.35, 0, -58.1),
    // wall plate at 2.52.
    static readonly Vector3 MillCentre=new(-42.35f,0,-58.1f);
    const float MillRadius=4.0f, MillCeiling=2.7f;

    readonly Vector3[] seeds=new Vector3[Count],corners=new Vector3[Count*4],homes=new Vector3[FireflyCount];
    readonly Color[] tint=new Color[Count*4];

    internal static bool Indoor(Vector3 p)
    {
        if(NightWatch.InsideHall(p)) return true;
        if(p.y<HouseEave)
        {
            if(p.x>HouseWest && p.x<HouseSplit && p.z>LivingSouth && p.z<LivingNorth) return true;
            if(p.x>=HouseSplit && p.x<HouseEast && p.z>KitchenSouth && p.z<KitchenNorth) return true;
        }
        else if(Upstairs.Inside(p) && p.y<Upstairs.Ceiling && !Upstairs.Exposed(p)) return true;
        if(p.y<NaveTrusses)
        {
            var d=p-NightWatch.ChurchOrigin;
            float a=Vector3.Dot(d,NightWatch.Nave), c=Vector3.Dot(d,NightWatch.Aisle);
            if(a>NaveRear && a<NaveFront && c>-NaveHalfWidth && c<NaveHalfWidth) return true;
            d=p-SurveyNaveOrigin;
            a=Vector3.Dot(d,NightWatch.Nave); c=Vector3.Dot(d,NightWatch.Aisle);
            if(a>NaveRear && a<NaveFront && c>-NaveHalfWidth && c<NaveHalfWidth) return true;
        }
        if(p.y<MillCeiling)
        {
            var m=Quaternion.Inverse(NightWatch.MillRotation)*(p-MillCentre);
            if(m.x>-MillRadius && m.x<MillRadius && m.z>-MillRadius && m.z<MillRadius) return true;
        }
        return false;
    }

    // The same rooms for OplooPlain, which has no shadows to keep the sun out of them. Per room the
    // middle and the direction of its length, then half its length, half its width, its height and,
    // for the eight sides of the mill, how far the corners are cut.
    // Last the share of the daylight inside: the tall church windows let in much more than the others.
    internal static void ShareRooms()
    {
        var place=new Vector4[7];
        var size=new Vector4[7];
        var day=new float[7];
        Vector4[] x=new Vector4[2],z=new Vector4[2],wide=new Vector4[2],deep=new Vector4[2];
        wide[1].w=deep[1].w=-1e6f;
        int used=0;
        void Room(Vector3 centre,Vector3 along,float length,float width,float height,float corner=999,float light=.75f)
        {
            place[used]=new(centre.x,centre.z,along.x,along.z);
            day[used]=light;
            // The same room in a box that is not turned.
            float a=Mathf.Abs(along.x),b=Mathf.Abs(along.z);
            x[used/4][used%4]=centre.x;
            z[used/4][used%4]=centre.z;
            wide[used/4][used%4]=a*length+b*width;
            deep[used/4][used%4]=b*length+a*width;
            size[used++]=new(length,width,height,corner);
        }
        void Box(float west,float east,float south,float north,float height=HouseEave)
            =>Room(new((west+east)*.5f,0,(south+north)*.5f),Vector3.right,(east-west)*.5f,(north-south)*.5f,height);
        Box(HouseWest,HouseSplit,LivingSouth,LivingNorth,Upstairs.Ceiling);
        Box(HouseSplit,HouseEast,KitchenSouth,KitchenNorth);
        foreach(var church in new[]{NightWatch.ChurchOrigin,SurveyNaveOrigin})
            Room(church+NightWatch.Nave*((NaveRear+NaveFront)*.5f),NightWatch.Nave,(NaveFront-NaveRear)*.5f,NaveHalfWidth,NaveTrusses,light:1.25f);
        Room(MillCentre,NightWatch.MillRotation*Vector3.right,MillRadius,MillRadius,MillCeiling,MillRadius*1.38f);
        foreach(var hall in new[]{NightWatch.SurveyHall,NightWatch.SurveyHall+CompactVillage.Shift})
            Room(hall-NightWatch.HallFront*2.75f,NightWatch.HallFront,2.85f,6.85f,3.8f);
        Shader.SetGlobalVectorArray("_OplooRoomPlace",place);
        Shader.SetGlobalVectorArray("_OplooRoomSize",size);
        Shader.SetGlobalFloatArray("_OplooRoomDay",day);
        Shader.SetGlobalVectorArray("_OplooRoomsX",x);
        Shader.SetGlobalVectorArray("_OplooRoomsZ",z);
        Shader.SetGlobalVectorArray("_OplooRoomsWide",wide);
        Shader.SetGlobalVectorArray("_OplooRoomsDeep",deep);
        // The sun does shine through the broken corner of the second floor.
        Shader.SetGlobalVector("_OplooRuin",new(Upstairs.West,Upstairs.South,Upstairs.East,Upstairs.North));
        Shader.SetGlobalVector("_OplooRuinRise",new(Upstairs.Floor,Upstairs.Stub,Upstairs.Ceiling,Upstairs.Slant));
        Shader.SetGlobalFloat("_OplooRuinBreak",Upstairs.Break);
    }

    readonly Rainfall weather;
    // The four repairable house windows share these planks with exploration.
    readonly Dictionary<float,Transform[]> houseBoards=new();
    public bool TryBoards(NightWatch.Breach opening,out Transform[] boards)
    {
        boards=null;
        return (opening.area=="House" || opening.area=="Kitchen") &&
            houseBoards.TryGetValue(opening.point.x,out boards);
    }
    public Aftermath(Material source,Camera camera)
    {
        weather=new Rainfall(root.transform,camera);
        var random=new System.Random(35);
        float R(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var triangles=new List<int>();
        void Block(Vector3 p,Vector3 size,Quaternion rotation,int tile)
        {
            void Face(Vector3 normal,Vector3 right,Vector3 up)
            {
                int first=vertices.Count;
                for(int i=0;i<4;i++)
                {
                    float x=i%2,y=i/2;
                    vertices.Add(p+rotation*Vector3.Scale(size,normal*.5f+right*(x-.5f)+up*(y-.5f)));
                    uv.Add(new Vector2(tile%4+.05f+.9f*x,tile/4+.05f+.9f*y)*.25f);
                }
                triangles.AddRange(new[]{first,first+1,first+2,first+2,first+1,first+3});
            }
            for(int s=-1;s<=1;s+=2)
            {
                Face(Vector3.forward*s,Vector3.right*s,Vector3.up);
                Face(Vector3.right*s,Vector3.back*s,Vector3.up);
                Face(Vector3.up*s,Vector3.right*s,Vector3.back);
            }
        }
        // Sixteen tiles of worn wood, dirt and paper.
        Texture2D Debris(string map)=>Resources.Load<Texture2D>("Atlases/Debris_"+map);
        var wood=new Material(source){color=Color.white,mainTexture=Debris("albedo"),mainTextureScale=Vector2.one,mainTextureOffset=Vector2.zero};
        wood.SetTexture("_BumpMap",Debris("normal"));
        wood.SetFloat("_BumpScale",.85f);
        wood.SetTexture("_MetallicGlossMap",Debris("gloss"));
        wood.SetFloat("_Smoothness",.16f);
        wood.EnableKeyword("_NORMALMAP");
        wood.EnableKeyword("_METALLICSPECGLOSSMAP");
        void FinishMesh(GameObject obj)
        {
            var mesh=new Mesh{name=obj.name};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=wood;
            vertices.Clear();uv.Clear();triangles.Clear();
        }
        // Keep the original grain, nail heads and deterministic angles. Each
        // board has its own pivot so damage can remove the entire piece.
        foreach(float x in new[]{11.45f,14.3f,17.1f,21.6f,24.7f})
        {
            var boards=houseBoards[x]=new Transform[3];
            float z=x<19?-27.42f:-22.23f;
            for(int j=0;j<3;j++)
            {
                var plank=boards[j]=new GameObject("Weathered plank").transform;
                plank.SetParent(root.transform,false);
                plank.localPosition=new(x,1.05f+j*.52f,z+.27f+j*.045f);
                plank.localRotation=Quaternion.Euler(0,0,R(-17,17));
                Block(Vector3.zero,new(2.42f,R(.13f,.23f),.044f),Quaternion.identity,j);
                for(int s=-1;s<=1;s+=2)
                    Block(new Vector3(s*1.065f,0,.026f),new(.025f,.025f,.01f),Quaternion.identity,4);
                FinishMesh(plank.gameObject);
            }
        }
        float Gutter(float z,int side)=>WatchView.GrotestraatX(z)+side*(2.95f-.5f*Mathf.Pow(R(0,1),2));
        for(int i=0;i<490;i++)
        {
            bool indoor=i<120;
            float z=indoor?R(-20.6f,-15.4f):R(-42,30);
            // Outside the wind has swept most of it into the gutters.
            float x=indoor?R(9.6f,18.9f):i%5==0?R(-4,7):Gutter(z,i%2==0?-1:1);
            float a=R(.02f,.135f);
            Block(new(x,indoor?.078f:.047f,z),new(a,R(.008f,.041f),a*.68f),
                Quaternion.Euler(R(-18,18),R(0,360),R(-18,18)),random.Next(8));
        }
        for(int i=0;i<28;i++)
        {
            float x=R(10,18);
            Block(new(x,.089f,-18.5f+R(-2.2f,2.2f)),new(.154f,.003f,.214f),Quaternion.Euler(0,R(-170,170),0),8+i%2);
        }
        // Split timber edging around the entrance.
        for(int s=-1;s<=1;s+=2)
        {
            float z=-18.77f+s*.75f;
            // Keep the broken edging on the exterior face so it does not protrude through the interior wainscot.
            Block(new(9.06f,1.27f,z),new(.09f,2.53f,.126f),Quaternion.identity,1);
            for(int i=0;i<3;i++)
                Block(new(9.10f,1.1f+.24f*i,z+s*R(.12f,.33f)),new(.047f,.105f,.58f),Quaternion.Euler(R(-32,32),0,0),i);
        }
        // The patio cable is fixed to the kitchen and the old tree.
        for(int i=1;i<=16;i++)
        {
            var a=Rainfall.Cable(i-1);
            var b=Rainfall.Cable(i);
            Block((a+b)*.5f,new((b-a).magnitude,.018f,.018f),Quaternion.FromToRotation(Vector3.right,b-a),4);
            if(i==16) break;
            Block(b-Vector3.up*.039f,new(.05f,.08f,.05f),Quaternion.identity,4);
            Block(b-Vector3.up*.098f,new(.062f,.072f,.062f),Quaternion.identity,10);
        }
        for(int i=0;i<48;i++)
        {
            float z=R(-37,18);
            var c=new Vector3(i%4==0?R(-1,4):Gutter(z,i%2==0?-1:1),.051f,z);
            var rot=Quaternion.Euler(0,R(0,360),0);
            Block(c,new(.29f,.003f,.38f),rot,8);
            Block(c+rot*new Vector3(0,.003f,.12f),new(.25f,.002f,.044f),rot,4);
            for(int j=0;j<4;j++)
                Block(c+rot*new Vector3(-.06f,.003f,.051f-j*.038f),new(.108f,.002f,.013f),rot,7);
        }
        FinishMesh(root);
        Vector3[] positions={new(10.2f,1.32f,-17.35f),new(6,.9f,-20),new(30,1.36f,-20)};
        for(int i=0;i<pools.Length;i++)
        {
            var l=pools[i]=new GameObject("Warm fill").AddComponent<Light>();
            l.transform.SetParent(root.transform,false);
            l.transform.position=positions[i];
            l.range=i==0?4.7f:8;
            l.color=new Color(1,.38f,.12f);
            l.shadows=LightShadows.None;
        }
        // Fire embers and sparks above the nearby fires, plus fireflies in the night gardens.
        for(int i=0;i<Count;i++) seeds[i]=new Vector3(R(-1,1),R(0,1),R(-1,1));
        for(int j=0;j<FireflyCount;j++)
        {
            var patch=Habitats[j%Habitats.Length];
            var home=new Vector3(R(patch.x,patch.y),R(.35f,1.9f),R(patch.z,patch.w));
            if(Indoor(home)) home.y=-1;
            homes[j]=home;
        }
        var flecks=new GameObject("Embers and fireflies");
        flecks.transform.SetParent(root.transform,false);
        ash=flecks.AddComponent<MeshFilter>().mesh;
        ash.MarkDynamic();
        var emberShader=Resources.Load<Shader>("OplooEmber");
        var renderer=flecks.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=new Material(emberShader!=null?emberShader:source.shader);
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var cornersUV=new Vector2[Count*4];
        var data=new Vector4[Count*4];
        var indices=new int[Count*6];
        for(int i=0;i<Count;i++)
        {
            int k=i*4,t=i*6;
            float kind=i>=2*PerFire?1:i%PerFire<EmbersPerFire?0:2;
            cornersUV[k]=new(-1,-1);cornersUV[k+1]=new(1,-1);cornersUV[k+2]=new(-1,1);cornersUV[k+3]=new(1,1);
            for(int j=0;j<4;j++)
            {
                data[k+j]=new Vector4(kind,seeds[i].x,0,0);
                tint[k+j]=new Color(1,1,1,0);
            }
            indices[t]=k;indices[t+1]=k+2;indices[t+2]=k+1;
            indices[t+3]=k+1;indices[t+4]=k+2;indices[t+5]=k+3;
        }
        ash.SetVertices(corners);
        ash.SetUVs(0,cornersUV);
        ash.SetUVs(1,data);
        ash.SetColors(tint);
        ash.SetTriangles(indices,0);
        ash.bounds=new Bounds(new Vector3(16,6,20),new Vector3(150,40,320));
    }

    public float Dusk {get;set;}=1;
    public void Show(bool visible)=>root.SetActive(visible);

    void Place(int i,Vector3 c,float halfWidth,float halfHeight,float bright,Vector3 right,Vector3 up)
    {
        int k=i*4;
        if(bright<=.004f)
        {
            corners[k]=corners[k+1]=corners[k+2]=corners[k+3]=c;
            return;
        }
        var a=right*halfWidth;
        var b=up*halfHeight;
        corners[k]=c-a-b;corners[k+1]=c+a-b;
        corners[k+2]=c-a+b;corners[k+3]=c+a+b;
        var t=new Color(1,1,1,bright);
        tint[k]=t;tint[k+1]=t;tint[k+2]=t;tint[k+3]=t;
    }

    public void Animate(Transform view,float time)
    {
        if(!root.activeSelf) return;
        weather.Animate(time,Dusk);
        for(int i=0;i<pools.Length;i++)
            pools[i].intensity=Dusk*(i==0?1.7f:5)*(.76f+.12f*Mathf.Sin(7*time+i)+.09f*Mathf.Sin(18*time+i));
        var right=view.right;
        var up=view.up;
        int at=0;
        // Embers: rise from a narrow volume over each fire, cooling and swaying as they climb.
        for(int f=0;f<2;f++)
        {
            var fire=WatchView.Bonnet(f);
            for(int j=0;j<EmbersPerFire;j++,at++)
            {
                var seed=seeds[at];
                float life=1.3f+.9f*seed.y;
                float age=Mathf.Repeat(seed.x*.5f+.5f+time/life,1);
                float spread=.21f+.24f*age;
                var c=fire+new Vector3(seed.x*spread,.08f+age*(.85f+.45f*age)*(1.2f+.5f*seed.z),seed.z*spread);
                c.x+=.14f*Mathf.Sin(time*2.3f+seed.z*17)*age;
                c.z+=.10f*Mathf.Cos(time*1.9f+seed.x*13)*age;
                float bright=Mathf.Sin(age*Mathf.PI);
                bright*=bright*(.55f+.45f*Mathf.Sin(time*14f+seed.x*31f));
                float size=(.011f+.008f*seed.y)*(1f-.55f*age);
                Place(at,c,size,size,bright*(1f-age*.55f)*Dusk,right,up);
            }
            // Sparks: thrown up out of the flames, weak gravity (-0.2 m/s2) and a noise wander.
            for(int j=0;j<SparksPerFire;j++,at++)
            {
                var seed=seeds[at];
                float life=.65f+.75f*seed.y;
                float age=Mathf.Repeat(seed.x*.5f+.5f+time/life,1);
                float t=age*life;
                float vy=1.5f+1.3f*seed.y;
                var c=fire+new Vector3(seed.x*.48f*t+.28f*Mathf.Sin(time*3.1f+seed.z*23)*age,
                    .08f+vy*t-.1f*t*t,seed.z*.48f*t+.24f*Mathf.Cos(time*2.7f+seed.x*19)*age);
                float bright=1f-age;
                bright*=bright*(.6f+.4f*Mathf.Sin(time*23f+seed.x*41f));
                float size=.007f+.004f*seed.y;
                Place(at,c,size,size*(2.1f+.9f*seed.y),bright*Dusk,right,up);
            }
        }
        // Fireflies: only outdoors, only at night; slow noise drift and a 0.5-1.8 s blink.
        float night=Mathf.SmoothStep(.35f,.9f,Dusk);
        for(int j=0;j<FireflyCount;j++,at++)
        {
            var seed=seeds[at];
            var home=homes[j];
            if(home.y<0f) { Place(at,home,0,0,0,right,up); continue; }
            var c=home+new Vector3(
                .55f*Mathf.Sin(time*.21f+seed.x*23)+.22f*Mathf.Sin(time*.47f+seed.y*31),
                .20f*Mathf.Sin(time*.33f+seed.z*29),
                .55f*Mathf.Cos(time*.18f+seed.z*19)+.22f*Mathf.Sin(time*.39f+seed.x*37));
            if(c.y<.25f) c.y=.25f;
            float period=.5f+1.3f*seed.y;
            float phase=Mathf.Repeat(time/period+seed.z*.5f+.5f,1);
            float blink=Mathf.SmoothStep(0,1,Mathf.Clamp01(phase/.18f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1f-phase)/.42f));
            float bright=night*blink*(.68f+.32f*Mathf.Sin(time*9f+seed.x*43f));
            if(Indoor(c)) bright=0;
            float size=.014f+.009f*seed.y;
            Place(at,c,size,size,bright,right,up);
        }
        ash.SetVertices(corners);
        ash.SetColors(tint);
    }
}
