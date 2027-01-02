using System;
using UnityEngine;

// The farmer tried to get the hay out of the flooded meadow beside the mill. The tractor sank to its axles and
// stands there with an open door. Scarecrows watch the field and the kitchen gardens behind the Vloetweg.
public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        // A closed skin over rings of the same number of points, with smooth light along and around it.
        // The grain runs around the skin.
        public void Skin(Vector3[][] rings,float around=1)
        {
            int start=vertices.Count,sides=rings[0].Length;
            float far=0;
            Vector3 Middle(Vector3[] ring)
            {
                var sum=Vector3.zero;
                foreach(var p in ring) sum+=p;
                return sum/ring.Length;
            }
            // The volume tells whether the skin is inside out.
            var core=(Middle(rings[0])+Middle(rings[^1]))*.5f;
            float volume=0;
            for(int i=1;i<rings.Length;i++)
                for(int k=0;k<sides;k++)
                {
                    Vector3 a=rings[i-1][k]-core,b=rings[i-1][(k+1)%sides]-core,c=rings[i][(k+1)%sides]-core,d=rings[i][k]-core;
                    volume+=Vector3.Dot(a,Vector3.Cross(b,c))+Vector3.Dot(a,Vector3.Cross(c,d));
                }
            for(int i=0;i<rings.Length;i++)
            {
                if(i>0) far+=(rings[i][0]-rings[i-1][0]).magnitude;
                for(int k=0;k<=sides;k++)
                {
                    vertices.Add(rings[i][k%sides]);
                    uv.Add(new Vector2(around*k/sides,far)*.5f);
                }
            }
            for(int i=1;i<rings.Length;i++)
                for(int k=0;k<sides;k++)
                {
                    int a=start+(i-1)*(sides+1)+k,b=a+1,d=a+sides+1,c=d+1;
                    if(volume<0) (b,d)=(d,b);
                    triangles.Add(a);triangles.Add(b);triangles.Add(c);
                    triangles.Add(a);triangles.Add(c);triangles.Add(d);
                }
        }
        // Turned around `axis`: steps along it and the radius there.
        public void Turned(Vector3 centre,Vector3 axis,int sides,params (float along,float radius)[] profile)
        {
            axis=axis.normalized;
            var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
            var y=Vector3.Cross(axis,x);
            var rings=new Vector3[profile.Length][];
            float widest=0;
            for(int i=0;i<rings.Length;i++)
            {
                rings[i]=new Vector3[sides];
                widest=Mathf.Max(widest,profile[i].radius);
                for(int k=0;k<sides;k++)
                {
                    float a=k*Mathf.PI*2/sides;
                    rings[i][k]=centre+axis*profile[i].along+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*profile[i].radius;
                }
            }
            Skin(rings,widest*Mathf.PI*2);
        }
    }

    // The rear axle of the tractor, above the ground of the meadow, and the way it was going.
    internal static readonly Vector3 TractorPlace=new(7.6f,0,-83.2f);
    const float TractorYaw=-23.5f,HayYaw=-14;

    void BuildFarmLife()
    {
        var finish=EdgeFinishes();
        var farm=Group(lookRoot,"Farm life",Vector3.zero);
        var tractor=StuckTractor(farm);
        var hitch=tractor.TransformPoint(new(0,-.33f,-.92f));
        HayTrailer(farm,finish,hitch);
        TractorMud(farm);
        Scarecrow(farm,finish,new(12.6f,0,-83.6f),62,1);
        // At the far end of the middle kitchen garden, on the grass between the beds.
        Scarecrow(farm,finish,new Vector3(-146.5f,0,-271.6f)+SchoolRoute.Offset,172,2);
    }

    Transform StuckTractor(Transform farm)
    {
        var root=Group(farm,"Tractor",TractorPlace+Vector3.up*.53f);
        // The rear wheels dug themselves in, the left one deepest.
        root.localRotation=Quaternion.Euler(-2.2f,TractorYaw,4);
        var shader=Resources.Load<Shader>("OplooWreck");
        var noise=LookClouds();
        foreach(var (model,colour) in new[]{("tractor",new Color(.15f,.37f,.13f)),("tractor_yellow",new Color(.84f,.64f,.07f))})
        {
            var finish=new Material(shader){name="Oploo tractor"};
            finish.SetColor("_Colour",colour);
            finish.SetFloat("_Rust",.35f);
            finish.SetFloat("_Burnt",0);
            finish.SetFloat("_Seed",6.3f);
            if(noise!=null) finish.SetTexture("_Clouds",noise);
            var mesh=WreckModel(model);
            var node=Group(root,model,Vector3.zero).gameObject;
            ShotSurface(node,mesh);
            mesh.UploadMeshData(true);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.AddComponent<MeshRenderer>().sharedMaterial=finish;
        }
        // The names follow the sides of the bonnet, which is narrower at the nose.
        foreach(int side in new[]{-1,1})
        {
            var paint=new Color(.84f,.66f,.14f);
            void Name(string text,float y,float z,float size)
                =>Sign(root,new(side*(.392f-.027f*(z-1)+.006f),y,z),text,size,paint).transform.localRotation=Quaternion.Euler(0,side*-91.6f,0);
            Name("JOHN DEERE",.735f,2.02f,.0155f);
            Name("6320",.755f,1.30f,.0165f);
        }
        FadeOut(root,.012f);
        Block(root,new(0,.55f,1.15f),new(2.1f,2.3f,4.2f));
        return root;
    }

    // Players cannot walk through this. Shots go by the shape of the model itself.
    static void Block(Transform parent,Vector3 centre,Vector3 size)
    {
        var box=Group(parent,"Obstacle",Vector3.zero).gameObject.AddComponent<BoxCollider>();
        box.center=centre;
        box.size=size;
    }

    // Round bales, one net around each. Two fell off when the trailer sank on one side.
    void HayTrailer(Transform farm,EdgeFinish f,Vector3 hitch)
    {
        var root=Group(farm,"Hay trailer",new(hitch.x,0,hitch.z));
        root.localRotation=Quaternion.Euler(0,HayYaw,0);
        var load=Group(root,"Load",new(0,-.2f,0));
        load.localRotation=Quaternion.Euler(0,0,-4.5f);
        var s=new Stretch(load,5,11);
        const float Floor=.98f,Front=-1.35f,Back=-6.15f,Half=1.14f;
        float middle=(Front+Back)*.5f,size=Front-Back;
        for(int i=0;i<10;i++)
        {
            float w=Half*2/10;
            s[f.timber].Box(new(-Half+(i+.5f)*w,Floor-.03f,middle+s.Range(-.02f,.02f)),new(w-.012f,.06f,size));
        }
        foreach(int side in new[]{-1,1})
        {
            s[f.paint[2]].Box(new(side*Half,Floor-.08f,middle),new(.07f,.17f,size+.05f));
            s[f.iron].Box(new(side*.45f,Floor-.20f,middle),new(.09f,.16f,size));
            s[f.red].Box(new(side*(Half-.16f),Floor-.09f,Back-.05f),new(.2f,.09f,.03f));
            // From the frame to the eye on the hook of the tractor.
            s[f.iron].Tube(new(side*.43f,Floor-.2f,Front-.1f),new(side*.04f,hitch.y+.2f,-.22f),.045f,.04f,8);
        }
        s[f.iron].Tube(new(0,hitch.y+.2f,-.34f),new(0,hitch.y+.2f,.07f),.05f,.045f,8);
        s[f.iron].Tube(new(.11f,Floor-.25f,Front+.42f),new(.11f,.24f,Front+.42f),.03f,.03f,7);
        foreach(float z in new[]{Front-.02f,Back+.02f})
        {
            s[f.paint[2]].Box(new(0,Floor-.08f,z),new(Half*2,.17f,.06f));
            foreach(float x in new[]{-Half+.05f,-.4f,.4f,Half-.05f}) s[f.iron].Box(new(x,Floor+.55f,z),new(.05f,1.1f,.05f));
            foreach(float y in new[]{.35f,.72f,1.07f}) s[f.iron].Box(new(0,Floor+y,z),new(Half*2,.05f,.035f));
        }
        foreach(float z in new[]{-4.05f,-4.98f})
        {
            s[f.iron].Tube(new(-.95f,.42f,z),new(.95f,.42f,z),.05f,.05f,8);
            foreach(int side in new[]{-1,1})
            {
                s[f.iron].Box(new(side*.45f,.62f,z),new(.1f,.36f,.3f));
                var hub=new Vector3(side*.93f,.42f,z);
                s[f.rubber].Turned(hub,Vector3.right,24,(-.15f,.22f),(-.17f,.33f),(-.14f,.41f),(0,.425f),(.14f,.41f),(.17f,.33f),(.15f,.22f));
                s[f.paint[2]].Turned(hub,Vector3.right*side,16,(-.1f,.23f),(.14f,.235f),(.07f,.20f),(.05f,.09f),(.10f,.08f),(.10f,0));
            }
        }
        const float Radius=.6f;
        for(int i=0;i<4;i++) Bale(s,f,new(s.Range(-.05f,.07f),Floor+Radius-.02f,Front-.62f-i*1.19f),Vector3.right+Vector3.forward*s.Range(-.04f,.04f),Radius);
        Bale(s,f,new(.10f,Floor+Radius+1.01f,Front-1.22f),new(1,0,.05f),Radius);
        Bale(s,f,new(.20f,Floor+Radius+1.01f,Front-2.42f),new(1,-.03f,-.10f),Radius);
        s.Finish("Hay trailer",true);
        FadeOut(load,.012f);
        Block(load,new(0,1.35f,middle),new(2.3f,2.7f,size));

        var ground=new Stretch(root,1,12);
        Bale(ground,f,new(2.45f,.47f,-5.3f),new(1,.10f,.72f),Radius);
        Bale(ground,f,new(3.55f,.40f,-3.2f),new(.16f,1,.10f),Radius);
        // Loose hay where they came down.
        for(int i=0;i<240;i++)
        {
            float a=ground.Range(0,Mathf.PI*2),r=ground.Range(.1f,1);
            var p=new Vector3(2.3f+Mathf.Cos(a)*r*1.9f,.02f+.1f*ground.Range(0,1)*(1-r),-4.4f+Mathf.Sin(a)*r*2.3f);
            var turn=Quaternion.Euler(ground.Range(-14,14),ground.Range(0,360),0);
            ground[f.straw].Box(p,turn*Vector3.right*ground.Range(.12f,.34f),turn*Vector3.up*.012f,turn*Vector3.forward*.016f);
        }
        ground.Finish("Fallen hay",true);
        Block(root,new(2.45f,.5f,-5.3f),new(1.3f,1,1.3f));
        Block(root,new(3.55f,.5f,-3.2f),new(1.2f,1,1.2f));
    }

    static void Bale(Stretch s,EdgeFinish f,Vector3 at,Vector3 axis,float radius)
    {
        const float Half=.59f;
        axis=axis.normalized;
        var profile=new System.Collections.Generic.List<(float,float)>();
        // The layers of the roll stand out on both flat sides.
        const int Layers=9;
        for(int i=0;i<=Layers*2;i++) profile.Add((-Half-.022f*(i%2)-.012f*s.Range(0,1),radius*.965f*i/(Layers*2)));
        for(int i=0;i<=6;i++) profile.Add((Mathf.Lerp(-Half+.03f,Half-.03f,i/6f),radius+s.Range(-.008f,.008f)));
        for(int i=Layers*2;i>=0;i--) profile.Add((Half+.022f*(i%2)+.012f*s.Range(0,1),radius*.965f*i/(Layers*2)));
        s[f.straw].Turned(at,axis,26,profile.ToArray());
        for(int i=0;i<5;i++)
        {
            float x=-.46f+i*.23f;
            s[f.twine].Turned(at,axis,26,(x-.008f,radius-.02f),(x-.006f,radius+.011f),(x+.006f,radius+.011f),(x+.008f,radius-.02f));
        }
        var across=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
        for(int i=0;i<70;i++)
        {
            var ray=Quaternion.AngleAxis(s.Range(0,360),axis)*across;
            bool end=i%2==0;
            var p=at+(end?axis*(Half*(i%4==0?1:-1)*1.03f)+ray*(radius*s.Range(.1f,.95f)):axis*s.Range(-Half,Half)+ray*radius);
            var way=Quaternion.AngleAxis(s.Range(0,360),end?axis:ray)*(end?ray:axis);
            var lift=(end?axis*(i%4==0?1:-1):ray)*.05f;
            s[f.straw].Box(p,way*s.Range(.08f,.2f)+lift,Vector3.Cross(way,lift).normalized*.007f,lift.normalized*.007f);
        }
    }

    // Two deep ruts, with the mud that the wheels threw up beside and behind them.
    void TractorMud(Transform farm)
    {
        var root=Group(farm,"Tractor mud",TractorPlace);
        root.localRotation=Quaternion.Euler(0,TractorYaw,0);
        float bend=Mathf.Tan((HayYaw-TractorYaw)*Mathf.Deg2Rad);
        float Bump(float x,float z,float wide)=>Mathf.Exp(-(x*x+z*z)/(wide*wide));
        float Height(float x,float z)
        {
            float track=z<-.92f?(z+.92f)*bend:0;
            float beside=Mathf.Abs(Mathf.Abs(x-track)-.88f);
            float noise=Mathf.PerlinNoise(x*1.7f+40,z*1.7f+70),fine=Mathf.PerlinNoise(x*5.3f+12,z*5.3f+31);
            // Higher at the rear wheels, lower where the trailer only rolled.
            float deep=Mathf.Lerp(.45f,1,Mathf.InverseLerp(-8.5f,-.5f,z));
            float ridge=Mathf.Exp(-(beside-.44f)*(beside-.44f)/.030f)*(.16f+.09f*noise)*deep*Mathf.InverseLerp(4,2.7f,z);
            foreach(int side in new[]{-1,1})
            {
                ridge+=.34f*Bump(x-side*.95f,z+1.02f,.42f)+.22f*Bump(x-side*1.32f,z,.34f);
                ridge+=.20f*Bump(x-side*.95f,z-3.12f,.34f)+.15f*Bump(x-side*1.22f,z-2.45f,.3f);
            }
            float ground=.035f+.05f*noise+ridge*(.72f+.56f*fine);
            if(beside<.24f) ground=Mathf.Min(ground,.018f+.10f*Mathf.Clamp01(ridge*3));
            // Runs out under the grass on all sides.
            float rim=Mathf.Min(Mathf.Min(1.95f+.5f*noise-Mathf.Abs(x-track),4.3f-z),z+8.9f);
            return Mathf.Lerp(-.05f,ground,Mathf.SmoothStep(0,1,rim/.55f));
        }
        const float Step=.13f;
        var rows=new Vector3[104][];
        for(int i=0;i<rows.Length;i++)
        {
            float z=-9+i*Step,track=z<-.92f?(z+.92f)*bend:0;
            rows[i]=new Vector3[40];
            for(int k=0;k<40;k++)
            {
                float x=track+(k-19.5f)*Step;
                rows[i][k]=new(x,Height(x,z),z);
            }
        }
        var mud=new HouseMesh();
        mud.Slope(rows);
        var random=new System.Random(77);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        for(int i=0;i<60;i++)
        {
            int side=i%2*2-1;
            float z=i<36?Range(-3.2f,-.9f):Range(-.9f,3.6f),x=side*Range(.5f,i<36?1.9f:1.75f);
            float size=Range(.06f,.19f);
            mud.Rock(new(x,Mathf.Max(0,Height(x,z))+size*.12f,z),Quaternion.Euler(Range(-20,20),Range(0,360),Range(-20,20)),new(size,size*.55f,size*.8f),random);
        }
        mud.Attach(root,"Tractor mud",WetMud(),cover:true);
        Lawn.Trampled.Clear();
        var rim=new (float x,float z)[]{(0,3.9f),(0,-.92f),(-7.5f*bend,-8.42f)};
        for(int i=1;i<rim.Length;i++)
        {
            Vector3 At(int k,float side)=>root.TransformPoint(new(rim[k].x+side,0,rim[k].z));
            Vector3 a=At(i-1,-1.6f),b=At(i-1,1.6f),c=At(i,1.6f),d=At(i,-1.6f);
            Lawn.Trampled.AddRange(new[]{a,b,c,a,c,d});
        }
    }

    // Old clothes filled with straw on a cross. The bar broke, so the arms hang forward like those of the dead.
    // It looks towards -z.
    void Scarecrow(Transform farm,EdgeFinish f,Vector3 place,float yaw,int kind)
    {
        var root=Group(farm,"Scarecrow",place);
        root.localRotation=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(-5,0,kind==1?5:-4);
        var s=new Stretch(root,1,kind+40);
        Material coat=Leftover.cloth[kind==1?2:4],trousers=Leftover.cloth[kind==1?4:1],sack=Leftover.stained,glove=Leftover.cloth[3],dark=Leftover.dark,wood=f.fence[1];
        // An oval ring around a point of the body, with folds in the cloth.
        Vector3[] Oval(Vector3 c,Vector3 way,float wide,float deep,float folds=0,int sides=14)
        {
            way=way.normalized;
            var x=Vector3.Cross(way,Mathf.Abs(way.z)>.8f?Vector3.up:Vector3.forward).normalized;
            if(x.x<0) x=-x;
            var z=Vector3.Cross(x,way);
            var ring=new Vector3[sides];
            for(int k=0;k<sides;k++)
            {
                float a=k*Mathf.PI*2/sides,r=1+folds*(k%2==0?1:-1);
                ring[k]=c+x*(Mathf.Cos(a)*wide*r)+z*(Mathf.Sin(a)*deep*r);
            }
            return ring;
        }
        void Straws(Vector3 at,Vector3 way,int count,float length,float open)
        {
            for(int i=0;i<count;i++)
            {
                var spread=new Vector3(s.Range(-1,1),s.Range(-1,1),s.Range(-1,1));
                var d=(way.normalized+spread*open)*length*s.Range(.6f,1.15f);
                s[f.straw].Tube(at+spread*.03f,at+spread*.03f+d,.0065f,.003f,4);
            }
        }
        s[wood].Tube(new(0,-.3f,.09f),new(0,1.72f,.09f),.036f,.03f,7);
        s[wood].Tube(new(-.42f,1.37f,.075f),new(.10f,1.44f,.065f),.024f,.022f,6);

        // The back is bent and the coat hangs open at the hem, in rags.
        var hem=Oval(new(0,.70f,-.02f),Vector3.up,.285f,.205f,.06f);
        for(int k=0;k<hem.Length;k++) hem[k]+=Vector3.up*(k%3==0?-.13f:k%3==1?.05f:-.03f);
        s[coat].Skin(new[]{
            Oval(new(0,.80f,-.01f),Vector3.up,.10f,.08f),hem,Oval(new(0,.86f,0),Vector3.up,.255f,.18f,.05f),
            Oval(new(0,1.05f,0),Vector3.up,.222f,.155f,.03f),Oval(new(0,1.24f,-.03f),new(0,1,-.15f),.245f,.165f,.02f),
            Oval(new(0,1.37f,-.07f),new(0,1,-.35f),.25f,.145f),Oval(new(0,1.45f,-.11f),new(0,1,-.5f),.16f,.10f),
            Oval(new(.01f,1.49f,-.14f),new(0,1,-.5f),.07f,.065f)});
        s[f.twine].Skin(new[]{Oval(new(0,.985f,0),Vector3.up,.245f,.178f,.03f),Oval(new(0,1.01f,0),Vector3.up,.25f,.183f,.03f),Oval(new(0,1.035f,0),Vector3.up,.24f,.173f,.03f)});
        foreach(int side in new[]{-1,1})
        {
            bool low=side==(kind==1?1:-1);
            // Sleeves: from the shoulder down to the elbow and then forward.
            Vector3 shoulder=new(side*.20f,1.385f,-.06f),elbow=new(side*.325f,low?1.10f:1.19f,-.20f),cuff=new(side*(low?.27f:.22f),low?.97f:1.20f,low?-.43f:-.56f);
            var fore=cuff-elbow;
            s[coat].Skin(new[]{
                Oval(shoulder,elbow-shoulder,.05f,.05f,0,10),Oval(Vector3.Lerp(shoulder,elbow,.15f),elbow-shoulder,.092f,.095f,.02f,10),
                Oval(Vector3.Lerp(shoulder,elbow,.7f),elbow-shoulder,.074f,.078f,.04f,10),Oval(elbow,cuff-shoulder,.07f,.076f,.03f,10),
                Oval(Vector3.Lerp(elbow,cuff,.4f),fore,.066f,.07f,.05f,10),Oval(cuff,fore,.078f,.082f,.10f,10),Oval(cuff-fore*.12f,fore,.045f,.045f,0,10)});
            // Work gloves with straw in them. The fingers hang down.
            var palm=cuff+fore.normalized*.10f;
            s[glove].Skin(new[]{Oval(cuff-fore.normalized*.03f,fore,.035f,.035f,0,8),Oval(cuff+fore.normalized*.05f,fore,.045f,.03f,0,8),Oval(palm,fore,.05f,.026f,0,8),Oval(palm+fore.normalized*.02f,fore,.03f,.012f,0,8)});
            for(int k=0;k<4;k++)
            {
                var knuckle=palm+new Vector3((k-1.5f)*.024f,0,0);
                var bent=knuckle+fore.normalized*.05f+Vector3.down*.015f;
                s[glove].Tube(knuckle,bent,.013f,.012f,6);
                s[glove].Tube(bent,bent+fore.normalized*.02f+Vector3.down*(.045f+.008f*(k%2)),.012f,.008f,6);
            }
            Straws(cuff+fore.normalized*.01f,fore,12,.11f,.5f);
            // One leg of the trousers reaches the ground, the other is torn off below the knee.
            bool torn=low;
            Vector3 hip=new(side*.10f,.84f,0),knee=new(side*.125f,.47f,torn?.0f:-.09f),foot=new(side*.13f,torn?.27f:.06f,torn?.07f:.02f);
            s[trousers].Skin(new[]{
                Oval(hip,Vector3.down,.06f,.06f,0,10),Oval(Vector3.Lerp(hip,knee,.1f),Vector3.down,.11f,.115f,.02f,10),Oval(Vector3.Lerp(hip,knee,.6f),knee-hip,.092f,.096f,.04f,10),
                Oval(knee,foot-hip,.085f,.088f,.03f,10),Oval(foot,foot-knee,.088f,.092f,.11f,10),Oval(Vector3.Lerp(foot,knee,.15f),foot-knee,.05f,.05f,0,10)});
            Straws(foot,foot-knee,torn?22:12,torn?.17f:.09f,.35f);
        }
        Straws(new(.02f,1.44f,-.17f),new(0,.3f,-1),12,.10f,.9f);

        // A feed sack for a head, fallen to one side, with burnt holes for eyes and a stitched mouth.
        float tip=kind==1?13:-15;
        var neck=new Vector3(.01f,1.50f,-.15f);
        var turn=Quaternion.Euler(-17,0,tip);
        Vector3 H(float x,float y,float z)=>neck+turn*new Vector3(x,y,z);
        Vector3[] Head(float y,float wide,float deep,float forward=0)
        {
            var ring=Oval(Vector3.zero,Vector3.up,wide,deep,.018f,16);
            for(int k=0;k<ring.Length;k++) ring[k]=H(ring[k].x,ring[k].y+y,ring[k].z+forward);
            return ring;
        }
        s[sack].Skin(new[]{Head(-.05f,.085f,.08f),Head(-.065f,.10f,.095f),Head(0,.056f,.054f),Head(.045f,.085f,.09f,-.01f),Head(.10f,.112f,.122f,-.015f),
            Head(.17f,.122f,.13f,-.01f),Head(.235f,.108f,.115f),Head(.28f,.07f,.075f),Head(.295f,0,0)});
        s[f.twine].Skin(new[]{Head(-.014f,.062f,.06f),Head(0,.068f,.066f),Head(.014f,.062f,.06f)});
        foreach(int side in new[]{-1,1})
            s[dark].Turned(H(side*.046f,.178f,-.118f),turn*new Vector3(side*-.30f,0,1),9,(-.012f,0),(-.011f,.014f),(-.004f,side>0?.024f:.020f),(.02f,.022f));
        for(int k=0;k<5;k++)
        {
            float x=-.05f+k*.025f,y=.092f-.012f*Mathf.Cos(x*40);
            s[dark].Box(H(x,y,-.127f+.9f*x*x*6),turn*new Vector3(.006f,0,0),turn*new Vector3(0,.034f,0),turn*new Vector3(0,0,.014f));
            if(k<4) s[dark].Box(H(x+.0125f,y,-.130f+.9f*x*x*6),turn*new Vector3(.027f,.002f,0),turn*new Vector3(0,.006f,0),turn*new Vector3(0,0,.012f));
        }
        // A felt hat with a brim that lost its shape.
        var felt=Leftover.cloth[kind==1?4:2];
        Vector3[] Brim(float y,float r,float sag)
        {
            var ring=new Vector3[18];
            for(int k=0;k<ring.Length;k++)
            {
                float a=k*Mathf.PI*2/ring.Length;
                ring[k]=H(Mathf.Cos(a)*r,y-sag*(1+.8f*Mathf.Sin(a*2+kind))-.03f*Mathf.Sin(a)*-1,Mathf.Sin(a)*r*1.07f-.006f);
            }
            return ring;
        }
        s[felt].Skin(new[]{Brim(.235f,.118f,0),Brim(.228f,.215f,.022f),Brim(.241f,.216f,.022f),Brim(.255f,.128f,0),Brim(.33f,.114f,0),Brim(.362f,.088f,.006f),Brim(.348f,.03f,0),Brim(.345f,0,0)});
        Straws(H(0,.20f,.11f),turn*new Vector3(0,-1,.35f),12,.12f,.45f);
        s.Finish("Scarecrow",true);
        FadeOut(root,.01f);
    }
}
