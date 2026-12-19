using System.Collections.Generic;
using UnityEngine;

public static partial class OplooBuild
{
    // Keep the 3DBAG roof and buttresses. Clip just the two end panels.
    static void OpenChurch(List<Vector3> v,ref int split)
    {
        var kept=new List<Vector3>();
        var doors=new List<Vector3>();
        for(int i=0;i<split;i+=3)
        {
            bool end=true;
            for(int j=0;j<3;j++)
            {
                var p=v[i+j]-NightWatch.SurveyChurch;
                float x=Vector3.Dot(p,NightWatch.Nave);
                end &= Mathf.Abs(x+2.03f)<.09f || Mathf.Abs(x-35.2f)<.09f;
            }
            (end?doors:kept).AddRange(v.GetRange(i,3));
        }
        int count=doors.Count;
        OpenGroundFloor(doors,ref count);
        kept.AddRange(doors);
        v.RemoveRange(0,split);
        v.InsertRange(0,kept);
        split=kept.Count;
    }

    static void ChurchRooms(Transform root)
    {
        var x=NightWatch.Nave;
        var z=NightWatch.Aisle;
        var rot=Quaternion.LookRotation(z);
        Vector3 P(float a,float b,float c)=>NightWatch.SurveyChurch+a*x+b*up+c*z;
        void Part(string m,float a,float b,float c,float w,float h,float d,bool solid=false)
        {
            Box(m,P(a,b,c),x*w,up*h,z*d);
            if(solid) Barrier(root,m,P(a,b,c),new(w,h,d),rot);
        }
        Part("Limestone",15.95f,.025f,0,38.85f,.05f,5.4f);
        Part("Pavers",18,.035f,0,30,.07f,10.38f);
        Part("Rug",15,.075f,0,30,.01f,2.1f);
        Part("Timber",14.75f,9.3f,0,36,.24f,10.42f);
        Part("MillBase",35.15f,1.56f,-1.17f,.26f,3.12f,4.76f,true);
        Part("MillBase",35.15f,1.56f,3.88f,.26f,3.12f,1.04f,true);
        Part("Plinth",35.16f,6.19f,0,.22f,6.14f,8.8f);
        Part("Timber",33.95f,9.3f,0,2.46f,.24f,8.8f);
        Part("Limestone",35.14f,3.13f,2.29f,.45f,.18f,2.46f);
        foreach(float side in new[]{-1f,1f})
        {
            Part("MillBase",0,4,side*2.85f,6,8,.42f,true);
            Part("MillBase",-3,1.75f,side*2.15f,.7f,3.5f,1.46f,true);
            Part("Plinth",3.12f,4,side*3.94f,.38f,8,2.62f,true);
            Part("Plinth",18,4.64f,side*5.31f,30,9.28f,.24f,true);
            Part("MillBase",33.99f,4,side*4.52f,2.16f,8,1.62f,true);
            Part("Sill",18,.72f,side*5.13f,30,.18f,.18f);
            Part("Gold",15,.085f,side*.96f,30,.012f,.04f);
            for(int i=0;i<6;i++)
            {
                float a=5.8f+i*4.8f;
                Part("Limestone",a-2.27f,4,side*4.96f,.42f,8,.52f,true);
                var n=-z*side;
                var spring=P(a,5.86f,side*5.11f);
                GothicArch(spring,n,2.68f,"Limestone",.13f,"Pane");
                Disc(spring+n*.09f+up*.48f,n,.46f,"Gold");
                Disc(spring+n*.11f+up*.48f,n,.33f,"MillRed");
                for(int j=-2;j<=2;j++)
                {
                    Part("Ink",a+j*.53f,3.86f,side*5.12f,.55f,4,.09f);
                    for(int k=0;k<8;k++)
                    {
                        string glass=j==0 || k==5?"Gold":(k+Mathf.Abs(j))%3==0?"MillRed":"Pane";
                        Part(glass,a+j*.53f,2.11f+k*.5f,side*5.04f,.47f,.44f,.055f);
                    }
                }
                Part("Limestone",a,1.82f,side*5.06f,2.91f,.14f,.38f);
                Beam("Oak",P(a-2.27f,6.12f,side*4.93f),P(a-2.27f,9,0),x,.25f,.37f);
            }
            for(int i=0;i<8;i++)
            {
                if(i==4) continue;
                float a=11+i*2.22f;
                Part("Oak",a,.52f,side*2.52f,.68f,.13f,2.46f);
                Part("Timber",a-.32f,.74f,side*2.52f,.11f,.79f,2.46f);
                foreach(float d in new[]{1.35f,3.69f}) Part("Oak",a,.52f,side*d,.8f,.96f,.13f);
                Barrier(root,"Pew",P(a,.57f,side*2.52f),new(.8f,1.05f,2.46f),rot);
            }
            for(int i=0;i<5;i++)
            {
                float a=28.7f+i*.21f;
                Part("Brass",a,.55f,side*2.14f,.08f,1.02f,.08f);
                Part("Ivory",a,1.2f,side*2.14f,.09f,.38f,.09f);
                Part("Amber",a,1.45f,side*2.14f,.045f,.115f,.045f);
                // Floor-standing candle: a tight box stops the character controller and the
                // path walkers without narrowing the walkway around the altar.
                Barrier(root,"Candle",P(a,.56f,side*2.14f),new(.15f,1.12f,.15f),rot);
            }
        }
        Part("Limestone",29.1f,.63f,0,1.13f,1.16f,3.54f,true);
        Part("Ivory",29.1f,1.25f,0,1.32f,.11f,3.8f);
        Part("Rug",28.49f,.95f,0,.06f,.64f,1.05f);
        Part("Oak",34.93f,4.5f,0,.19f,5.1f,.26f);
        Part("Oak",34.93f,5.43f,0,.19f,.25f,2.91f);
        // Narrow staircase tucked against the south wall of the tower.
        var foot=P(9,.08f,-1.79f);
        var top=P(1,5.46f,-1.79f);
        var ramp=Quaternion.LookRotation(z)*Quaternion.Euler(0,0,-33.92f);
        Barrier(root,"Choir stair",(foot+top)*.5f-ramp*up*.09f,new(9.65f,.18f,1.48f),ramp);
        for(int i=0;i<32;i++)
            Part("Oak",8.875f-.25f*i,.08f+.1681f*i,-1.79f,.255f,.16f,1.49f);
        Part("Timber",-.81f,5.35f,0,3.64f,.22f,5.27f,true);
        foreach(float s in new[]{-1f,1f})
        {
            var rail=up*.89f+z*s*.72f;
            Beam("Oak",foot+rail,top+rail,z,.09f,.09f);
            Barrier(root,"Stair rail",(foot+top)*.5f+rail-up*.36f,new(9.65f,.84f,.095f),ramp);
            for(int i=0;i<9;i++)
                Beam("Timber",Vector3.Lerp(foot,top,i/8f)+rail-up*.92f,Vector3.Lerp(foot,top,i/8f)+rail,z,.07f,.07f);
        }
        Part("Oak",1,5.99f,.8f,.11f,1.09f,3.55f,true);
        Part("Oak",-.8f,8.52f,0,.32f,.32f,5.31f);
        Octagon("Bronze",P(-.8f,7.53f,0),.59f,.27f,.85f);
        Octagon("Brass",P(-.8f,7.49f,0),.64f,.64f,.1f);
        ChurchDressing();
    }

