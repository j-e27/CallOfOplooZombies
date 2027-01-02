using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

// What people left behind in the last days: looted shops, luggage at the bus stop, calls for help and
// the dead in front of the practice. Nothing here has a collider, so nobody trips over it.
public sealed partial class WatchView
{
    static class Leftover
    {
        static Material Of(float r,float g,float b,string surface,float glow=0)=>Finish(new Color(r,g,b),surface,glow);
        public static readonly Material card=Of(.53f,.39f,.25f,"Board"),cardDark=Of(.36f,.26f,.165f,"Board"),
            sheet=Of(.80f,.77f,.70f,"Linen"),shroud=Of(.56f,.56f,.54f,"Linen"),stained=Of(.27f,.15f,.12f,"Linen"),bag=Of(.075f,.08f,.09f,"Couch"),
            wax=Of(.86f,.80f,.66f,"Render"),flame=Of(1,.56f,.16f,"Graphite",1.6f),wire=Of(.55f,.56f,.56f,"Graphite"),
            dark=Of(.10f,.10f,.11f,"Graphite"),paper=Of(.90f,.88f,.81f,"Render"),glass=Of(.42f,.53f,.55f,"Graphite",.05f),
            wood=Of(.42f,.31f,.21f,"Timber"),stone=Of(.47f,.45f,.40f,"Limestone"),plush=Of(.50f,.33f,.18f,"Couch"),muzzle=Of(.78f,.62f,.42f,"Couch");
        public static readonly Material[] cloth={Of(.42f,.10f,.09f,"Couch"),Of(.12f,.20f,.36f,"Couch"),Of(.30f,.31f,.18f,"Couch"),
            Of(.55f,.40f,.16f,"Couch"),Of(.22f,.19f,.20f,"Couch")};
        public static readonly Material[] tins={Of(.72f,.12f,.08f,"Graphite"),Of(.80f,.58f,.12f,"Graphite"),Of(.12f,.36f,.18f,"Graphite"),Of(.62f,.63f,.62f,"Graphite")};
    }

    // Builds one small scene. Positions are in the frame of the scene, with the viewer on the side of -z.
    sealed partial class Scene
    {
        readonly Dictionary<Material,HouseMesh> batches=new();
        readonly Transform root;
        readonly System.Random random;
        Vector3 at;
        Quaternion turn=Quaternion.identity;
        static readonly Vector3 up=Vector3.up;

        public Scene(Transform parent,string name,Vector3 position,float yaw,int seed)
        {
            root=Group(parent,name,position);
            root.localRotation=Quaternion.Euler(0,yaw,0);
            random=new System.Random(seed);
        }
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        void Set(Vector3 p,float yaw)=>Set(p,Quaternion.Euler(0,yaw,0));
        void Set(Vector3 p,Quaternion q){at=p;turn=q;}
        Vector3 P(float x,float y,float z)=>at+turn*new Vector3(x,y,z);
        HouseMesh On(Material m)
        {
            if(!batches.TryGetValue(m,out var mesh)) batches[m]=mesh=new HouseMesh();
            return mesh;
        }
        void Box(Material m,float x,float y,float z,float w,float h,float d)=>Box(m,x,y,z,w,h,d,Quaternion.identity);
        void Box(Material m,float x,float y,float z,float w,float h,float d,Quaternion tilt)
        {
            var q=turn*tilt;
            On(m).Box(P(x,y,z),q*Vector3.right*w,q*up*h,q*Vector3.forward*d);
        }
        void Rod(Material m,Vector3 a,Vector3 b,float from,float to,int sides=6)
            =>On(m).Tube(at+turn*a,at+turn*b,from,to,sides);
        void Ball(Material m,float x,float y,float z,float r)
        {
            var c=P(x,y,z);
            for(int i=0;i<5;i++)
            {
                float a=Mathf.PI*i/5,b=Mathf.PI*(i+1)/5;
                On(m).Tube(c-up*(r*Mathf.Cos(a)),c-up*(r*Mathf.Cos(b)),r*Mathf.Sin(a),r*Mathf.Sin(b),9);
            }
        }
        void Text(string text,float x,float y,float z,float size,Color colour,Quaternion tilt)
            =>Sign(root,P(x,y,z),text,size,colour).transform.localRotation=turn*tilt;

