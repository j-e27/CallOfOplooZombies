using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

public sealed partial class WatchView
{
    // Where the infected climb out of the ground. These stand in the shortened village of a match.
    void BuildCracks(PavingMap paving)
    {
        var ruins=new Ruins(new List<Opening>(),VillageSurface("Rose"))
        {
            // The Vloetweg has its own brick road on top of the survey, without weather.
            ground=p=>HousePaths.AtSchool(p) || VillageBoundary.OnRoad(p)?("Pavers",false):(paving.At(p)??"Pavers",true),
            dirt=streetDirt,lifted=LiftedStones
        };
        var parent=Group(root,"Burst ground",Vector3.zero);
        for(int i=0;i<NightWatch.Cracks.Count;i++)
        {
            var p=NightWatch.Cracks[i];
            bool school=HousePaths.AtSchool(p),soft=p.z< -76 && !school && !VillageBoundary.OnRoad(p) || p.z>32 && p.z<60;
            ruins.Mouth(parent,new(p.x,school?.080f:.042f,p.z),soft,i);
            // Somebody stood here when the first one came up.
            if(i%2==0) ruins.Blood(parent,new(p.x+1.15f*Mathf.Cos(i*2.4f),school?.081f:.043f,p.z+1.15f*Mathf.Sin(i*2.4f)),1.15f,.8f,i*51,i+.3f);
        }
        ruins.Finish("cracks");
    }

    sealed partial class Ruins
    {
        // A dried pool on the ground. `yaw` turns the long side, in degrees.
        public void Blood(Transform parent,Vector3 p,float length,float width,float yaw,float seed)
        {
            float a=yaw*Mathf.Deg2Rad;
            var right=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            At(parent,p).holes.Patch(p,up,right,Vector3.Cross(right,up),new(length*1.35f,width*1.35f),seed,RuinMesh.Kind.Blood);
        }
        // Soot on a wall, from the top of a window upwards.
        public void Soot(Transform parent,Vector3 top,Vector3 n,Vector2 half,float seed)
            =>At(parent,top).holes.Patch(top,n,Vector3.Cross(up,n),up,half,seed,RuinMesh.Kind.Soot);
        // A star of cracks around a hole that is just wide enough for shoulders.
        public void Mouth(Transform parent,Vector3 p,bool soft,int seed)
        {
            random=new System.Random(seed*73+11);
            var plot=At(parent,p);
            float start=Range(0,Mathf.PI);
            var long1=new Vector3(Mathf.Cos(start),0,Mathf.Sin(start));
            var aside=Vector3.Cross(up,long1);
            var hole=new List<Vector3>();
            for(int i=0;i<=8;i++) hole.Add(p+long1*((i-4)*.17f)+aside*Range(-.05f,.05f)+up*.004f);
            plot.holes.Strip(hole,up,i=>.36f*Mathf.Sqrt(Mathf.Max(0,1-(i-4)*(i-4)/16f)),.85f,.9f,Range(0,40),RuinMesh.Kind.Fissure);
            for(int k=0;k<5;k++)
            {
                float a=start+(k+Range(-.25f,.25f))*Mathf.PI*2/5+.5f,reach=Range(.9f,1.9f);
                var line=new List<Vector3>();
                for(int i=0;i<=6;i++)
                {
                    float bend=a+Mathf.Sin(i*1.3f+k)*.16f;
                    line.Add(p+new Vector3(Mathf.Cos(bend),0,Mathf.Sin(bend))*(.22f+reach*i/6f));
                }
                plot.holes.Strip(line,up,i=>.085f*(1-i/6f),.35f,.32f,Range(0,40),RuinMesh.Kind.Fissure);
            }
            // Broken paving leans on the edge, low enough to walk over.
            for(int k=0;k<9;k++)
            {
                float a=k*Mathf.PI*2/9+Range(-.2f,.2f),lift=Range(.04f,.10f);
                var way=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Quaternion.AngleAxis(Range(-20,20),up)*Vector3.Cross(up,way);
                float across=.5f+.24f*Mathf.Abs(Vector3.Dot(way,long1));
                if(soft)
                {
                    float size=Range(.09f,.2f);
                    plot.brick.Rock(p+way*(across+Range(0,.35f))+up*(size*.22f),Quaternion.Euler(0,Range(0,360),0),new Vector3(size*1.4f,size*.55f,size),random);
                }
                else if(random.Next(4)>0)
                    Slab(plot,p+way*(across+.16f)+up*(lift*.5f-.045f),side*Range(.24f,.42f),up*.1f,way*Range(.26f,.4f)-up*lift);
            }
            // Thin roots hold the edges together.
            for(int k=0;k<4;k++)
            {
                float a=Range(0,Mathf.PI*2),bend=Range(-.8f,.8f),thick=Range(.022f,.045f);
                var path=new List<Vector3>();
                for(int i=0;i<=7;i++)
                {
                    float t=i/7f,b=a+bend*t;
                    path.Add(p+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*(.24f+1.15f*t)+up*(.11f*Mathf.Sin(t*2.7f)-.05f*(1-t)-.03f*t));
                }
                plot.wood.Sweep(Smooth(path,.12f),t=>Mathf.Lerp(thick,.008f,t),seed+k,6);
            }
        }
    }
}
