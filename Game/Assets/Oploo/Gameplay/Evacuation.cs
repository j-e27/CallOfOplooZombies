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
        void Rod(Material m,Vector3 a,Vector3 b,float w)
        {
            var d=b-a;
            Box(m,(a+b)*.5f,new(d.magnitude,w,w),Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
        }
        void Letter(string text,Vector3 p,float size,float yaw=0)
        {
            var label=Sign(scenery,at+rot*p,text,size,new Color(1,.95f,.8f));
            label.transform.localRotation=rot*Quaternion.Euler(0,yaw,0);
        }
        void Bicycle(Vector3 pos,float yaw)
        {
            Frame(pos,yaw);
            Vector3 crank=new(-.11f,.36f,0),saddle=new(-.21f,.9f,0),fork=new(.43f,.86f,0);
            foreach(float side in new[]{-1f,1f})
            {
                var hub=new Vector3(.56f*side,.36f,0);
                for(int i=0;i<24;i++)
                {
                    Vector3 radius=Quaternion.Euler(0,0,i*15)*Vector3.up;
                    Box(dark,hub+radius*.334f,new(.093f,.043f,.043f),i*15);
                    Box(rim,hub+radius*.306f,new(.083f,.014f,.018f),i*15);
                    if(i%2==0) Rod(rim,hub,hub+radius*.3f,.006f);
                }
                Rod(navy,hub,side<0?saddle:fork,.04f);
            }
            Rod(navy,new(-.56f,.36f,0),crank,.032f);
            Rod(navy,crank,saddle,.045f);
            Rod(navy,crank,fork,.046f);
            Rod(navy,saddle,fork,.035f);
            Rod(rim,fork,new(.39f,1.08f,0),.027f);
            Box(dark,new(-.22f,.95f,0),new(.25f,.065f,.16f),-5);
            Box(rim,new(.39f,1.08f,0),new(.033f,.033f,.52f));
            Box(dark,new(-.56f,.756f,0),new(.48f,.03f,.25f));
            Box(red,new(-.79f,.71f,0),new(.038f,.065f,.08f));
        }
        // Leave handlebar clearance from the projecting front window.
        Bicycle(new(8.35f,.08f,-24.95f),90);
        Bicycle(new(-28,.09f,-50),-15);
        Bicycle(new(56,0,53),90);

        // The Grotestraat response van and the abandoned patrol car near the bend.
        void Response(Vector3 p,float yaw,bool ambulance)
        {
            Frame(p,yaw);
            float top=ambulance?2.16f:1.55f;
            Box(dark,new(0,top+.117f,.35f),new(1.34f,.09f,.27f));
            for(int s=-1;s<=1;s+=2)
            {
                Box(navy,new(.45f*s,top+.206f,.35f),new(.44f,.13f,.24f));
                Box(ambulance?yellow:paper,new(.981f*s,.845f,-.2f),new(.022f,.43f,3.8f));
                if(ambulance) Box(yellow,new(.964f*s,1.58f,-1.19f),new(.03f,1.17f,2.04f));
                for(int i=0;i<6;i++) Box(i%2==0?navy:red,new(.997f*s,.83f,.18f+.23f*i),new(.018f,.4f,.13f),0,0,31);
                if(ambulance)
                {
                    Box(rim,new(.988f*s,2.155f,-1.19f),new(.03f,.045f,2.04f));
                    Box(dark,new(.986f*s,1.64f,-.27f),new(.028f,1.04f,.022f));
                    Box(dark,new(.985f*s,1.12f,-1.19f),new(.022f,.033f,1.9f));
                    Box(rim,new(1.01f*s,1.31f,-.46f),new(.05f,.06f,.19f));
                    for(int k=0;k<3;k++) Box(navy,new(.995f*s,1.35f,-1.83f),new(.025f,.38f,.072f),0,0,k*60);
                    for(int k=0;k<8;k++) Box(navy,new(1.01f*s,.845f,-.42f-.22f*k),new(.02f,.37f,.09f),0,0,29);
                    Box(paper,new(1.002f*s,2.025f,-1.19f),new(.021f,.1f,1.86f));
                }
                // Radiating fractures on the side glazing.
                for(int k=0;k<7;k++)
                {
                    float angle=k*51.43f;
                    float r=R(.045f,.16f);
                    Box(rim,new(.88f*s,1.285f+r*Mathf.Cos(angle*Mathf.Deg2Rad),.43f+r*Mathf.Sin(angle*Mathf.Deg2Rad)),new(.005f,2*r,.005f),0,0,angle);
                }
                Letter(ambulance?"AMBULANCE":"POLITIE",new(1.007f*s,ambulance?1.67f:.86f,-1.1f),.033f,-90*s);
            }
            if(ambulance)
            {
                Box(yellow,new(0,1.54f,-2.222f),new(1.85f,1.22f,.02f));
                Box(dark,new(0,1.55f,-2.238f),new(.018f,1.22f,.02f));
                for(int i=0;i<3;i++) Box(navy,new(.44f,1.69f,-2.255f),new(.09f,.52f,.02f),i*60);
                Letter("112",new(-.45f,1.68f,-2.26f),.071f);
            }
        }
        Response(new(-1.6f,.04f,-22.3f),-12,true);
        Response(new(-1,.03f,22),17,false);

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
        Notice(new(6.6f,0,-26),90,true);
        Notice(new(-12,0,-49),163,false);
        Notice(new(55.2f,0,44),-92,true);
        Notice(new(5.1f,0,8),70,false);

        // A discarded meal on the western standing table at Kom Thai.
        Frame(new(-4.08f,1.063f,-59.42f),19);
        Box(paper,new(0,.026f,0),new(.33f,.052f,.22f));
        for(int i=-1;i<=1;i++)
        {
            Box(timber,new(.05f,.058f,i*.052f),new(.36f,.009f,.009f));
            for(int j=0;j<3;j++) Box(i==0?yellow:timber,new(-.095f+j*.059f,.075f,i*.052f),new(.048f,.047f,.043f),R(-25,25));
        }
        Box(paper,new(.19f,.01f,.21f),new(.17f,.01f,.15f),0,17);
        // Abandoned tables and tickets inside and outside the marquee.
        Frame(new(-9.85f,0,-67),107);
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
            Box(i%3==0?yellow:paper,new(x,.09f,R(-2,1.1f)),new(.135f,.008f,.061f),0,R(-80,80));
        }
        for(int i=0;i<6;i++)
        {
            var beer=new Vector3(R(1.9f,3.9f),.13f,R(-1.4f,0));
            Box(i%2==0?yellow:paper,beer,new(.08f,.082f,.16f),0,R(-85,85));
        }
        // Sagging bunting strung between the tent supports.
        for(int i=0;i<38;i++)
        {
            float x=-4.81f+i*.26f,y=2.61f-.22f*Mathf.Abs(Mathf.Cos(x*.96f));
            Box(dark,new(x,y,-2.8f),new(.28f,.012f,.02f));
            if(Mathf.Abs(x)>1.65f) Box(i%3==0?red:i%3==1?navy:paper,new(x,y-.105f,-2.8f),new(.15f,.15f,.018f),45);
        }
        // Logs and snapped limbs outside the barricades carry the silhouettes
        // over the boundary without adding invisible obstacles to the street.
        foreach(var p in new[]{new Vector3(-38,0,-72.6f),new(-55.5f,0,-58),new(45,0,61),new(76,0,30),new(-4,0,11)})
        {
            Frame(p,p.x< -50 || p.x==-4?83:16);
            Box(timber,new(0,.55f,0),new(5,.45f,.46f),8);
            for(int j=0;j<9;j++)
            {
                float x=R(-1,2.4f);
                Box(timber,new(x,.8f+x*.14f,R(-.22f,.22f)),new(1.3f,.095f,.095f),R(24,78),R(-35,35));
            }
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
        foreach(var line in new[]{VillageBoundary.Bank,VillageBoundary.Street})
        {
            for(int i=1;i<line.Length;i++)
            {
                var a=line[i-1];var v=line[i]-a;
                var normal=new Vector2(-v.y,v.x).normalized*(line==VillageBoundary.Bank?1:-1);
                for(float d=.2f;d<v.magnitude;d+=R(.12f,.35f))
                {
                    var p=a+v.normalized*d+normal*R(.15f,.84f);
                    if(p.x>8 && p.x<29 && p.y> -29 && p.y< -12) continue;
                    Tuft(p.x,p.y,R(.18f,.61f));
                    if(line!=VillageBoundary.Bank) continue;
                    // Model each mud bank as a shallow, irregular mound tapering
                    // below the waterline, with reeds growing from the crest.
                    if(R(0,1)>.16f) continue;
                    var centre=p-normal*R(.75f,1.12f);
                    float high=R(.35f,.57f);
                    int start=soil.Count;
                    soil.Add(new(centre.x,high,centre.y));
                    for(int j=0;j<12;j++)
                    {
                        float angle=j*Mathf.PI/6;
                        var edge=centre+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*R(.55f,1.45f);
                        soil.Add(new(edge.x,.06f,edge.y));
                        slopes.AddRange(new[]{start,start+1+(j+1)%12,start+1+j});
                    }
                    Tuft(centre.x,centre.y,high+.42f);
                }
            }
        }
        var bank=Group(scenery,"Silt",Vector3.zero);
        var mud=new Mesh{name="Flood debris"};
        mud.SetVertices(soil);mud.SetTriangles(slopes,0);mud.RecalculateNormals();
        bank.gameObject.AddComponent<MeshFilter>().sharedMesh=mud;
        bank.gameObject.AddComponent<MeshRenderer>().sharedMaterial=dirt;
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
        foreach(var pair in batches)
        {
            var part=Group(scenery,"Street detail",Vector3.zero);
            var mesh=new Mesh{name="Evacuation debris",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.CombineMeshes(pair.Value.ToArray());
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
        }
    }
}