    // ---------- WS-6b: nave and chancel furnishings (batched, no colliders) ----------
    // Everything sits on existing pews/altar/ledges or flat on the walls so the nave floor,
    // the aisle and the choir stair keep their walkable envelope.
    static void ChurchDressing()
    {
        var x=NightWatch.Nave;
        var z=NightWatch.Aisle;
        Vector3 P(float a,float b,float c)=>NightWatch.SurveyChurch+a*x+b*up+c*z;
        var rng=new System.Random(6412);

        // Hymn books and the odd left coat on the pews (seats top y 0.585, backs top y 1.135).
        float[] pews={11f,13.22f,15.44f,17.66f,22.1f,24.32f,26.54f,28.76f};
        string[] covers={"Ink","Rug","Door","Couch","SlateTrim"};
        foreach(float a in pews)
        foreach(float side in new[]{-1f,1f})
        {
            int count=1+rng.Next(2);
            for(int i=0;i<count;i++)
            {
                float c=side*(1.52f+1.9f*(float)rng.NextDouble());
                float da=(float)rng.NextDouble()*.24f-.12f;
                var q=Quaternion.AngleAxis(((float)rng.NextDouble()-.5f)*22f,up);
                Box(covers[rng.Next(covers.Length)],P(a+.05f+da,.601f,c),q*x*.19f,up*.032f,q*z*.135f);
                Box("Ivory",P(a+.05f+da,.622f,c),q*x*.165f,up*.012f,q*z*.11f);
            }
        }
        // Folded coat over a backrest, scarf left on the next pew.
        Box("SlateTrim",P(17.34f,1.17f,2.3f),x*.46f,up*.07f,z*.36f);
        Box("SlateTrim",P(17.13f,1.02f,2.3f),x*.1f,up*.29f,z*.3f);
        Box("SlateTrim",P(17.34f,1.15f,1.72f),x*.4f,up*.06f,z*.12f);
        Box("Fabric",P(24.0f,1.15f,2.9f),x*.26f,up*.03f,z*.14f);
        Box("Fabric",P(23.93f,1.0f,2.9f),x*.03f,up*.31f,z*.13f);
        Box("Fabric",P(24.15f,.62f,2.9f),x*.24f,up*.025f,z*.13f);

        // Altar (top ivory slab y 1.305, a 28.44..29.76): linen runner, brass cross, candlesticks,
        // chalice, open missal and alms dish.
        Box("Linen",P(28.445f,1.0f,0),x*.016f,up*.66f,z*1.78f);
        Box("Linen",P(28.47f,1.15f,0),x*.02f,up*.09f,z*1.8f);
        Box("Rug",P(28.432f,1.34f,0),x*.016f,up*.055f,z*.36f);
        Box("Linen",P(29.06f,1.313f,0),x*1.28f,up*.016f,z*1.78f);
        const float slab=1.322f;
        Octagon("Brass",P(29.22f,slab,0),.1f,.065f,.05f);
        Octagon("Brass",P(29.22f,slab+.05f,0),.062f,.035f,.05f);
        Box("Brass",P(29.22f,slab+.38f,0),x*.05f,up*.56f,z*.05f);
        Box("Brass",P(29.22f,slab+.4f,0),x*.05f,up*.05f,z*.3f);
        foreach(float c in new[]{-1.2f,1.2f})
        {
            Octagon("Brass",P(29.3f,slab,c),.085f,.04f,.035f);
            Octagon("Brass",P(29.3f,slab+.035f,c),.028f,.022f,.24f);
            Octagon("Brass",P(29.3f,slab+.275f,c),.055f,.03f,.03f);
            Octagon("Ivory",P(29.3f,slab+.305f,c),.027f,.027f,.16f);
            Octagon("Amber",P(29.3f,slab+.465f,c),.016f,.006f,.05f);
        }
        Octagon("Gold",P(28.98f,slab,.64f),.05f,.028f,.018f);
        Octagon("Gold",P(28.98f,slab+.018f,.64f),.022f,.02f,.09f);
        Octagon("Gold",P(28.98f,slab+.108f,.64f),.02f,.058f,.09f);
        Box("Ink",P(28.92f,slab+.011f,-.74f),x*.27f,up*.022f,z*.36f);
        Box("Ivory",P(28.92f,slab+.025f,-.74f),x*.24f,up*.016f,z*.32f);
        Box("Rug",P(28.92f,slab+.036f,-.74f),x*.02f,up*.008f,z*.28f);
        Octagon("Brass",P(29.02f,1.305f,-1.45f),.09f,.115f,.022f);

        // Chancel: oak stall backs over the stone ledge on both side walls (ledge top y 0.81),
        // books left on the ledge.
        foreach(float side in new[]{-1f,1f})
        {
            Box("Oak",P(32.04f,1.47f,side*5.125f),x*1.68f,up*1.3f,z*.13f);
            Box("Oak",P(32.04f,2.155f,side*5.08f),x*1.82f,up*.09f,z*.24f);
            foreach(float a in new[]{31.45f,32.0f,32.55f})
                Box("Timber",P(a,1.47f,side*5.045f),x*.07f,up*1.26f,z*.06f);
            foreach(float a in new[]{31.72f,32.28f})
            {
                Disc(P(a,1.72f,side*5.052f),-z*side,.13f,"MillRed");
                Disc(P(a,1.72f,side*5.045f),-z*side,.082f,"Gold");
            }
            foreach(float a in new[]{31.72f,32.28f})
                Box("Ink",P(a,.83f,side*5.11f),x*.2f,up*.04f,z*.15f);
            Box("Ivory",P(31.72f,.852f,side*5.11f),x*.17f,up*.012f,z*.125f);

            // Votive lights in brass cups along the wall ledge (clear of the ChoirWall buy at a 6).
            foreach(float a in new[]{12.4f,15.6f,19.0f,22.4f,25.8f})
            {
                Octagon("Brass",P(a,.81f,side*5.11f),.034f,.026f,.022f);
                Octagon("Ivory",P(a,.832f,side*5.11f),.02f,.02f,.07f);
                Octagon("Amber",P(a,.902f,side*5.11f),.012f,.005f,.036f);
            }
        }

        // Stations of the Cross on the pilasters (inner face c ±4.70) and memorial plaques
        // in the bays between the gothic windows (wall face c ±5.19).
        float[] bays={8.33f,13.13f,17.93f,22.73f,27.53f};
        for(int i=0;i<bays.Length;i++)
        foreach(float side in new[]{-1f,1f})
            DetailPicture(P(bays[i],2.28f,side*4.70f),-z*side,.44f,.62f,i*2+(side>0?1:0),"Oak");
        void Plaque(float a,float side,string line,string year)
        {
            var centre=P(a,2.42f,side*5.16f);
            var n=-z*side;
            Box("Limestone",centre,x*.86f,up*.56f,z*.06f);
            Box("Plinth",centre-up*.31f,x*.92f,up*.07f,z*.09f);
            Lettering(line,centre+n*.045f+up*.08f,n,.085f,0,"Ink");
            Lettering(year,centre+n*.045f-up*.09f,n,.08f,0,"Ink");
        }
        Plaque(7.63f,1f,"HIC IACET","ANNO 1742");
        Plaque(7.63f,-1f,"ANNO 1758","HIC IACET");
        Plaque(26.83f,1f,"ANNO 1714","HIC IACET");
        Plaque(26.83f,-1f,"HIC IACET","ANNO 1785");
    }