        public Scene Suitcase(float x,float y,float z,float yaw,int colour,float tall=.62f,bool flat=false)
        {
            var skin=Leftover.cloth[colour%Leftover.cloth.Length];
            Set(new(x,y,z),Quaternion.Euler(0,yaw,0)*(flat?Quaternion.Euler(90,0,0):Quaternion.identity));
            if(flat) at+=up*.1f;
            float wide=tall*.70f,foot=flat?-tall*.5f:.04f;
            Box(skin,0,foot+tall*.5f,0,wide,tall,.20f);
            Box(skin,0,foot+tall*.5f,0,wide-.05f,tall-.05f,.235f);
            foreach(int s in new[]{-1,1})
            {
                Box(Leftover.dark,s*wide*.27f,foot+tall*.5f,0,.035f,tall+.012f,.245f);
                Box(Leftover.dark,s*.075f,foot+tall+.03f,0,.018f,.06f,.03f);
                if(!flat) Rod(Leftover.dark,new(s*(wide*.42f),.035f,-.03f),new(s*(wide*.42f),.035f,.03f),.035f,.035f,8);
            }
            Box(Leftover.dark,0,foot+tall+.065f,0,.17f,.022f,.034f);
            return this;
        }
        // Somebody stopped halfway through packing.
        public Scene Spilled(float x,float y,float z,float yaw,int colour)
        {
            Suitcase(x,y,z,yaw,colour,.62f,true);
            Set(new(x,y,z),yaw);
            var skin=Leftover.cloth[colour%Leftover.cloth.Length];
            Box(skin,.31f,.25f,0,.035f,.43f,.60f,Quaternion.Euler(0,0,-24));
            Clothes(x-.1f,y+.2f,z,.2f,4);
            return Clothes(x-.5f,y,z-.35f,.45f,5);
        }
        public Scene Clothes(float x,float y,float z,float reach,int count)
        {
            for(int i=0;i<count;i++)
            {
                Set(new(x+Range(-1,1)*reach,y+.012f+i*.011f,z+Range(-1,1)*reach),Range(0,360));
                var skin=i%4==3?Leftover.sheet:Leftover.cloth[random.Next(Leftover.cloth.Length)];
                Box(skin,0,.012f,0,.36f,.03f,.30f,Quaternion.Euler(Range(-7,7),0,Range(-7,7)));
                foreach(int s in new[]{-1,1}) Box(skin,s*.23f,.01f,.07f,.22f,.024f,.12f,Quaternion.Euler(0,s*Range(10,55),0));
            }
            return this;
        }
        public Scene Shoes(float x,float y,float z,float yaw,float size=1)
        {
            foreach(int s in new[]{-1,1})
            {
                Set(new(x,y,z),yaw+s*Range(3,14));
                var skin=size<.8f?Leftover.cloth[0]:Leftover.dark;
                Box(skin,s*.075f*size,.03f*size,0,.085f*size,.05f*size,.27f*size);
                Box(skin,s*.075f*size,.075f*size,-.065f*size,.08f*size,.07f*size,.12f*size);
            }
            return this;
        }
        public Scene Bear(float x,float y,float z,float yaw)
        {
            Set(new(x,y,z),yaw);
            Ball(Leftover.plush,0,.12f,0,.115f);
            Ball(Leftover.plush,0,.285f,-.01f,.085f);
            Ball(Leftover.muzzle,0,.265f,-.08f,.036f);
            Ball(Leftover.dark,0,.277f,-.113f,.012f);
            foreach(int s in new[]{-1,1})
            {
                Ball(Leftover.plush,s*.065f,.355f,-.005f,.032f);
                Ball(Leftover.dark,s*.032f,.305f,-.085f,.011f);
                Rod(Leftover.plush,new(s*.09f,.18f,-.02f),new(s*.155f,.075f,-.075f),.038f,.032f,8);
                Rod(Leftover.plush,new(s*.06f,.05f,-.05f),new(s*.10f,.045f,-.20f),.045f,.042f,8);
            }
            return this;
        }
        public Scene Pram(float x,float y,float z,float yaw)
        {
            Set(new(x,y,z),yaw);
            var skin=Leftover.cloth[1];
            foreach(int s in new[]{-1,1})
            {
                foreach(float end in new[]{-.34f,.34f})
                {
                    Rod(Leftover.dark,new(s*.25f-.018f,.13f,end),new(s*.25f+.018f,.13f,end),.13f,.13f,16);
                    Rod(Leftover.wire,new(s*.25f-.022f,.13f,end),new(s*.25f+.022f,.13f,end),.085f,.085f,12);
                    Rod(Leftover.wire,new(s*.23f,.13f,end),new(s*.20f,.56f,-end*.7f),.012f,.012f);
                }
                Rod(Leftover.wire,new(s*.2f,.56f,.30f),new(s*.2f,.98f,.62f),.012f,.012f);
            }
            Rod(Leftover.dark,new(-.2f,.98f,.62f),new(.2f,.98f,.62f),.02f,.02f);
            Box(skin,0,.62f,0,.42f,.20f,.80f);
            Box(skin,0,.735f,0,.46f,.035f,.84f);
            Box(Leftover.sheet,0,.75f,.09f,.38f,.04f,.52f);
            // The hood, half open.
            for(int i=0;i<5;i++)
            {
                float a=i*19*Mathf.Deg2Rad;
                Box(skin,0,.74f+.30f*Mathf.Sin(a)*.95f,-.10f-.30f*Mathf.Cos(a),.45f,.02f,.13f,Quaternion.Euler(-90+i*19,0,0));
            }
            return this;
        }
        public Scene Trolley(float x,float y,float z,float yaw,bool fallen)
        {
            Set(new(x,y,z),Quaternion.Euler(0,yaw,0)*(fallen?Quaternion.Euler(0,0,90):Quaternion.identity));
            if(fallen) at+=up*.27f;
            void Bar(Vector3 a,Vector3 b,float r=.0055f)=>Rod(Leftover.wire,a,b,r,r,5);
            Vector3 Corner(int s,float level,float end)
            {
                float open=Mathf.Lerp(.82f,1,level);
                return new(s*.265f*open*(end<0?.86f:1),Mathf.Lerp(.52f,end<0?.88f:.98f,level),end<0?Mathf.Lerp(-.32f,-.42f,level):.42f);
            }
            for(int i=0;i<=4;i++)
            {
                float level=i/4f,thick=i is 0 or 4?.011f:.0055f;
                foreach(int s in new[]{-1,1}) Bar(Corner(s,level,-1),Corner(s,level,1),thick);
                Bar(Corner(-1,level,-1),Corner(1,level,-1),thick);
                Bar(Corner(-1,level,1),Corner(1,level,1),thick);
            }
            for(int i=0;i<=9;i++)
            {
                float t=i/9f;
                foreach(int s in new[]{-1,1}) Bar(Vector3.Lerp(Corner(s,0,-1),Corner(s,0,1),t),Vector3.Lerp(Corner(s,1,-1),Corner(s,1,1),t));
                Bar(Vector3.Lerp(Corner(-1,0,-1),Corner(-1,0,1),t),Vector3.Lerp(Corner(1,0,-1),Corner(1,0,1),t));
                if(i%2==0)
                    foreach(int end in new[]{-1,1}) Bar(Vector3.Lerp(Corner(-1,0,end),Corner(1,0,end),t),Vector3.Lerp(Corner(-1,1,end),Corner(1,1,end),t));
            }
            foreach(int s in new[]{-1,1})
            {
                Bar(new(s*.23f,.17f,-.40f),new(s*.25f,.19f,.40f),.014f);
                Bar(new(s*.25f,.19f,.40f),new(s*.25f,1.02f,.46f),.014f);
                Bar(new(s*.23f,.17f,-.36f),new(s*.21f,.52f,-.10f),.012f);
                foreach(float end in new[]{-.38f,.38f}) Rod(Leftover.dark,new(s*.24f-.014f,.065f,end),new(s*.24f+.014f,.065f,end),.065f,.065f,12);
            }
            Rod(Leftover.tins[0],new(-.27f,1.02f,.46f),new(.27f,1.02f,.46f),.018f,.018f,8);
            return this;
        }
        public Scene Tins(float x,float y,float z,float reach,int count)
        {
            for(int i=0;i<count;i++)
            {
                float r=Range(.034f,.046f),tall=Range(.085f,.125f);
                Set(new(x+Range(-1,1)*reach,y,z+Range(-1,1)*reach),Range(0,360));
                var a=i%4==0?Vector3.zero:new Vector3(-tall/2,r,0);
                var b=i%4==0?up*tall:new Vector3(tall/2,r,0);
                Rod(Leftover.tins[3],a,b,r,r,10);
                Rod(Leftover.tins[random.Next(3)],Vector3.Lerp(a,b,.1f),Vector3.Lerp(a,b,.9f),r+.0015f,r+.0015f,10);
            }
            return this;
        }
        public Scene Carton(float x,float y,float z,float yaw,float size=.42f,bool open=true)
        {
            Set(new(x,y,z),yaw);
            float w=size,h=size*.72f,d=size*.8f;
            if(!open)
            {
                Box(Leftover.card,0,h/2,0,w,h,d);
                Box(Leftover.muzzle,0,h/2,0,.05f,h+.004f,d+.004f);
                return this;
            }
            Box(Leftover.cardDark,0,.01f,0,w,.02f,d);
            foreach(int s in new[]{-1,1})
            {
                Box(Leftover.card,s*w/2,h/2,0,.012f,h,d);
                Box(Leftover.card,0,h/2,s*d/2,w,h,.012f);
                Box(Leftover.card,s*(w/2+d*.19f),h+Range(-.05f,.05f),0,d*.42f,.008f,d*.96f,Quaternion.Euler(0,0,s*Range(-38,16)));
                Box(Leftover.card,0,h+Range(-.04f,.04f),s*(d/2+d*.19f),w*.96f,.008f,d*.42f,Quaternion.Euler(s*Range(-16,38),0,0));
            }
            return this;
        }
        // Broken glass along a front.
        public Scene Shards(float x,float y,float z,float half,float depth,int count)
        {
            for(int i=0;i<count;i++)
            {
                float size=Range(.035f,.15f)*(i%5==0?1.6f:1);
                Set(new(x+Range(-1,1)*half,y,z-depth*Range(0,1)*Range(.2f,1)),Quaternion.Euler(Range(-6,6),Range(0,360),Range(-6,6)));
                Vector3 a=P(-size*.5f,.006f,-size*.3f),b=P(size*.6f,.008f,-size*Range(.1f,.4f)),c=P(size*Range(-.2f,.3f),.007f,size*.7f);
                On(Leftover.glass).Face(a,b,c,c,up);
            }
            return this;
        }
        // Somebody in a bag, or under a sheet.
        public Scene Body(float x,float y,float z,float yaw,bool covered=false)
        {
            Set(new(x,y-.03f,z),yaw);
            var skin=Leftover.bag;
            // Head, shoulders, waist, hips, knees and feet: place, height of the middle and radius.
            (float z,float y,float r)[] rings={(.93f,.08f,.04f),(.88f,.10f,.115f),(.72f,.10f,.135f),(.60f,.09f,.17f),(.44f,.09f,.235f),(.12f,.08f,.205f),
                (-.10f,.08f,.215f),(-.48f,.07f,.165f),(-.78f,.08f,.13f),(-.90f,.12f,.125f),(-.97f,.10f,.03f)};
            if(covered)
            {
                // One sheet over all of it: as high as what lies under it, and down to the ground at both sides.
                const int Across=12,Down=26;
                float seed=Range(0,9);
                Vector3 Cloth(int i,int k)
                {
                    float u=i/(float)Across*2-1,z=Mathf.Lerp(1.02f,-.94f,k/(float)Down);
                    float side=u*(.40f+.05f*Mathf.Sin(z*7+seed)+.03f*Mathf.Sin(z*19+seed)),high=0;
                    for(int r=1;r<rings.Length;r++)
                    {
                        if(z>rings[r-1].z || z<rings[r].z) continue;
                        float t=Mathf.InverseLerp(rings[r-1].z,rings[r].z,z);
                        float radius=Mathf.Lerp(rings[r-1].r,rings[r].r,t),middle=Mathf.Lerp(rings[r-1].y,rings[r].y,t);
                        // Flatter than a tube, and hanging in a slope beside it.
                        high=Mathf.Max(high,middle+radius*.9f-Mathf.Pow(Mathf.Abs(side)/Mathf.Max(radius,.12f),2)*radius*.55f);
                    }
                    float fold=.012f*Mathf.Sin(side*23+z*9+seed)+.009f*Mathf.Sin(z*31+side*11);
                    return P(side,Mathf.Max(.035f+Mathf.Max(0,fold),high+fold),z);
                }
                for(int i=0;i<Across;i++)
                for(int k=0;k<Down;k++)
                    On((i-7)*(i-7)+(k-9)*(k-9)*.6f<5?Leftover.stained:Leftover.shroud).Face(Cloth(i,k),Cloth(i+1,k),Cloth(i+1,k+1),Cloth(i,k+1),up);
                foreach(int s in new[]{-1,1})
                    Rod(Leftover.dark,new(s*.085f,.05f,-.90f),new(s*.12f,.14f,-1.03f),.05f,.035f,9);
                return this;
            }
            for(int i=1;i<rings.Length;i++)
                Rod(skin,new(0,rings[i-1].y,rings[i-1].z),new(0,rings[i].y,rings[i].z),rings[i-1].r,rings[i].r,14);
            Box(Leftover.wire,0,.31f,.24f,.016f,.012f,.62f,Quaternion.Euler(3,0,0));
            Box(Leftover.paper,.11f,.20f,-.93f,.07f,.11f,.006f,Quaternion.Euler(0,20,14));
            return this;
        }
        public Scene Candles(float x,float y,float z,float reach,int count,float deep=.6f)
        {
            for(int i=0;i<count;i++)
            {
                float tall=Range(.05f,.17f);
                Set(new(x+Range(-1,1)*reach,y,z+Range(-1,1)*reach*deep),0);
                Rod(Leftover.wax,Vector3.zero,up*tall,.030f,.027f,9);
                if(i%3==2) continue;
                Rod(Leftover.flame,up*(tall+.008f),up*(tall+.028f),.004f,.010f,6);
                Rod(Leftover.flame,up*(tall+.028f),up*(tall+.066f),.010f,.001f,6);
            }
            return this;
        }
        // Cardboard with a message, leaning against whatever stands behind it.
        public Scene Message(string text,float x,float y,float z,float width,float height,float size,float yaw=0,float lean=14)
        {
            Set(new(x,y,z),yaw);
            var tilt=Quaternion.Euler(lean,0,Range(-3,3));
            var middle=tilt*new Vector3(0,height/2,0);
            Box(Leftover.card,middle.x,middle.y,middle.z,width,height,.012f,tilt);
            var face=middle+tilt*new Vector3(0,0,-.011f);
            Text(text,face.x,face.y,face.z,size,new Color(.93f,.90f,.82f),tilt);
            return this;
        }
        // A bed sheet from an upstairs window.
        public Scene Sheet(string text,float x,float top,float z,float width,float height,float size)
        {
            Set(new(x,top,z),0);
            const int Folds=14;
            Vector3 Hem(int i,float drop)
            {
                float t=i/(float)Folds;
                return P((t-.5f)*width,-drop-.05f*Mathf.Sin(t*Mathf.PI)*(drop>0?.4f:1),-.045f+.018f*Mathf.Sin(t*23)*(drop>0?1:.4f));
            }
            for(int i=0;i<Folds;i++)
                On(Leftover.sheet).Face(Hem(i,0),Hem(i+1,0),Hem(i+1,height),Hem(i,height),turn*Vector3.back);
            foreach(int s in new[]{-1,1}) Rod(Leftover.sheet,new(s*width*.5f,0,-.045f),new(s*width*.47f,.42f,.36f),.02f,.012f,6);
            Text(text,0,-height*.53f,-.078f,size,new Color(.50f,.055f,.035f),Quaternion.identity);
            return this;
        }
        // Photographs of people who are being looked for.
        public Scene Missing(float x,float y,float z,int columns,int rows)
        {
            for(int i=0;i<columns*rows;i++)
            {
                if(random.Next(7)==0) continue;
                Set(new(x+(i%columns-(columns-1)*.5f)*.27f+Range(-.02f,.02f),y-i/columns*.37f+Range(-.02f,.02f),z),Quaternion.Euler(0,0,Range(-6,6)));
                Box(Leftover.paper,0,0,0,.21f,.297f,.004f);
                Box(Leftover.cloth[random.Next(Leftover.cloth.Length)],0,-.01f,-.002f,.15f,.15f,.004f);
                Rod(Leftover.muzzle,new(0,.022f,-.003f),new(0,.022f,-.0065f),.031f,.031f,12);
                Box(Leftover.muzzle,0,-.052f,-.0035f,.095f,.055f,.004f);
                Box(Leftover.dark,0,-.115f,-.002f,.14f,.012f,.003f);
                Text("VERMIST",0,.115f,-.006f,.0052f,new Color(.70f,.08f,.05f),Quaternion.identity);
            }
            return this;
        }
        public Scene Board(float x,float y,float z,float width,float height)
        {
            Set(new(x,y,z),0);
            Box(Leftover.wood,0,1.35f,0,width,height,.03f);
            foreach(int s in new[]{-1,1}) Box(Leftover.wood,s*(width*.5f-.06f),.95f,.035f,.07f,1.9f,.05f);
            return this;
        }
        public Scene SleepingBag(float x,float y,float z,float yaw,int colour)
        {
            Set(new(x,y,z),yaw);
            var skin=Leftover.cloth[colour];
            Box(Leftover.cardDark,0,.015f,0,.78f,.03f,1.95f);
            Box(skin,0,.07f,-.06f,.66f,.08f,1.68f);
            Box(skin,0,.115f,-.18f,.58f,.05f,1.35f);
            Box(Leftover.sheet,0,.10f,.80f,.46f,.10f,.28f);
            return this;
        }
        // A full bag of flour: standing with a tied neck, or slumped on its side, or torn open.
        public Scene FlourSack(float x,float y,float z,float yaw,bool lying=false,bool torn=false)
        {
            Set(new(x,y,z),Quaternion.Euler(0,yaw,0)*(lying?Quaternion.Euler(0,0,90):Quaternion.identity));
            (float h,float r)[] rings={(0,.10f),(.02f,.18f),(.14f,.225f),(.32f,.215f),(.45f,.155f),(.51f,.055f),(.55f,.05f),(.64f,.105f)};
            for(int i=1;i<rings.Length;i++)
            {
                // One straight axis: the rings of a leaning piece would not meet those of the next.
                Vector3 a=up*rings[i-1].h,b=up*rings[i].h;
                // On its side the bag rests on its belly, and the thin ends stay clear of the floor.
                if(lying){a+=Vector3.right*.215f;b+=Vector3.right*.215f;}
                Rod(Leftover.stained,a,b,rings[i-1].r,rings[i].r,12);
            }
            Vector3 neck=new(lying?.20f:0,.53f,0);
            Rod(Leftover.wood,neck-up*.015f,neck+up*.015f,.058f,.058f,8);
            if(!torn) return this;
            // Flour runs out of the neck.
            Set(new Vector3(x,y,z)+Quaternion.Euler(0,yaw,0)*Vector3.left*.72f,yaw+20);
            Rod(Leftover.paper,up*.002f,up*.03f,.20f,.03f,9);
            return this;
        }
        // A worn stone against the bench, grooves outward.
        public Scene Millstone(float x,float y,float z)
        {
            Set(new(x,y,z),Quaternion.Euler(0,0,9));
            var middle=new Vector3(0,.56f,0);
            Rod(Leftover.stone,middle-Vector3.right*.08f,middle+Vector3.right*.06f,.56f,.56f,20);
            Rod(Leftover.stone,middle+Vector3.right*.06f,middle+Vector3.right*.08f,.56f,.54f,20);
            Rod(Leftover.dark,middle+Vector3.right*.07f,middle+Vector3.right*.084f,.085f,.085f,8);
            for(int i=0;i<12;i++)
            {
                var spin=Quaternion.Euler(i*30,0,0);
                var p=middle+spin*new Vector3(.081f,.31f,.05f);
                Box(Leftover.dark,p.x,p.y,p.z,.006f,.40f,.016f,spin*Quaternion.Euler(8,0,0));
            }
            return this;
        }
        public Scene Hoist(float x,float y,float z,float drop)
        {
            Set(new(x,y,z),0);
            Rod(Leftover.card,Vector3.zero,-up*drop,.013f,.013f,6);
            var tip=-up*drop;
            foreach(var (a,b) in new[]{(Vector3.zero,new Vector3(0,-.07f,0)),(new Vector3(0,-.07f,0),new Vector3(.035f,-.11f,0)),(new Vector3(.035f,-.11f,0),new Vector3(.07f,-.08f,0)),(new Vector3(.07f,-.08f,0),new Vector3(.07f,-.045f,0))})
                Rod(Leftover.dark,tip+a,tip+b,.011f,.010f,6);
            return this;
        }
        public Scene Backpack(float x,float y,float z,float yaw,int colour)
        {
            Set(new(x,y,z),yaw);
            var skin=Leftover.cloth[colour%Leftover.cloth.Length];
            var tilt=Quaternion.Euler(9,0,0);
            Box(skin,0,.19f,0,.28f,.37f,.15f,tilt);
            Box(skin,0,.385f,.03f,.22f,.05f,.12f,tilt);
            Box(skin,0,.125f,-.095f,.22f,.18f,.06f,tilt);
            Box(Leftover.wire,0,.215f,-.128f,.18f,.008f,.006f,tilt);
            Box(Leftover.dark,0,.43f,.045f,.07f,.03f,.015f,tilt);
            return this;
        }
        public Scene JerryCan(float x,float y,float z,float yaw,bool fallen)
        {
            Set(new(x,y,z),Quaternion.Euler(0,yaw,0)*(fallen?Quaternion.Euler(90,0,0):Quaternion.identity));
            if(fallen) at+=up*.085f;
            var skin=Leftover.tins[fallen?0:2];
            Box(skin,0,.21f,0,.32f,.40f,.16f);
            Box(skin,0,.21f,0,.27f,.35f,.18f);
            for(int i=-1;i<=1;i++) Box(skin,.02f,.455f,i*.045f,.17f,.022f,.02f);
            foreach(int s in new[]{-1,1}) Box(skin,.02f+s*.075f,.43f,0,.02f,.06f,.11f);
            Rod(Leftover.dark,new(-.125f,.41f,0),new(-.15f,.47f,0),.03f,.03f,10);
            return this;
        }
        public void Finish(float vanish=.035f)
        {
            foreach(var pair in batches) pair.Value.Attach(root,root.name,pair.Key);
            FadeOut(root,vanish);
        }
    }

