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
