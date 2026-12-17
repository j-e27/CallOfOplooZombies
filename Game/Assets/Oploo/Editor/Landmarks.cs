using UnityEngine;

public static partial class OplooBuild
{
    // Frustums for the enclosed post mill and church lantern.
    static void Octagon(string mat,Vector3 centre,float lower,float upper,float height,float rotation=0)
    {
        var list=Batch(mat);
        for(int i=0;i<8;i++)
        {
            var a=Quaternion.AngleAxis(rotation+i*45+22.5f,up)*Vector3.right;
            var b=Quaternion.AngleAxis(rotation+i*45+67.5f,up)*Vector3.right;
            var l=centre+lower*a; var r=centre+lower*b;
            var p=centre+upper*a+up*height; var q=centre+upper*b+up*height;
            list.Add(l); list.Add(r); list.Add(p);
            if(upper>0){list.Add(p);list.Add(r);list.Add(q);}
            // Close the soffit of flared roofs as seen from street level.
            if(lower>0){list.Add(centre);list.Add(r);list.Add(l);}
            if(upper>0){list.Add(centre+up*height);list.Add(p);list.Add(q);}
        }
    }

    static void PostMill()
    {
        Vector3 c=new(-42.35f,0,-58.1f);
        void Part(string mat,float x,float y,float z,float w,float h,float d)
            =>Block(mat,c+new Vector3(x,y,z),new Vector3(w,h,d));
        Octagon("MillRoof",c+up*2.52f,4.57f,1.3f,2.65f);
        for(int i=0;i<8;i++)
        {
            var axis=Quaternion.AngleAxis(i*45+22.5f,up)*Vector3.right;
            Beam("Timber",c+axis*4.57f+up*2.53f,c+axis*1.3f+up*5.19f,Vector3.Cross(up,axis),.105f,.11f);
        }
        Part("MillGreen",4.05f,1.08f,0,.13f,2.16f,1.5f);
        Part("Ivory",4.09f,2.25f,0,.16f,.18f,1.78f);
        Part("Ivory",4.13f,1.05f,0,.12f,2.1f,.07f);
        Part("Timber",0,5.25f,0,2.15f,1.4f,2.15f);
        Part("Timber",0,5.66f,0,6.45f,.34f,4.8f);
        Part("Ivory",0,9.9f,0,6.45f,8.35f,5.02f);
        for(int i=0;i<29;i++)
            Part("Board",-2.94f+i*.21f,9.9f,0,.018f,7.77f,5.048f);
        // A timber hood with straight lower flanks and a narrow, rounded ridge.
        var hood=new Vector2[]{new(-2.87f,13.98f),new(-2,15.92f),new(-1.35f,16.42f),
            new(1.35f,16.42f),new(2,15.92f),new(2.87f,13.98f)};
        for(int i=1;i<hood.Length;i++)
        {
            Vector3 Edge(Vector2 pt)=>c+up*pt.y+Vector3.forward*pt.x;
            var a=Edge(hood[i-1]);var b=Edge(hood[i]);
            Beam("SlateTrim",a,b,Vector3.right,.18f,6.94f);
            foreach(float sign in new[]{-1f,1f})
            {
                var axis=Vector3.right*sign;
                var cap=Batch("Graphite");
                cap.Add(c+axis*3.25f+up*13.9f);
                cap.Add((sign>0?a:b)+axis*3.25f);
                cap.Add((sign>0?b:a)+axis*3.25f);
            }
        }
        foreach(float side in new[]{-1f,1f})
        {
            Part("MillGreen",0,5.91f,side*2.56f,6.6f,.43f,.16f);
            Part("MillGreen",0,13.88f,side*2.56f,6.7f,.36f,.16f);
            foreach(float end in new[]{-1f,1f})
            {
                Part("MillGreen",end*3.12f,9.9f,side*2.52f,.36f,8.3f,.18f);
                foreach(float high in new[]{6.15f,13.68f})
                    Part("MillGreen",end*2.88f,high,side*2.54f,.29f,.33f,.11f);
            }
            MillPanel(c,side);
        }
        Part("MillGreen",3.24f,6.03f,0,.13f,.64f,5.1f);
        Part("MillGreen",3.25f,9.95f,0,.14f,8.17f,.22f);
        Part("Timber",-4.1f,5.79f,0,1.82f,.24f,5.4f);
        Part("MillGreen",-3.25f,7,0,.13f,2.25f,1.3f);
        for(int i=0;i<24;i++)
        {
            float z=-2.59f+i*.225f;
            if(Mathf.Abs(z)>.84f) Part("Ivory",-4.94f,6.4f,z,.07f,1.19f,.07f);
            Part("MillGreen",-4.98f-i*.24f,5.81f-i*.247f,0,.32f,.11f,1.72f);
        }
        foreach(float side in new[]{-1f,1f})
        {
            Part("Ivory",-4.94f,6.94f,1.76f*side,.14f,.14f,1.85f);
            Part("Ivory",-4.11f,6.94f,2.58f*side,1.78f,.11f,.11f);
            Part("Ivory",-4.92f,6.39f,2.58f*side,.11f,1.1f,.11f);
            var stair=c+Vector3.forward*side*.88f;
            var foot=stair-Vector3.right*10.62f;
            var top=stair-Vector3.right*4.94f+up*5.82f;
            foreach(float h in new[]{0f,1.02f})
                Beam("MillGreen",foot+up*h,top+up*h,Vector3.forward,.15f,.14f);
            for(int j=0;j<=4;j++)
            {
                var p=Vector3.Lerp(foot,top,j*.25f);
                Beam("MillGreen",p,p+up*1.04f,Vector3.forward,.09f,.09f);
            }
            Beam("Timber",stair-Vector3.right*1.32f+up*5.51f,foot+up*2.21f,Vector3.forward,.24f,.24f);
            Beam("Timber",stair-Vector3.right*3.4f+up*5.56f,foot+up*2.21f,Vector3.forward,.18f,.18f);
        }
    }