    static void Churchyard(Transform root)
    {
        void Fence(float a,float b,float c,float d)
        {
            Vector3 start=new(a,0,b),end=new(c,0,d);
            float length=(end-start).magnitude;
            var axis=(end-start).normalized;
            var n=Vector3.Cross(axis,up);
            Barrier(root,"Iron fence",(start+end)/2+up*.7f,new(length,1.4f,.16f),Quaternion.LookRotation(n));
            foreach(float h in new[]{.38f,1.19f}) Box("Ink",(start+end)/2+up*h,axis*length,up*.06f,n*.09f);
            int steps=Mathf.CeilToInt(length/.24f);
            for(int i=0;i<=steps;i++)
            {
                var p=Vector3.Lerp(start,end,(float)i/steps);
                if(i==0 || i==steps)
                {
                    Block("MillBase",p+up*.83f,new(.49f,1.66f,.49f));
                    Block("Limestone",p+up*1.68f,new(.6f,.13f,.6f));
                }
                else Box("Graphite",p+up*.69f,axis*.048f,up*1.38f,n*.05f);
                if(i%5==1)
                {
                    Crown(p+up*.17f,.31f,"Hedge");
                    CrownCards("OplooFoliageHedge",p+up*.17f,.31f,i*11+3,1,1);
                }
            }
        }
        Fence(65,141,65,157);
        Fence(65,160,65,169);
        Fence(65,141,71,141);
        Fence(74,141,86,141);
        Fence(86,141,86,169);
        Fence(65,169,74,169);
        Fence(77,169,86,169);
        for(int i=0;i<5;i++)
        {
            var p=new Vector3(69+i*3.1f,0,164);
            Block("Plinth",p+up*.19f,new(1.48f,.38f,.84f));
            Block("Limestone",p+up*.87f,new(.18f,1.41f,.21f));
            Block("Limestone",p+up*1.19f,new(.18f,.18f,.83f));
            Barrier(root,"Cross",p+up*.62f,new(1.48f,1.24f,.84f),Quaternion.identity);
            // Raised grave mound with grass and moss around the cross foot.
            Mound("Soil",p+up*.38f+Vector3.left*.62f,.62f,.34f,.16f,10,3);
            Crown(p+up*.3f+Vector3.right*.75f,.39f,"Leaf");
            CrownCards("OplooFoliageGrass",p+up*.52f+Vector3.left*.62f,.3f,i*17+5,2,2);
            CrownCards("OplooFoliageHedge",p+up*.3f+Vector3.right*.75f,.39f,i*13+1,1,1);
            Mound("Moss",p+up*.39f+Vector3.right*.62f,.22f,.16f,.07f,8,2);
            Mound("Moss",p+up*.39f+Vector3.forward*.4f,.16f,.15f,.06f,8,2);
        }
    }
}
