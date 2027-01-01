using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    bool stained;
    void StainVillage()
    {
        if(stained) return;
        // The compact street batches are selected just before StartDistrict.
        var finish=new Material(Resources.Load<Shader>("OplooStain"));
        finish.SetTexture("_Noise",LookClouds());
        foreach(var name in new[]{"House","Plinth","MillBase","Limestone","Kerb","Pavers","Footway","Asphalt","Drive"})
        {
            var source=GameObject.Find("Village street detail/"+name);
            if(!source) continue;
            var t=Group(district,"Weathering "+name,source.transform.position);
            t.rotation=source.transform.rotation;
            t.localScale=source.transform.lossyScale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        stained=true;
    }

    // Cosmetic props stay in the compact district. Use the same deterministic
    // scatter for every run without changing the combat random stream.
    void DressVillage(Material dark,Material rim,Material timber,Material paper,Material yellow,
        Material red,Material navy,Material leaf,Material straw,Material dirt,Material water)
    {
        var rng=new System.Random(313);
        float R(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
        var scenery=Group(district,"Evacuation traces",Vector3.zero);
        var batches=new Dictionary<Material,List<CombineInstance>>();
        var template=Shape(scenery,"Template",Vector3.zero,Vector3.one,dark);
        var cube=template.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(template.gameObject);
        Vector3 at=Vector3.zero;
        Quaternion rot=Quaternion.identity;
        void Frame(Vector3 p,float yaw){at=p;rot=Quaternion.Euler(0,yaw,0);}
        void Box(Material m,Vector3 pos,Vector3 size,float roll=0,float yaw=0,float pitch=0)
        {
            if(!batches.TryGetValue(m,out var list)) batches[m]=list=new();
            list.Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(at+rot*pos,rot*Quaternion.Euler(pitch,yaw,roll),size)});
        }
        void Letter(string text,Vector3 p,float size,float yaw=0)
        {
            var label=Sign(scenery,at+rot*p,text,size,new Color(1,.95f,.8f));
            label.transform.localRotation=rot*Quaternion.Euler(0,yaw,0);
        }
        void Bicycle(Vector3 pos,float yaw,int style)
        {
            var bike=Group(scenery,"City bike",pos);
            bike.localRotation=Quaternion.Euler(0,yaw,0);
            HouseMesh paint=new(),tyres=new(),metal=new(),light=new(),saddle=new();
            CityBike(Vector3.zero,paint,tyres,metal,light,saddle,style,17+style*7);
            paint.Attach(bike,"Enamel",style==1?navy:dark);
            tyres.Attach(bike,"Tyres",dark);
            metal.Attach(bike,"Alloy",rim);
            light.Attach(bike,"Reflector",red);
            saddle.Attach(bike,"Leather",dark);
        }
        // Leave handlebar clearance from the projecting front window.
        Bicycle(new(8.35f,.08f,-24.95f),90,2);
        Bicycle(new(-28,.09f,-50),-15,1);
        Bicycle(new(56,0,53),90,0);

        // Ladder rack of the tradesman's van, resting on the roof of its model.
        Frame(new(-1.6f,.04f,-22.3f),-12);
        for(int s=-1;s<=1;s+=2)
        {
            Box(dark,new(.6f*s,2.2f,-.75f),new(.035f,.04f,2.1f));
            for(int j=0;j<3;j++) Box(dark,new(.6f*s,2.13f,-1.6f+j*.85f),new(.05f,.13f,.07f));
        }
        for(int j=0;j<3;j++) Box(rim,new(j==1?.09f:0,2.235f,-1.6f+j*.85f),new(1.36f,.03f,.045f),0,j==1?7:0);

        void Notice(Vector3 p,float angle,bool missing)
        {
            Frame(p,angle);
            for(int s=-1;s<=1;s+=2) Box(timber,new(s*.46f,1,0),new(.07f,2.05f,.07f));
            Box(missing?paper:yellow,new(0,1.52f,-.06f),new(1.2f,1,.05f));
            Box(missing?red:dark,new(0,1.85f,-.093f),new(1.17f,.27f,.02f));
            Letter(missing?"VERMIST":"EVACUATIE",new(0,1.85f,-.115f),.031f);
            if(missing)
            {
                Box(navy,new(0,1.45f,-.1f),new(.43f,.47f,.02f));
                Box(rim,new(0,1.5f,-.12f),new(.18f,.18f,.02f),45);
                Box(rim,new(0,1.29f,-.12f),new(.35f,.12f,.02f));
                Letter("LAATST GEZIEN OP DE KERMIS",new(0,1.12f,-.116f),.011f);
            }
            else
            {
                Letter("HOOG WATER",new(0,1.54f,-.115f),.025f);
                Box(dark,new(0,1.26f,-.12f),new(.74f,.067f,.018f));
                for(int s=-1;s<=1;s+=2) Box(dark,new(.31f,1.26f+s*.077f,-.12f),new(.24f,.067f,.018f),-42*s);
            }
            var post=Group(scenery,"Notice",p);
            post.rotation=rot;
            var col=post.gameObject.AddComponent<BoxCollider>();
            col.center=new(0,1,0);col.size=new(1.2f,2,.14f);
        }
        // Evacuation notice sits west of the abandoned car so it stays visible at the entrance.
        Notice(new(-16.5f,0,-49),163,false);
        Notice(new(6.7f,0,14.4f),70,false);

        // A discarded meal on the eastern standing table at Kom Thai.
        AttachDetails(scenery);
        Frame(new Vector3(1,1.076f,2.13f),19);
        Box(paper,new(0,.026f,0),new(.33f,.052f,.22f));
        for(int i=-1;i<=1;i++)
        {
            Box(timber,new(.05f,.058f,i*.052f),new(.36f,.009f,.009f));
            for(int j=0;j<3;j++) Box(i==0?yellow:timber,new(-.095f+j*.059f,.075f,i*.052f),new(.048f,.047f,.043f),R(-25,25));
        }
        Box(paper,new(.19f,.01f,.21f),new(.17f,.01f,.15f),0,17);
        // Abandoned tables and tickets inside and outside the marquee.
        AttachDetails(truckRoot);
        Frame(Vector3.zero,0);
        Box(timber,new(3.35f,.53f,.36f),new(1.62f,.9f,.09f),0,0,10);
        for(int s=-1;s<=1;s+=2)
        {
            Box(dark,new(3.35f+s*.65f,.2f,.81f),new(.05f,.05f,.88f),0,0,10);
            Box(dark,new(3.35f+s*.65f,.8f,.91f),new(.05f,.05f,.88f),0,0,10);
            Box(rim,new(s*1.86f,1.52f,2.25f),new(.044f,2.7f,.044f));
        }
        for(int i=0;i<16;i++)
        {
            float x=R(-4,4);
            Box(i%3==0?yellow:paper,new(x,.136f,R(-2,1.1f)),new(.135f,.008f,.061f),0,R(-80,80));
        }
        for(int i=0;i<6;i++)
        {
            var beer=new Vector3(R(1.9f,3.9f),.176f,R(-1.4f,0));
            Box(i%2==0?yellow:paper,beer,new(.08f,.082f,.16f),0,R(-85,85));
        }
        // Sagging bunting strung between the tent supports.
        for(int i=0;i<38;i++)
        {
            static float Sag(float x)=>2.61f-.22f*Mathf.Abs(Mathf.Cos(x*.96f));
            float x=-4.81f+i*.26f,y=Sag(x);
            // Each piece of the line follows the curve.
            float left=Sag(x-.13f),right=Sag(x+.13f);
            Box(dark,new(x,(left+right)*.5f,-2.8f),new(new Vector2(.26f,right-left).magnitude+.006f,.012f,.02f),Mathf.Atan2(right-left,.26f)*Mathf.Rad2Deg);
            if(Mathf.Abs(x)>1.65f) Box(i%3==0?red:i%3==1?navy:paper,new(x,y-.105f,-2.8f),new(.15f,.15f,.018f),45);
        }
        AttachDetails(tentRoot);
        // Logs and snapped limbs outside the sandbags carry the silhouettes
        // over the boundary without adding invisible obstacles to the street.
        foreach(var p in new[]{new Vector3(-38,0,-72.6f),new(-55.5f,0,-58)})
        {
            // A whole tree that the flood tore out: root plate, trunk and the stumps of its limbs.
            Frame(p,p.x< -50?83:16);
            var fallen=new RootMesh();
            void Limb(float thick,float thin,float seed,params Vector3[] nodes)
            {
                var path=new List<Vector3>();
                foreach(var node in nodes) path.Add(at+rot*node);
                if(thick>.2f)
                    for(int i=1;i<path.Count;i++)
                    {
                        var axis=path[i]-path[i-1];
                        var trunk=Group(scenery,"Fallen trunk",(path[i]+path[i-1])*.5f);
                        trunk.localRotation=Quaternion.FromToRotation(Vector3.up,axis);
                        var cover=trunk.gameObject.AddComponent<CapsuleCollider>();
                        cover.radius=Mathf.Lerp(thick,thin,(i-.5f)/(path.Count-1));
                        cover.height=axis.magnitude+2*cover.radius;
                    }
                fallen.Sweep(path,t=>Mathf.Lerp(thick,thin,t),seed,10);
            }
            Limb(.30f,.15f,p.x,new(-2.9f,.34f,0),new(-2.2f,.40f,.03f),new(-1.2f,.50f,-.03f),new(0,.58f,.04f),new(1.2f,.70f,0),new(2.3f,.86f,.07f),new(2.75f,.95f,.1f));
            for(int j=0;j<9;j++)
            {
                float a=j*.72f+R(-.2f,.2f),reach=R(.55f,1);
                var out_=new Vector3(0,Mathf.Sin(a),Mathf.Cos(a));
                var foot=new Vector3(-2.75f,.36f,0);
                Limb(.12f,.015f,j,foot,foot+out_*reach*.5f+Vector3.left*.14f,foot+out_*reach+Vector3.left*R(.1f,.45f));
            }
            for(int j=0;j<8;j++)
            {
                float x=-.4f+j*.40f,a=R(-.5f,3.6f),reach=R(.45f,1.35f);
                var foot=new Vector3(x,.58f+x*.12f,0);
                var out_=new Vector3(R(.35f,.8f),Mathf.Sin(a),Mathf.Cos(a));
                Limb(.07f,.012f,j+20,foot,foot+out_*reach*.5f,foot+out_*reach+new Vector3(.1f,.12f,0)*reach);
            }
            fallen.Attach(scenery,"Fallen tree",VillageSurface("Bark"));
        }
        // Loose papers, glass, asphalt fissures, tyre tracks and small puddles.
        var smallPool=new[]{new Vector2(-1,0),new(-.8f,.3f),new(-.42f,.41f),new(.2f,.25f),new(.7f,.28f),
            new(1,0),new(.5f,-.19f),new(.26f,-.39f),new(-.55f,-.2f)};
        foreach(var pos in new[]{new Vector3(3,.038f,-24),new(5,.038f,-34),new(17,.038f,-34),
            new(31,.038f,-31),new(3,.038f,12),new(3,.038f,18),new(-16,.04f,-67),new(-23,.04f,-51)})
        {
            Frame(pos,R(-35,35));
            var puddle=Group(scenery,"Rainwater",at);
            puddle.rotation=rot;
            puddle.localScale=new(R(.52f,1.6f),1,R(.65f,1.4f));
            FloodSurface(puddle,"Surface",smallPool,.006f,water);
            for(int i=0;i<16;i++)
            {
                Box(i%4==0?paper:i%4==1?rim:dirt,new(R(-2,2),.015f,R(-2,2)),new(R(.04f,.16f),.012f,R(.03f,.105f)),0,R(0,180));
            }
            float x=0;
            for(int i=0;i<18;i++)
            {
                float change=R(-.12f,.12f);
                Box(dark,new(x+change*.5f,.003f,-1.25f+i*.155f),new(.019f,.004f,Mathf.Sqrt(.025f+change*change)),0,Mathf.Atan2(change,.155f)*Mathf.Rad2Deg);
                x+=change;
                for(int s=-1;s<=1;s+=2) Box(dirt,new(s*.77f,.004f,i*.18f),new(.17f,.006f,.069f),0,17*s);
            }
        }
        // Project low banks of silt behind the sandbags. Tufts are tapered
        // crossed blades, batched by colour and rooted along local verges.
        Frame(Vector3.zero,0);
        var verts=new List<Vector3>();var indices=new List<int>();
        var normals=new List<Vector3>();
        void Tuft(float x,float z,float h)
        {
            bool garden=x>=27.4f && x<=45.4f && z>=-27.4f && z<=-13.3f;
            // Keep the patio, crossing paths and raised vegetable beds clear.
            bool paved=garden && ((x<32.8f && z> -22.7f) ||
                (x<39.75f && Mathf.Abs(z+18.5f)<1f) ||
                (Mathf.Abs(x-39)<1.02f && z< -18.5f) ||
                (x>30 && x<36 && z< -22.85f && z> -26.35f));
            for(int j=0;j<7;j++)
            {
                var a=new Vector3(x+R(-.1f,.1f),garden?.075f:.018f,z+R(-.1f,.1f));
                var side=Quaternion.Euler(0,R(0,360),0)*Vector3.right*.021f;
                var tip=new Vector3(R(-.13f,.13f),h*R(.55f,1.3f),R(-.13f,.13f));
                if(paved) continue;
                if(garden){tip*=.45f;side*=.38f;}
                int n=verts.Count;
                verts.Add(a-side);verts.Add(a+side);verts.Add(a+tip);
                // Opposite windings share vertices. Recalculating normals cancels
                // the two faces, so supply a stable upward-biased foliage normal.
                var normal=(Vector3.up+Vector3.Cross(side,tip).normalized*.45f).normalized;
                normals.Add(normal);normals.Add(normal);normals.Add(normal);
                indices.AddRange(new[]{n,n+1,n+2,n+2,n+1,n});
            }
        }
        void FlushGrass(Material material)
        {
            var mesh=new Mesh{name="Verge grass",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetTriangles(indices,0);
            var grass=Group(scenery,"Grass",Vector3.zero);
            grass.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            grass.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            verts.Clear();normals.Clear();indices.Clear();
        }
        var soil=new List<Vector3>();
        var slopes=new List<int>();
        foreach(var line in new[]{VillageBoundary.Bank,VillageBoundary.Street,VillageBoundary.Meadow})
        {
            for(int i=1;i<line.Length;i++)
            {
                var a=line[i-1];var v=line[i]-a;
                if(a.y==VillageBoundary.Weir && line[i].y==a.y) continue;
                var normal=new Vector2(-v.y,v.x).normalized*(line==VillageBoundary.Street?-1:1);
                for(float d=.2f;d<v.magnitude;d+=R(.12f,.35f))
                {
                    var p=a+v.normalized*d+normal*R(.15f,.84f);
                    if(p.x>8 && p.x<29 && p.y> -29 && p.y< -12) continue;
                    Tuft(p.x,p.y,R(.18f,.61f));
                    if(line==VillageBoundary.Street) continue;
                    // Model each mud bank as a shallow, irregular mound tapering
                    // below the waterline, with reeds growing from the crest.
                    if(R(0,1)>.16f) continue;
                    // Not on the paving at the windmill and the Watermolen gate.
                    if((p-new Vector2(1,-37.4f)).magnitude<8 || (p-new Vector2(VillageBoundary.WeirX,VillageBoundary.Weir)).magnitude<8) continue;
                    var centre=p-normal*R(.75f,1.12f);
                    float high=R(.35f,.57f);
                    var lengths=new float[12];
                    for(int j=0;j<12;j++) lengths[j]=R(.55f,1.45f);
                    int start=soil.Count;
                    soil.Add(new(centre.x,high,centre.y));
                    // Two rings, so that the mound is round on top and runs out under the water.
                    for(int ring=1;ring<=2;ring++)
                    for(int j=0;j<12;j++)
                    {
                        float angle=j*Mathf.PI/6;
                        float reach=.5f*lengths[j]+.25f*(lengths[(j+1)%12]+lengths[(j+11)%12]);
                        var spot=centre+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*reach*ring*.5f;
                        // On the dry side it stops inside the sandbags.
                        spot-=normal*Mathf.Max(0,Vector2.Dot(spot-a,normal)-.12f);
                        soil.Add(new(spot.x,ring==1?high*.68f:-.03f,spot.y));
                    }
                    for(int j=0;j<12;j++)
                    {
                        int near=start+1+j,next=start+1+(j+1)%12;
                        slopes.AddRange(new[]{start,next,near,near,next,near+12,next,next+12,near+12});
                    }
                    Tuft(centre.x,centre.y,high+.42f);
                }
            }
        }
        var bank=Group(scenery,"Silt",Vector3.zero);
        var mud=new Mesh{name="Flood debris"};
        mud.SetVertices(soil);mud.SetTriangles(slopes,0);mud.RecalculateNormals();
        var grain=new List<Vector2>();
        foreach(var p in soil) grain.Add(new Vector2(p.x,p.z)*.5f);
        mud.SetUVs(0,grain);mud.RecalculateTangents();
        bank.gameObject.AddComponent<MeshFilter>().sharedMesh=mud;
        bank.gameObject.AddComponent<MeshRenderer>().sharedMaterial=WetMud();
        FlushGrass(leaf);
        for(int i=0;i<1450;i++)
        {
            float x=R(28,41),z=R(-26,-15);
            if(i%3==0){x=R(55,72);z=R(35,55);}
            if(i%3==1){x=R(-30,-10);z=R(-62,-54);if(!NightWatch.Shallows(new(x,0,z))) continue;}
            if(Mathf.PerlinNoise(x*.69f,z*.69f)<.48f) continue;
            Tuft(x,z,x<0?R(.34f,.64f):R(.12f,.36f));
        }
        FlushGrass(straw);
        AttachDetails(scenery);

        void AttachDetails(Transform parent)
        {
            foreach(var pair in batches)
            {
                var part=Group(parent,"Street detail",Vector3.zero);
                var mesh=new Mesh{name="Evacuation debris",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.CombineMeshes(pair.Value.ToArray());
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
            }
            batches.Clear();
        }
    }
}
