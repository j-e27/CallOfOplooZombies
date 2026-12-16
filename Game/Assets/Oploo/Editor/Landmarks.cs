using UnityEngine;

public static partial class OplooBuild
{
    // Frustums for the enclosed post mill and church lantern.
    static void Octagon(string mat,Vector3 centre,float lower,float upper,float height)
    {
        var list=Batch(mat);
        for(int i=0;i<8;i++)
        {
            var a=Quaternion.AngleAxis(i*45+22.5f,up)*Vector3.right;
            var b=Quaternion.AngleAxis(i*45+67.5f,up)*Vector3.right;
            var l=centre+lower*a; var r=centre+lower*b;
            var p=centre+upper*a+up*height; var q=centre+upper*b+up*height;
            list.Add(l); list.Add(r); list.Add(p);
            if(upper>0){list.Add(p);list.Add(r);list.Add(q);}
        }
    }

    static void PostMill()
    {
        Vector3 c=new(-42.35f,0,-58.1f);
        void Part(string mat,float x,float y,float z,float w,float h,float d)
            =>Block(mat,c+new Vector3(x,y,z),new Vector3(w,h,d));
        Octagon("MillBase",c,4.35f,4.32f,2.52f);
        Octagon("SlateTrim",c+up*2.52f,4.57f,1.3f,2.65f);
        Part("MillGreen",4.05f,1.08f,0,.13f,2.16f,1.5f);
        Part("Ivory",4.09f,2.25f,0,.16f,.18f,1.78f);
        Part("Ivory",4.13f,1.05f,0,.12f,2.1f,.07f);
        Part("Timber",0,5.25f,0,1.6f,1.4f,1.6f);
        Part("Ivory",0,9.9f,0,6.45f,8.35f,5.02f);
        for(int i=0;i<31;i++)
            Part("Board",0,6+i*.26f,0,6.49f,.022f,5.05f);
        for(int i=0;i<16;i++)
        {
            float t=(i+.5f)/16;
            Part("SlateTrim",0,14+i*.125f,0,6.88f,.16f,5.62f*Mathf.Sqrt(1-t*t));
        }
        foreach(float side in new[]{-1f,1f})
        {
            Part("MillGreen",0,5.91f,side*2.56f,6.6f,.37f,.16f);
            Part("MillGreen",0,13.88f,side*2.56f,6.7f,.24f,.16f);
            foreach(float end in new[]{-1f,1f})
                Part("MillGreen",end*3.2f,9.9f,side*2.52f,.18f,8.3f,.18f);
            for(int i=0;i<2;i++)
            {
                Part("MillGreen",-1.82f,7.36f+i*4.42f,side*2.55f,.81f,1.12f,.09f);
                Part("Glass",-1.82f,7.36f+i*4.42f,side*2.61f,.63f,.91f,.06f);
            }
            // Painted six-point motif on both sides.
            for(int i=0;i<6;i++)
            {
                var radial=Quaternion.AngleAxis(i*60,Vector3.forward)*up;
                var edge=Vector3.Cross(Vector3.forward*side,radial);
                var centre=c+new Vector3(.35f,9.9f,2.57f*side);
                var list=Batch(i%2==0?"MillRed":"MillGreen");
                list.Add(centre-edge*.51f);list.Add(centre+radial*1.72f);list.Add(centre+edge*.51f);
            }
        }
        Part("MillGreen",3.24f,6.03f,0,.13f,.64f,5.1f);
        Part("MillGreen",3.25f,9.95f,0,.14f,8.17f,.22f);
        Part("Timber",-4.1f,5.79f,0,1.82f,.24f,5.4f);
        Part("MillGreen",-3.25f,7,0,.13f,2.25f,1.3f);
        for(int i=0;i<24;i++)
        {
            float z=-2.59f+i*.225f;
            if(Mathf.Abs(z)>.84f) Part("MillRed",-4.94f,6.4f,z,.09f,1.19f,.08f);
            Part("MillGreen",-4.98f-i*.24f,5.81f-i*.247f,0,.32f,.11f,1.72f);
        }
        foreach(float side in new[]{-1f,1f})
        {
            Part("MillGreen",-4.94f,6.94f,1.76f*side,.14f,.14f,1.85f);
            var beam=new Vector3(5.85f,5.97f,0);
            Box("MillGreen",c+new Vector3(-7.88f,3.8f,side*.88f),beam,
                Vector3.Cross(Vector3.forward,beam.normalized)*.14f,Vector3.forward*.14f);
        }
    }