    internal sealed partial class SchoolRoute
    {
        // Beside the shops and houses, in their own frames. The street and all doors stay open.
        void LastDays()
        {
            const float G=.076f;
            Scene At(string name,Vector3 p,float yaw,int seed)=>new(district,name,p,yaw,seed);
            const float Left=143.13f,Right=-36.87f;

            // The supermarket went first.
            var scene=At("Looted Super+",LocalAlong(68,-9),Right,11);
            scene.Shards(3,G,-.3f,5.4f,1.3f,90).Trolley(1.1f,G,-1.5f,34,true).Tins(.5f,G,-1.9f,1.1f,17)
                .Carton(8.2f,G,-1,12).Carton(8.7f,G,-1.55f,-31,.36f).Tins(8.1f,G,-1.9f,.6f,9)
                .Carton(-1.3f,G,-.75f,8,.46f,false).Carton(-1.28f,G+.33f,-.75f,-9,.38f)
                .Trolley(10.6f,G,-3.6f,140,false).Shoes(2.6f,G,-1.2f,60)
                .Message("ALLES OP",2.4f,G,-.62f,1.05f,.62f,.021f).Finish();
            scene=At("Looted snack bar",LocalAlong(79,11),Left,12);
            scene.Shards(0,G,-1,3.6f,1.2f,45).Tins(-2,G,-1.6f,.7f,10).Carton(3.1f,G,-1.5f,20)
                .Message("ALLEEN\nCONTANT",-3.4f,G,-1.05f,.8f,.66f,.0165f,8).Finish();
            scene=At("Looted bicycle shop",LocalAlong(48,-7.3f),Right,13);
            scene.Shards(-2.4f,G,-.35f,3.6f,1.2f,80).Carton(-6.4f,G,-1,-14,.5f).Carton(-5.7f,G,-1.3f,33,.4f)
                .Message("NIETS MEER\nTE HALEN",1.45f,G,-.62f,.95f,.66f,.0165f,-6).Finish();
            // The looters came in through the windows above those shards.
            void Smashed(float along,float side,Vector3 pane,float radius)=>
                global::Glazing.Preset(district.TransformPoint(LocalAlong(along,side)+Quaternion.Euler(0,Right,0)*pane),radius);
            Smashed(68,-9,new(2.79f,2.4f,0),.75f);
            Smashed(68,-9,new(5.83f,2.4f,0),.5f);
            Smashed(48,-7.3f,new(-2.4f,1.5f,.03f),1.05f);

            // They hid in the pub. The counters and booths keep the lane between both doors open.
            scene=At("Hiding place",LocalAlong(69,11),Left,14);
            const float Floor=.066f;
            scene.SleepingBag(3.3f,Floor,10.75f,90,1).SleepingBag(-3.3f,Floor,10.75f,-90,2).Backpack(-4.4f,Floor,11.3f,30,0)
                .Bear(4.3f,Floor,11.2f,-20).Tins(2.1f,Floor,11.2f,.35f,8).Candles(-2.2f,1.2f,1.25f,.35f,5)
                .Candles(2.9f,.925f,8.55f,.28f,4).Clothes(-2,Floor,10.8f,.3f,3)
                .Message("DAG 11\nNIEMAND KOMT",3,1.35f,11.6f,1.3f,.62f,.024f,0,0).Finish(.05f);

            // The practice ran out of beds.
            scene=At("Triage",LocalAlong(135,15),Left,15);
            for(int i=0;i<5;i++) scene.Body(.4f+i*.86f,G,-2.25f+.13f*(i%2),4-3*i,i%2==1);
            scene.Candles(2.1f,G,-3.6f,1.3f,9).Shoes(4.9f,G,-1.5f,24).Carton(6.4f,G,-1.1f,-12).Carton(6.9f,G,-1.5f,28,.34f)
                .Message("GEEN PLAATS\nMEER",-1.55f,G,-.95f,1.05f,.72f,.018f,12).Finish();

            // They were carried in from the street.
            var blood=new Ruins(new List<Opening>(),VillageSurface("Rose"));
            void Stain(Vector3 corner,float yaw,float x,float z,float length,float width,float turn,float seed)
                =>blood.Blood(district,corner+Quaternion.Euler(0,yaw,0)*new Vector3(x,0,z)+Vector3.up*(G+.003f-corner.y),length,width,turn-yaw,seed);
            var practice=LocalAlong(135,15);
            for(int i=0;i<4;i++) Stain(practice,Left,.65f+i*1.0f,-2.95f-.2f*(i%2),.55f+.12f*(i%3),.42f,i*40,i*3.7f+1);
            Stain(practice,Left,1.7f,-4.6f,.38f,1.35f,8,21);
            Stain(practice,Left,2.3f,-7.2f,.30f,1.20f,-12,27);
            Stain(practice,Left,-.9f,-2.1f,.5f,.4f,30,33);
            Stain(LocalAlong(68,-9),Right,3.4f,-2.3f,.8f,.55f,20,38);
            Stain(LocalAlong(Shuttle.Vloetweg,4.75f),Left,.4f,-.7f,.6f,.42f,-25,44);
            Stain(LocalAlong(104.85f,7),Left,2.5f,.2f,.7f,.45f,15,49);
            blood.Finish("Vloetweg blood");

            // Last bus. The luggage stayed.
            scene=At("Left at the bus stop",LocalAlong(Shuttle.Vloetweg,4.75f),Left,16);
            scene.Suitcase(-1.35f,G,.1f,14,0).Suitcase(-.85f,G,.28f,-22,3,.5f).Spilled(.35f,G,-.2f,30,1).Suitcase(1.15f,G,.42f,8,4,.68f)
                .Bear(-.62f,G,-.12f,20).Pram(3.0f,G,.35f,-62).Backpack(-1.8f,G,.45f,-16,2).Finish();
            scene=At("Missing persons",LocalAlong(Shuttle.Vloetweg+5.6f,-5.1f),Right,17);
            scene.Board(0,G,.2f,2.1f,1.24f).Missing(0,1.35f+G+.36f,.18f,7,3).Candles(0,G,-.3f,.85f,13).Bear(.95f,G,-.16f,-24).Shoes(-.95f,G,-.25f,-20,.62f).Finish();

            // Nobody drives anywhere any more.
            scene=At("Dry pumps",LocalAlong(104.85f,7),Left,18);
            scene.JerryCan(.55f,G,1.1f,10,false).JerryCan(.98f,G,1.02f,-14,false).JerryCan(1.45f,G,1.2f,4,false).JerryCan(1.95f,G,.8f,62,true)
                .Message("GEEN BENZINE",-.55f,G,1.34f,1.15f,.5f,.0165f).Finish();

            // The school was a shelter for a while.
            scene=At("Shelter",new(-222,0,-216.4f),180,19);
            for(int i=0;i<9;i++) scene.Backpack(-12.6f+i*.62f,G,-.42f,((i*47)%23)-11,i*3+1);
            scene.Suitcase(-13.4f,G,-.5f,10,2).Suitcase(-13.95f,G,-.45f,-8,0,.5f).Bear(-9.2f,G,-1.0f,12).Shoes(-7.6f,G,-1.0f,8,.62f)
                .Message("OPVANG VOL",-10,G,-9.72f,1.5f,.62f,.021f).Clothes(-11,G,-1.5f,.5f,5).Finish();

            // Calls for help from the houses. The sheets hang between both rows of windows.
            foreach(var (distance,side,text) in new[]{(30,1,"HELP"),(46,1,"HELP\n2 KINDEREN"),(84,-1,"WIJ ZIJN NAAR\nDE KERK"),(127,-1,"LEVEN NOG 3")})
            {
                scene=At("Sheet with a message",LocalAlong(distance,side*10),side>0?Left:Right,distance);
                bool lines=text.Contains('\n');
                scene.Sheet(text,-3.35f,3.38f,-.42f,2.5f,lines?.92f:.8f,lines?.042f:Mathf.Min(.07f,.57f/text.Length));
                if(distance!=84) scene.Spilled(1.9f,G,-2.4f,-40,distance);
                scene.Finish();
            }
            foreach(var (i,text) in new[]{(1,"HELP"),(3,"ZIEKEN\nBINNEN")})
                At("Sheet with a message",new(-169-i*15,0,-194),i%2*4,i+70).Sheet(text,3.4f,3.32f,-.42f,2.4f,.86f,i==1?.07f:.045f).Suitcase(1.5f,G,-1.1f,24,i).Finish();
            // Flowers have died, the candles at the bicycle throne still burn.
            scene=At("Vigil",Monument-Offset,Right,20);
            scene.Candles(0,.156f,-1.58f,.40f,7,.2f).Candles(.35f,G,-2.05f,1.05f,13,.16f).Bear(.86f,G,-1.72f,-18).Finish();
            // Photographs hang on the two railings at the front.
            foreach(int s in new[]{-1,1})
                At("Vigil",Monument-Offset,Right+s*60,21+s).Missing(-.52f,Floor+.77f,-1.15f,2,1).Missing(.52f,Floor+.77f,-1.15f,2,1).Finish();
        }
    }

