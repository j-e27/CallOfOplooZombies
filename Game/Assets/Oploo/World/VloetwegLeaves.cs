using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Leaves for the hedges, bushes, flower beds and vegetable plots of the district, and the weathered
// timber of its fences, sheds and benches. Every solid keeps the size it had as a plain block.
public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        sealed class Growth
        {
            public readonly HouseVerge.Batch near=new(),far=new();
            int count;
            // Every fourth spray comes back larger in the distant version.
            public void Leaf(Vector3 at,Vector3 n,float size,System.Random rng)
            {
                near.Clip(at,n,size*Mathf.Lerp(1.25f,1.8f,(float)rng.NextDouble()),rng);
                if(count++%4==0) far.Clip(at,n,size*2.6f,rng);
            }
        }
        static float Between(System.Random rng,float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());

        readonly Material privet=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),3,new(.88f,.9f,.8f)),
            shrub=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),3,new(1.3f,1.2f,.86f)),
            cabbage=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),0,new(.72f,.86f,.72f)),
            border=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),3,new(1.02f,1.02f,.8f)),
            soil=Finish(new(.21f,.19f,.165f),"Soil"),
            plank=Finish(new(.47f,.40f,.33f),"Timber"),plankDark=Finish(new(.33f,.28f,.235f),"Timber"),
            tarred=Finish(new(.17f,.165f,.16f),"Oak"),russet=Finish(new(.40f,.215f,.15f),"Oak"),
            doorGreen=Finish(new(.16f,.29f,.22f),"Oak"),
            oak=Finish(new(.48f,.345f,.225f),"Oak"),oakMid=Finish(new(.41f,.29f,.19f),"Oak"),
            oakDark=Finish(new(.255f,.175f,.12f),"Oak");

        GameObject Plant(string name,Growth growth,Material leaves,bool shadow,float vanish=.035f)
        {
            var node=Group(frame,name,Vector3.zero).gameObject;
            var levels=node.AddComponent<LODGroup>();
            var near=growth.near.Attach(node.transform,"Near sprays",leaves);
            var far=growth.far.Attach(node.transform,"Distant sprays",leaves);
            near.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;
            far.shadowCastingMode=ShadowCastingMode.Off;
            levels.fadeMode=LODFadeMode.CrossFade;
            levels.SetLODs(new[]{new LOD(.28f,new Renderer[]{near}){fadeTransitionWidth=.15f},new LOD(vanish,new Renderer[]{far})});
            levels.RecalculateBounds();
            return node;
        }

        // Stretches of hedge of the same size share their leaves.
        readonly Dictionary<(int,int,int,int,int),GameObject> hedgerows=new();
        void Hedge(Vector3 centre,Vector3 size)
        {
            Solid(centre,size);
            // The core only closes the gaps between the leaves and casts the shadow.
            Batch(hedge).Box(centre-Vector3.up*.05f,size-new Vector3(.17f,.1f,.17f));
            bool east=size.x>=size.z;
            float length=east?size.x:size.z,depth=east?size.z:size.x;
            int parts=Mathf.Max(1,Mathf.RoundToInt(length/4.5f));
            float step=length/parts;
            var foot=centre-Vector3.up*(size.y/2);
            for(int i=0;i<parts;i++)
            {
                int ends=(i==0?1:0)|(i==parts-1?2:0);
                var key=(Mathf.RoundToInt(step*20),Mathf.RoundToInt(size.y*20),Mathf.RoundToInt(depth*20),ends,ends==0?i%3:0);
                if(hedgerows.TryGetValue(key,out var row)) row=Object.Instantiate(row,frame);
                else hedgerows[key]=row=Plant("Hedgerow",Row(step,size.y,depth,ends,hedgerows.Count),privet,false);
                row.transform.localPosition=foot+(east?Vector3.right:Vector3.forward)*((i+.5f)*step-length/2);
                row.transform.localRotation=Quaternion.Euler(0,east?0:-90,0);
            }
        }

        // One stretch along x, standing on the origin. Bit 1 and 2 of `ends` close the left and right side.
        static Growth Row(float length,float height,float depth,int ends,int seed)
        {
            var rng=new System.Random(311+seed*17);
            var growth=new Growth();
            float leaf=height<1.2f?.13f:.17f;
            void Face(Vector3 n,float width,float rise,System.Func<float,float,Vector3> at)
            {
                // One spray in each cell, so that no bare patch is left by chance.
                float cell=leaf*1.02f;
                int columns=Mathf.CeilToInt(width/cell),rows=Mathf.CeilToInt(rise/cell);
                for(int i=0;i<columns*rows;i++)
                {
                    float u=(i%columns+Between(rng,0,1))/columns-.5f,v=(i/columns+Between(rng,0,1))/rows;
                    float swell=.05f*Mathf.Sin(u*width*2.1f+v*4+seed)+Between(rng,-.05f,.06f);
                    growth.Leaf(at(u*width,v*rise)+n*swell,n,leaf,rng);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                int side=s;
                Face(Vector3.forward*s,length,height,(u,v)=>new(u,v,side*depth*.5f));
                if((ends&(s<0?1:2))!=0) Face(Vector3.right*s,depth,height,(u,v)=>new(side*length*.5f,v,u));
            }
            Face(Vector3.up,length,depth,(u,v)=>new(u,height,v-depth*.5f));
            // Nobody has cut it since the flood: young shoots stand up from the top.
            for(int i=(int)(length*(5+3*depth));i>0;i--)
            {
                float size=Between(rng,.55f,1.35f)*leaf,turn=Between(rng,0,6.28f);
                var across=new Vector3(Mathf.Cos(turn),0,Mathf.Sin(turn));
                var p=new Vector3(Between(rng,-.5f,.5f)*length,height+size*.55f,Between(rng,-.42f,.42f)*depth);
                var tall=Vector3.up*size+Vector3.Cross(across,Vector3.up)*(size*Between(rng,-.4f,.4f));
                growth.near.Card(p,across*size,tall,(Vector3.up+Vector3.Cross(across,Vector3.up)*.5f).normalized,1,Between(rng,.6f,1));
            }
            return growth;
        }

        // A round bush, or a ball when it goes all the way down to -1.
        static void Mound(Growth growth,System.Random rng,Vector3 centre,Vector3 radius,float leaf,float bottom=-.05f)
        {
            float area=Mathf.PI*(1-bottom)*(radius.x+radius.z)*(radius.x+radius.y+radius.z)/3;
            int count=Mathf.Max(9,(int)(area/(leaf*leaf*1.15f)));
            float phase=Between(rng,0,6.28f);
            for(int i=0;i<count;i++)
            {
                float y=Mathf.Lerp(bottom,1,(i+.5f)/count),around=Mathf.Sqrt(Mathf.Max(0,1-y*y)),turn=i*2.39996f+phase;
                var way=new Vector3(around*Mathf.Cos(turn),y,around*Mathf.Sin(turn));
                float swell=1+(.12f*Mathf.Sin(way.x*4+phase)+.12f*Mathf.Sin(way.z*5+y*4+phase*2))+Between(rng,-.15f,.13f);
                var n=new Vector3(way.x/radius.x,way.y/radius.y,way.z/radius.z).normalized;
                growth.Leaf(centre+Vector3.Scale(way,radius)*swell,n,leaf,rng);
                // A darker layer inside closes the gaps.
                if(i%3==0) growth.near.Clip(centre+Vector3.Scale(way,radius)*.62f,Vector3.down,leaf*1.8f,rng);
            }
        }

        void Bush(Vector3 centre,Vector3 radius,float leaf,float bottom=-.05f)
        {
            var growth=new Growth();
            Mound(growth,new System.Random(Mathf.RoundToInt(centre.x*37+centre.z*91+centre.y*13)),centre,radius,leaf,bottom);
            Plant("Bush",growth,shrub,true);
        }

        // Boards beside each other, split over the middle size: a seat, a back or a table top.
        void Slats(Material m,Vector3 centre,Vector3 size,int boards)
        {
            bool upright=size.y>size.x && size.y<size.z || size.y>size.z && size.y<size.x;
            bool deep=!upright && size.z<size.x;
            var way=upright?Vector3.up:deep?Vector3.forward:Vector3.right;
            float span=Vector3.Dot(size,way),step=span/boards;
            for(int i=0;i<boards;i++)
                Batch(m).Box(centre+way*((i+.5f)*step-span/2),size-way*(span-step+.014f));
        }

        // `deep` turns it a quarter, to run along z.
        void Fence(float x,float z,float width,bool deep=false)
        {
            Vector3 run=deep?Vector3.forward:Vector3.right,face=deep?Vector3.left:Vector3.forward,middle=new(x,0,z);
            Vector3 Size(float length,float high,float thick)=>deep?new(thick,high,length):new(length,high,thick);
            Solid(middle+Vector3.up*.66f,Size(width,1.32f,.16f));
            var rng=new System.Random(Mathf.RoundToInt(x*31+z*7));
            int bays=Mathf.Max(1,Mathf.RoundToInt(width/2.1f));
            float bay=width/bays;
            for(int j=0;j<=bays;j++)
            {
                var post=middle+run*(j*bay-width/2);
                Batch(plankDark).Box(post+Vector3.up*.73f,Size(.11f,1.46f,.15f));
                Batch(plankDark).Box(post+Vector3.up*1.475f,Size(.15f,.035f,.19f));
            }
            for(int i=0;i<bays;i++)
                for(int j=0;j<7;j++)
                {
                    var c=middle+run*((i+.5f)*bay-width/2)+Vector3.up*(.16f+j*.18f)+face*Between(rng,-.008f,.008f);
                    // Here and there a board has come off at one end.
                    float drop=rng.Next(11)==0?Between(rng,.06f,.17f):Between(rng,-.006f,.006f);
                    Batch(rng.Next(4)==0?plankDark:plank).Box(c-Vector3.up*Mathf.Abs(drop)*.5f,
                        run*(bay-.1f)+Vector3.up*drop,Vector3.up*.168f,face*.026f);
                }
        }

        void Shed(float x,float z)
        {
            const float Wide=4.2f,Deep=3.3f,High=2.36f;
            Solid(new(x,High/2,z),new(Wide,High,Deep));
            var rng=new System.Random(Mathf.RoundToInt(x*19+z*5));
            var paint=rng.Next(2)==0?tarred:russet;
            Vector3 At(float dx,float y,float dz)=>new(x+dx,y,z+dz);
            Batch(oakDark).Box(At(0,High/2,0),new(Wide-.09f,High,Deep-.09f));
            // Upright boards all round, no two at quite the same depth.
            void Cladding(Vector3 n,float span,float off)
            {
                var along=Vector3.Cross(Vector3.up,n);
                int count=Mathf.RoundToInt(span/.21f);
                float step=span/count;
                for(int i=0;i<count;i++)
                {
                    float thick=Between(rng,.02f,.04f);
                    var c=new Vector3(x,High/2,z)+n*(off-.045f+thick/2)+along*((i+.5f)*step-span/2);
                    Batch(paint).Box(c+Vector3.up*Between(rng,0,.03f),along*(step-.012f),Vector3.up*(High-.04f),n*thick);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                int side=s;
                Cladding(Vector3.forward*side,Wide,Deep/2);
                Cladding(Vector3.right*side,Deep,Wide/2);
                foreach(int end in new[]{-1,1})
                    Batch(cream).Box(At(side*Wide/2,High/2,end*Deep/2),new(.11f,High,.11f));
                // A low pitched roof of ribbed sheet on a painted fascia.
                var eave=At(0,High-.02f,side*(Deep/2+.22f));
                var ridge=At(0,High+.44f,0);
                var up=Vector3.Cross(ridge-eave,Vector3.right*side).normalized;
                if(up.y<0) up=-up;
                Batch(iron).Box((eave+ridge)/2+up*.03f,Vector3.right*(Wide+.5f),up*.035f,ridge-eave);
                for(int i=-11;i<=11;i++)
                    Batch(iron).Box((eave+ridge)/2+up*.058f+Vector3.right*(i*.205f),Vector3.right*.06f,up*.035f,ridge-eave);
                Batch(cream).Box(eave-Vector3.up*.02f,new(Wide+.5f,.13f,.035f));
                var a=At(side*(Wide/2-.02f),High-.04f,-Deep/2);
                var top=At(side*(Wide/2-.02f),High+.4f,0);
                Batch(paint).Face(a,a+Vector3.forward*Deep,top,top,Vector3.right*side);
                foreach(int end in new[]{-1,1})
                    Batch(cream).Box((At(side*(Wide/2+.24f),High-.01f,end*(Deep/2+.22f))+At(side*(Wide/2+.24f),High+.45f,0))/2,
                        Vector3.right*.035f,Vector3.up*.13f,ridge-At(0,High-.02f,end*(Deep/2+.22f)));
            }
            Batch(iron).Box(At(0,High+.485f,0),new(Wide+.5f,.03f,.26f));
            // A ledged door with strap hinges.
            Batch(cream).Box(At(-.46f,1.07f,-1.67f),new(1.34f,2.14f,.04f));
            Batch(oakDark).Box(At(-.46f,1.05f,-1.68f),new(1.2f,2,.036f));
            for(int j=0;j<6;j++) Batch(doorGreen).Box(At(-.96f+j*.2f,1.05f,-1.69f),new(.188f,2,.03f+.006f*(j%2)));
            foreach(float y in new[]{.36f,1.72f})
            {
                Batch(doorGreen).Box(At(-.46f,y,-1.715f),new(1.16f,.13f,.03f));
                Batch(iron).Box(At(-.8f,y,-1.735f),new(.5f,.045f,.012f));
            }
            Batch(iron).Box(At(-.01f,1.05f,-1.72f),new(.05f,.17f,.05f));
            Glazing(At(.96f,1.42f,-1.65f),Vector3.back,1.08f,.82f);
        }

        void Flowers(float x,float y,float z,float width)
        {
            var rng=new System.Random(Mathf.RoundToInt(x*53+z*29+y*7));
            for(int s=-1;s<=1;s+=2)
            {
                Batch(plankDark).Box(new(x,y,z+s*.18f),new(width,.24f,.03f));
                Batch(plankDark).Box(new(x+s*(width/2-.015f),y,z),new(.03f,.24f,.36f));
            }
            Batch(soil).Box(new(x,y+.06f,z),new(width-.05f,.06f,.33f));
            var growth=new Growth();
            int plants=Mathf.CeilToInt(width/.3f);
            for(int i=0;i<plants;i++)
            {
                var foot=new Vector3(x+((i+.5f)/plants-.5f)*(width-.2f),y+.1f,z+Between(rng,-.04f,.04f));
                float r=Between(rng,.15f,.21f),h=Between(rng,.13f,.25f);
                Mound(growth,rng,foot,new(r,h,r),.055f,-.2f);
                var petal=Batch(i%3==0?tan:rust);
                for(int j=0;j<6;j++)
                {
                    float turn=Between(rng,0,6.28f),low=Between(rng,.25f,1);
                    float around=Mathf.Sqrt(1-low*low);
                    var way=new Vector3(around*Mathf.Cos(turn),low,around*Mathf.Sin(turn));
                    var p=foot+Vector3.Scale(way,new(r,h,r))*1.12f;
                    petal.Tube(p,p+way*.022f,.012f,Between(rng,.026f,.04f),6);
                }
            }
            Plant("Flower box",growth,border,false);
        }

        void Planting(Vector3 centre,float width,float depth,int seed)
        {
            var rng=new System.Random(seed);
            Batch(soil).Box(centre,new(width,.035f,depth));
            var growth=new Growth();
            int across=Mathf.Max(1,Mathf.RoundToInt(depth/.45f)),along=Mathf.Max(1,Mathf.RoundToInt(width/.45f));
            for(int i=0;i<along;i++)
                for(int j=0;j<across;j++)
                {
                    if(rng.Next(7)==0) continue;
                    float r=Between(rng,.2f,.36f),h=Between(rng,.14f,.4f);
                    var p=new Vector3(((i+.5f)/along-.5f)*(width-.1f)+Between(rng,-.08f,.08f),.01f,
                        ((j+.5f)/across-.5f)*(depth-.1f)+Between(rng,-.06f,.06f));
                    p.x=Mathf.Clamp(p.x,r*.8f-width/2,width/2-r*.8f);
                    p.z=Mathf.Clamp(p.z,r*.8f-depth/2,depth/2-r*.8f);
                    Mound(growth,rng,centre+p,new(r,h,r),.075f);
                }
            Plant("Border",growth,border,true);
        }

        void KitchenBed(float x,float z,int kind)
        {
            for(int s=-1;s<=1;s+=2)
            {
                Batch(plank).Box(new(x+s*.86f,.11f,z),new(.045f,.2f,6));
                Batch(plank).Box(new(x,.11f,z+s*2.98f),new(1.75f,.2f,.045f));
            }
            Batch(soil).Box(new(x,.09f,z),new(1.7f,.16f,5.95f));
            var rng=new System.Random(kind*41+(int)x);
            var growth=new Growth();
            for(int k=0;k<9;k++)
                for(int s=-1;s<=1;s+=2)
                {
                    if(rng.Next(6)==0) continue;
                    float r=kind%3==0?Between(rng,.2f,.27f):Between(rng,.24f,.33f);
                    float h=kind%3==0?Between(rng,.42f,.62f):Between(rng,.17f,.3f);
                    // Somebody ran straight through this bed.
                    if(kind is 1 or 6 && k is >2 and <7) (r,h)=(r*1.15f,h*.3f);
                    Mound(growth,rng,new(x+s*.42f,.16f,z-2.6f+k*.65f),new(r,h,r),.085f);
                }
            Plant("Vegetables",growth,kind%2==0?cabbage:shrub,true);
        }
    }
}