    // Approximate frontage on the road-facing edge of each surveyed footprint.
    static void Venue(string name,Vector3 c,Vector3 n,bool cafe)
    {
        var right=Vector3.Cross(up,n);
        var width=cafe?4.7f:7.7f;
        var root=new GameObject(name).transform;
        var sign=c+up*2.99f+n*.36f;
        Box("MillGreen",sign,right*width,up*.86f,n*.21f);
        var label=new GameObject(name+" sign").AddComponent<TextMesh>();
        label.transform.SetParent(root);
        label.transform.SetPositionAndRotation(sign+n*.13f,Quaternion.LookRotation(-n,up));
        label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
        label.anchor=TextAnchor.MiddleCenter;
        label.fontSize=72;
        label.characterSize=cafe?.096f:.082f;
        label.text=name;
        Box("Door",c+up*1.24f+n*.26f,right*2.5f,up*2.48f,n*.27f);
        for(int i=-1;i<=1;i+=2)
        {
            Box("Glass",c+up*1.42f+n*.41f+right*(.6f*i),right*1.02f,up*1.6f,n*.05f);
            Box("Frame",c+up*1.24f+n*.45f+right*(.14f*i),right*.04f,up*.52f,n*.07f);
        }
        Box("Timber",c+up*2.5f+n*1.05f,right*width,up*.14f,n*2);
        for(int i=0;i<16;i++)
            Box(i%2==0?"Frame":cafe?"MillRed":"MillGreen",c+up*2.43f+n*2.04f+right*(width*((i+.5f)/16-.5f)),right*(width/16),up*.23f,n*.08f);
        if(!cafe)
        {
            Box("Footway",c+n*2.7f,right*7.9f,up*.1f,n*5.4f);
            return;
        }
        Box("Grass",c+n*5f,right*11,up*.07f,n*10);
        Box("Pavers",c+n*8.15f,right*1.7f,up*.12f,n*3.68f);
        foreach(int side in new[]{-1,1})
            for(int j=0;j<10;j++)
                Crown(c+right*(side*4.24f)+n*(.5f+j*.62f)+up*.48f,.57f,j%2==0?"Leaf":"Hedge");
        Box("Footway",c+n*3.2f,right*8,up*.15f,n*6.4f);
        foreach(int i in new[]{-1,1})
        {
            var p=c+n*3.25f+right*(i*2.38f);
            Solid(root,"Oak",p+up*.87f,new(1.48f,.13f,1.46f));
            Block("Timber",p+up*.42f,new(.2f,.84f,.2f));
            Block("Timber",p+up*1.8f,new(.08f,1.8f,.08f));
            Octagon("MillRed",p+up*2.48f,1.56f,.07f,.47f);
            Octagon("MillRed",p+up*2.34f,1.56f,1.56f,.14f);
            foreach(float side in new[]{-1f,1f})
                Solid(root,"Door",p+n*side*1.06f+up*.31f,new(.58f,.52f,.58f));
        }
    }

    static void ChurchDetail()
    {
        var centre=new Vector3(29.9f,0,143.02f);
        var front=new Vector3(-.936f,0,-.352f);
        for(int face=0;face<4;face++)
        {
            Vector3 n=Quaternion.AngleAxis(90*face,up)*front;
            Vector3 right=Vector3.Cross(up,n);
            var plane=centre+n*2.96f;
            void Bar(string mat,float x,float y,float w,float h,float depth)
                =>Box(mat,plane+right*x+up*y,right*w,up*h,n*depth);
            void Arch(float x,float baseY,float w,float h,string mat)
            {
                var low=plane+right*x+up*baseY+n*.4f;
                Panel(mat,low+up*h*.5f,right*w,up*h);
                var tri=Batch(mat);
                tri.Add(low+up*h-right*w*.5f);tri.Add(low+up*h+right*w*.5f);tri.Add(low+up*(h+w*.76f));
                foreach(float side in new[]{-1f,1f})
                {
                    Vector3 beam=right*(w*.5f*side)+up*(w*.76f);
                    Box("Limestone",low+up*(h+w*.76f)-beam/2,beam,Vector3.Cross(n,beam.normalized)*.1f,n*.15f);
                    Box("Limestone",low+up*h*.5f+right*(side*w*.5f),right*.13f,up*h,n*.15f);
                }
            }
            Bar("MillBase",0,10.15f,6.03f,20.3f,.75f);
            foreach(float y in new[]{6.5f,12.85f,19.65f,20.25f}) Bar("Limestone",0,y,6.9f,.22f,1.03f);
            foreach(float side in new[]{-1f,1f})
            {
                Bar("MillBase",side*2.91f,10.35f,.7f,20.7f,1.15f);
                Arch(side*.92f,7.15f,1.17f,3.52f,"Plinth");
                Arch(side*.91f,13.72f,1.12f,3.4f,"SlateTrim");
                for(int k=0;k<8;k++) Bar("Timber",side*.91f,13.95f+k*.39f,.99f,.09f,.89f);
            }
            for(int k=-4;k<=4;k++) Bar("Limestone",k*.56f,19.95f,.17f,.58f,1.02f);
            Octagon("Copper",plane+right*2.96f+up*20.55f,.53f,0,2.56f);
            if(face==0)
            {
                Arch(0,.04f,2.81f,3.51f,"Door");
                Bar("Timber",0,1.74f,.09f,3.48f,.87f);
                Bar("Limestone",0,3.55f,2.87f,.14f,.87f);
            }
        }
        Octagon("Copper",centre+up*20.32f,4.38f,1.13f,5.9f);
        Octagon("SlateTrim",centre+up*26.22f,1.13f,1.13f,1.8f);
        for(int i=0;i<8;i++)
            Block("Copper",centre+up*27.12f+Quaternion.AngleAxis(45*i,up)*Vector3.right*1.14f,new(.16f,1.86f,.16f));
        Octagon("Copper",centre+up*28,1.56f,0,4.8f);
        // Anonymous memorials on the east side of the church.
        for(int row=0;row<5;row++)
        for(int j=0;j<7;j++)
        {
            var q=new Vector3(69+row*2.62f,0,147+j*1.7f-row*.15f);
            Block("Limestone",q+up*.13f,new(1.86f,.25f,.82f));
            Block("Sill",q+up*.62f+Vector3.right*.8f,new(.19f,1.1f,.76f));
        }
    }
}