    // What fell from the bare trees lies under them, flat on whatever is drawn there.
    void FallenLeaves(PavingMap paving,PavingMap turf)
    {
        Physics.SyncTransforms();
        var rng=new System.Random(4021);
        float Any(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        var brown=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),1,new(.74f,.60f,.46f));
        var plots=new Dictionary<(Transform parent,int x,int z),HouseVerge.Batch>();
        int count=0;
        // Unity lists them in any order, while the order decides where the leaves lie.
        var trees=System.Array.FindAll(Object.FindObjectsByType<LODGroup>(),t=>t.name.StartsWith("Village tree"));
        System.Array.Sort(trees,(a,b)=>(a.transform.position.x,a.transform.position.z).CompareTo((b.transform.position.x,b.transform.position.z)));
        foreach(var tree in trees)
        {
            var foot=tree.transform.position;
            for(int i=0;i<16;i++)
            {
                float angle=Any(0,6.28f),reach=Mathf.Sqrt(Any(.03f,1))*2.1f*tree.transform.localScale.x,size=Any(.13f,.27f);
                var from=foot+new Vector3(Mathf.Cos(angle)*reach,1.3f,Mathf.Sin(angle)*reach);
                if(!Physics.Raycast(from,Vector3.down,out var ground,1.6f,1,QueryTriggerInteraction.Ignore) || ground.point.y>.25f || ground.normal.y<.97f) continue;
                // Paving and turf lie a little above the ground they stand for.
                var place=ground.point;
                foreach(var map in new[]{paving,turf}) if(map.At(place,out float top)!=null) place.y=Mathf.Max(place.y,top);
                var parent=from.z<-3?lookRoot:from.z<107?middleWindows:northWindows;
                var key=(parent,Mathf.FloorToInt(from.x/24),Mathf.FloorToInt(from.z/24));
                if(!plots.TryGetValue(key,out var plot)) plots[key]=plot=new();
                var turn=Quaternion.AngleAxis(Any(0,360),ground.normal);
                plot.Card(place+ground.normal*Any(.022f,.045f),turn*Vector3.right*size,turn*Vector3.forward*size,ground.normal,Any(.7f,1),Any(.3f,1));
                count++;
            }
        }
        foreach(var (key,plot) in plots)
        {
            var leaves=plot.Attach(key.parent,"Fallen leaves",brown);
            leaves.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var group=leaves.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.22f,new Renderer[]{leaves})});
            group.RecalculateBounds();
        }
        Debug.Log($"Fallen leaves={count} plots={plots.Count}");
    }

    // Things people dropped on their way to the church, the last safe place. Boxes stand where they packed,
    // luggage lies where it became too heavy, and the dead lie near the church. Survey metres, like the roots.
    void LeaveBelongings()
    {
        Physics.SyncTransforms();
        int placed=0,skipped=0,seed=300;
        var blood=new Ruins(new List<Opening>(),VillageSurface("Rose"));
        foreach(var (z,side,what) in new[]{(-49f,1,"packing"),(-27f,-1,"luggage"),(-13f,1,"packing"),(14f,1,"luggage"),(41f,-1,"family"),
            (57f,1,"fuel"),(92f,-1,"fuel"),(113f,1,"luggage"),(126f,1,"family"),(141f,1,"dead"),(146f,1,"dead")})
        {
            bool found=false;
            // The first free piece of pavement.
            for(int k=0;k<18 && !found;k++)
            {
                float at=z+(k%6)*(z<-3?.9f:-.9f);
                float reach=k<6?4.1f:k<12?4.8f:3.5f;
                var p=new Vector3(GrotestraatX(at)+side*reach,0,at);
                if(Physics.CheckBox(p+Vector3.up*1.1f,new(1.05f,.85f,1.05f),Quaternion.identity,1,QueryTriggerInteraction.Ignore)) continue;
                if(!Physics.Raycast(p+Vector3.up*1.5f,Vector3.down,out var ground,2,1) || ground.point.y>.2f) continue;
                found=true;
                p.y=Mathf.Max(ground.point.y,.03f)+.004f;
                var parent=z<-3?lookRoot:z<107?middleWindows:northWindows;
                var scene=new Scene(parent,"Left behind",p,side>0?90:-90,seed);
                if(what is "dead" or "luggage" or "family") blood.Blood(parent,p+new Vector3(-side*.55f,.002f,.35f),.7f,.5f,seed*47,seed*.37f);
                switch(what)
                {
                    case "packing": scene.Carton(-.5f,0,.2f,14,.5f,false).Carton(.15f,0,.3f,-20).Backpack(.62f,0,.1f,-12,seed).Clothes(0,0,-.4f,.4f,5); break;
                    case "luggage": scene.Suitcase(-.5f,0,.2f,12,seed).Spilled(.35f,0,-.1f,-28,seed+1).Bear(-.15f,0,-.35f,16); break;
                    case "family": scene.Pram(0,0,0,38).Shoes(.6f,0,-.45f,70,.62f).Clothes(-.6f,0,-.3f,.25f,3); break;
                    case "fuel": scene.Suitcase(-.35f,0,.1f,-14,seed+2,.68f).JerryCan(.25f,0,.1f,8,false).JerryCan(.65f,0,-.1f,-30,true); break;
                    default: scene.Body(0,0,0,82,true).Candles(.75f,0,-.55f,.25f,4).Shoes(-.7f,0,-.55f,14); break;
                }
                scene.Finish();
            }
            if(found) placed++; else skipped++;
            seed++;
        }
        // The last steps to the church, and the aisle where the dead were dragged through the doors.
        foreach(var (u,w,length,width,yaw) in new[]{(-5.2f,.5f,.85f,.55f,10f),(-7.4f,-.9f,.6f,.5f,70),(-9.8f,.3f,1.2f,.32f,20),(5.6f,.3f,1.3f,.34f,20),(8.8f,-.4f,.8f,.5f,50),(20.5f,.5f,.75f,.5f,-15)})
        {
            var p=NightWatch.SurveyChurch+NightWatch.Nave*u+NightWatch.Aisle*w;
            if(Physics.Raycast(p+Vector3.up*1.6f,Vector3.down,out var ground,2.4f,1) && ground.normal.y>.98f && ground.point.y<.5f)
                blood.Blood(northWindows,ground.point+Vector3.up*.004f,length,width,yaw,u*3+40);
            else Debug.Log($"No floor for blood at {u} {w}");
        }
        blood.Finish("blood");
        Debug.Log($"Belongings placed={placed} skipped={skipped}");
    }
}