    static void ChurchDetail()
    {
        var centre=new Vector3(29.9f,0,143.02f);
        var front=new Vector3(-.936f,0,-.352f).normalized;
        var rotation=Quaternion.LookRotation(front).eulerAngles.y;
        var church=new GameObject("Sint Matthias • tower and churchyard").transform;
        ChurchRooms(church);
        Octagon("Copper",centre+up*22.78f,4.59f,3.98f,.7f,rotation);
        Octagon("Copper",centre+up*23.48f,3.98f,1.13f,5.05f,rotation);
        Octagon("SlateTrim",centre+up*28.53f,1.13f,1.13f,1.8f,rotation);
        Octagon("Copper",centre+up*30.31f,1.56f,.2f,2.52f,rotation);
        Octagon("Gold",centre+up*32.79f,.24f,.2f,.37f);
        for(int i=0;i<8;i++)
        {
            var radial=Quaternion.AngleAxis(45*i+22.5f,up)*front;
            Block("Copper",centre+up*29.43f+radial*1.14f,new(.16f,1.86f,.16f));
            Beam("SlateTrim",centre+up*23.48f+radial*4,centre+up*28.55f+radial*1.14f,
                Vector3.Cross(up,radial),.085f,.085f);
        }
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
                GothicArch(low+up*h,n,w,"Limestone",.105f,mat);
                GothicArch(low+up*h+n*.032f,n,w+.28f,"Plinth",.16f);
                foreach(float side in new[]{-1f,1f})
                {
                    Box("Limestone",low+up*h*.5f+right*(side*w*.5f),right*.13f,up*h,n*.15f);
                }
            }
            if(face%2==0)
            {
                float cut=face==0?3.5f:8;
                Bar("MillBase",0,(20.3f+cut)/2,6.03f,20.3f-cut,.75f);
                if(face==0) foreach(float side in new[]{-1f,1f}) Bar("MillBase",side*2.22f,1.75f,1.56f,3.5f,.75f);
            }
            else Bar("MillBase",0,10.15f,6.03f,20.3f,.75f);
            foreach(float y in new[]{6.5f,12.85f,19.65f,20.25f}) if(face!=2 || y>8) Bar("Sill",0,y,7.2f,.17f,1.31f);
            Bar("Plinth",0,19.38f,7.05f,.28f,1.14f);
            GothicArch(plane+up*16.36f+n*.47f,n,4.1f,"Plinth",.23f);
            foreach(float side in new[]{-1f,1f})
            {
                Bar("MillBase",side*2.91f,10.35f,.7f,20.7f,1.15f);
                Arch(side*.92f,7.15f,1.17f,3.52f,"Plinth");
                Arch(side*.91f,13.72f,1.12f,3.4f,"SlateTrim");
                for(int k=0;k<6;k++) Bar("Ink",side*.91f,14.12f+k*.54f,1.02f,.15f,1.03f);
            }
            for(int k=-4;k<=4;k++) Bar("Limestone",k*.56f,19.95f,.17f,.58f,1.02f);
            var pinnacle=plane+right*3.13f+up*20.45f;
            Octagon("MillBase",pinnacle,.39f,.36f,1.18f);
            Octagon("Sill",pinnacle+up*1.16f,.46f,0,.92f);
            var dial=plane+up*21.61f+n*.19f;
            Box("MillBase",centre+up*21.49f+n*2.88f,right*6.14f,up*2.64f,n*.35f);
            Disc(dial,n,1.1f,"Gold");
            Disc(dial+n*.02f,n,1.03f,"Ink");
            for(int i=0;i<12;i++)
            {
                var radial=Quaternion.AngleAxis(30*i,n)*up;
                Beam("Gold",dial+n*.05f+radial*.77f,dial+n*.05f+radial*.99f,n,.067f,.025f);
            }
            Beam("Gold",dial+n*.07f,dial+n*.07f+up*.91f,n,.056f,.032f);
            Beam("Gold",dial+n*.08f,dial+n*.08f+right*.49f+up*.31f,n,.08f,.032f);
            Disc(dial+n*.107f,n,.096f,"Gold");
            // Four small dormers punctuate the lower slope of the spire.
            var dormer=centre+up*24.16f+n*3.54f;
            Box("SlateTrim",dormer,right*1.07f,up*1.35f,n*1.14f);
            for(int j=-1;j<=1;j++)
                Panel("Pane",dormer+right*j*.28f+n*.58f,right*.22f,up*.75f);
            foreach(float side in new[]{-1f,1f})
                Beam("Copper",dormer+up*.67f+right*side*.73f,dormer+up*1.47f,n,.18f,1.75f);
            if(face==0)
            {
                GothicArch(plane+up*3.55f+n*.46f,n,2.81f,"Limestone",.13f,"Glass");
                foreach(float side in new[]{-1f,1f})
                {
                    Bar("Limestone",side*1.45f,1.75f,.15f,3.5f,.91f);
                    Bar("MillRed",side*2.04f,1.74f,1.04f,3.46f,1);
                    foreach(float y in new[]{.7f,2.8f}) Bar("Ink",side*2.04f,y,.84f,.09f,1.04f);
                }
                Disc(plane+n*.51f+up*4.22f,n,.46f,"Frame");
                Disc(plane+n*.53f+up*4.22f,n,.35f,"Glass");
                Bar("Limestone",0,3.55f,2.87f,.14f,.87f);
            }
        }
        var turret=centre+new Vector3(2.42f,0,-3.36f);
        Barrier(church,"Stair tower",turret+up*6.37f,new(2.1f,12.76f,2.1f),Quaternion.LookRotation(front));
        Octagon("MillBase",turret,1.26f,1.26f,12.76f);
        Octagon("Limestone",turret+up*12.7f,1.4f,1.4f,.19f);
        Octagon("Copper",turret+up*12.89f,1.46f,0,2.33f);
        var porch=new Vector3(30.58f,0,148.38f);
        Barrier(church,"Chapel",porch+up*3.35f,new(4.06f,6.7f,4.06f),Quaternion.LookRotation(front));
        Octagon("MillBase",porch,2.46f,2.46f,6.69f,rotation);
        Octagon("Sill",porch+up*6.66f,2.58f,2.58f,.18f,rotation);
        Octagon("Copper",porch+up*6.84f,2.6f,.06f,2.7f,rotation);
        var roundel=porch+front*2.29f+up*3.1f;
        Disc(roundel,front,.57f,"Limestone");
        Disc(roundel+front*.016f,front,.435f,"Glass");
        for(int i=-1;i<=1;i++)
            Panel("Ink",roundel+front*.023f+up*i*.17f,Vector3.Cross(up,front)*.74f,up*.036f);
        var doorNormal=Vector3.Cross(up,front);
        var jamb=new Vector3(31.67f,.06f,150.55f);
        var along=Vector3.Cross(up,doorNormal);
        Panel("Timber",jamb+up*1.12f,along*1.32f,up*2.24f);
        GothicArch(jamb+up*2.24f,doorNormal,1.35f,"Plinth",.16f,"Glass");
        foreach(float side in new[]{-1f,1f})
            Box("Plinth",jamb+along*side*.685f+up*1.12f,along*.14f,up*2.24f,doorNormal*.16f);
        Box("Ink",jamb+up*1.12f+doorNormal*.03f,along*.065f,up*2.24f,doorNormal*.04f);
        foreach(float height in new[]{3.5f,8.48f})
        {
            var slit=turret+Vector3.back*1.185f+up*height;
            Block("Ink",slit,new(.16f,1.04f,.05f));
            foreach(float y in new[]{-.55f,.55f}) Block("Limestone",slit+up*y,new(.36f,.11f,.17f));
        }
        Churchyard(church);
        // Anonymous memorials on the east side of the church.
        for(int row=0;row<5;row++)
        for(int j=0;j<7;j++)
        {
            var q=new Vector3(69+row*2.62f,0,147+j*1.7f-row*.15f);
            Barrier(church,"Memorial",q+up*.57f+Vector3.right*.8f,new(.19f,1.16f,.76f),Quaternion.identity);
            // The stone footprint rises above the controller step offset.
            var bed=new Vector3(1.86f,.46f,.82f);
            Barrier(church,"Grave bed",q+up*.23f,bed,Quaternion.identity);
            Block("Sill",q+up*.19f,new(1.8f,.38f,.76f));
            Block("Limestone",q+up*.42f,new(bed.x,.08f,bed.z));
            Block("Soil",q+up*.47f+Vector3.left*.09f,new(1.45f,.02f,.62f));
            Block("Graphite",q+up*.81f+Vector3.right*.693f,new(.027f,.36f,.48f));
            foreach(float h in new[]{.78f,.84f,.90f})
                Block("Bronze",q+up*h+Vector3.right*.676f,new(.012f,.02f,h>.88f?.19f:.31f));
            Block("Sill",q+up*.62f+Vector3.right*.8f,new(.19f,1.1f,.76f));
        }
    }
}
