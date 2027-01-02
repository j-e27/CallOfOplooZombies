using System;
using UnityEngine;

public sealed partial class SaveData
{
    // IDs 0–3 are the original mastery finishes. Keep subsequent entries in save order.
    internal static readonly Camo[] Camos={
        new("Peat Moss","kills",50,d=>d.kills,0,0x172b27,0x587145,0xd4cc85),
        new("Blood Trail","kills",100,d=>d.kills,1,0x200f19,0xad1937,0xff8167),
        new("Bone Yard","kills",300,d=>d.kills,2,0x292831,0xa69b85,0xffefce),
        new("Acid Rain","kills",500,d=>d.kills,3,0x0b201f,0x458e45,0xc0ff24),
        new("Afterglow","kills",1500,d=>d.kills,4,0x27153c,0xcf326f,0xffb345),
        new("Black Plague","kills",3000,d=>d.kills,5,0x110e21,0x473277,0xe688ff),

        new("Frostbite","headshots",25,d=>d.heads,5,0x133352,0x58bee3,0xfaffff),
        new("Viper","headshots",75,d=>d.heads,2,0x0a2521,0x1fad83,0xc6f59b),
        new("Rust Belt","headshots",150,d=>d.heads,0,0x39211d,0xc05529,0xfeb563),
        new("Night Vision","headshots",300,d=>d.heads,3,0x061d13,0x198c55,0x71ffa2),
        new("Wildfire","headshots",750,d=>d.heads,1,0x321321,0xff4728,0xffe379),
        new("Event Horizon","headshots",1500,d=>d.heads,4,0x100b32,0x5c33fa,0x53fffc),

        new("Dawn Patrol","kills in one run",50,d=>d.best,4,0x492248,0xef777c,0xffdb94),
        new("Canal Fog","kills in one run",100,d=>d.best,0,0x182632,0x648999,0xd0e3db),
        new("Hornet","kills in one run",200,d=>d.best,1,0x1a1618,0xe9a824,0xffed56),
        new("Deep Freeze","kills in one run",350,d=>d.best,3,0x132154,0x4259d6,0x60deff),
        new("Catacomb","kills in one run",600,d=>d.best,2,0x231529,0x8e5887,0xffccd1),
        new("Solar Rift","kills in one run",1000,d=>d.best,5,0x2a1019,0xc82e0d,0xffdb62),

        new("Featherweight","runs with 10+ kills",1,d=>d.runs,1,0x352a35,0x9a7165,0xffdbb5),
        new("Last Stop","runs with 10+ kills",2,d=>d.runs,3,0x1b2635,0x44667a,0xffc42a),
        new("Sanctuary","runs with 10+ kills",3,d=>d.runs,5,0x301253,0x914cc8,0xffcf70),
        new("Lone Wolf","runs with 10+ kills",5,d=>d.runs,0,0x1b1b2b,0x50516a,0xc6c7ea),
        new("Lifeline","runs with 10+ kills",10,d=>d.runs,4,0x8c172d,0xff6262,0xfff2e7),
        new("Giant Slayer","runs with 10+ kills",20,d=>d.runs,2,0x231d16,0xba7b21,0xffef8e),

        new("Urban Fox","kills",10,d=>d.versus,3,0x252631,0x797886,0xff8037),
        new("Breakwater","kills",25,d=>d.versus,0,0x142447,0x2569ba,0x86e7fc),
        new("Dead Heat","kills",50,d=>d.versus,1,0x211428,0xe41e55,0xffc7cf),
        new("First Light","kills",100,d=>d.versus,4,0x223174,0xba57a2,0xffce88),
        new("King Cobra","kills",250,d=>d.versus,2,0x122f30,0x388b82,0xffdb66),
        new("Overload","kills",500,d=>d.versus,5,0x171932,0x4255eb,0xff95fc),

        new("Copperhead","weapon level",5,d=>d.Level,6,0x211c22,0xb45635,0xffcb89),
        new("Glacier","weapon level",10,d=>d.Level,7,0x102943,0x36879e,0xe5ffff),
        new("Royal Guard","weapon level",20,d=>d.Level,8,0x12112a,0x482891,0xfddb76),
        new("White Gold","weapon level",30,d=>d.Level,9,0x454451,0xf6f0dc,0xeeb83e),
        new("Inferno","weapon level",40,d=>d.Level,10,0x130f1b,0xcd2a24,0xffda49),
        new("Singularity","weapon level",50,d=>d.Level,11,0x08091d,0xbd32e1,0x42ffea)
    };
    [Serializable]
    public struct WeaponProgress
    {
        // Derive mastery from credited stats so old saves and reconnects use the same totals.
        internal const int MaxLevel=50;
        internal long XP=>10L*(kills+(long)legacy)+5L*heads+50L*versus;
        internal static int Threshold(int level)=>(level-1)*(150+15*(level-2));
        internal int Level
        {
            get
            {
                int lo=1,hi=MaxLevel;
                while(lo<hi)
                {
                    int mid=(lo+hi+1)/2;
                    if(XP>=Threshold(mid)) lo=mid;
                    else hi=mid-1;
                }
                return lo;
            }
        }
        public long unseen;
        internal bool New(int finish)=>(unseen&(1L<<finish))!=0;
        internal bool NewPage(int page)=>(unseen&(63L<<(4+page*6)))!=0;
        internal int FirstNew
        {
            get
            {
                for(int id=4;id<=Diamond;id++) if(New(id)) return id;
                for(int id=1;id<=3;id++) if(New(id)) return id;
                return -1;
            }
        }
        public int paint,legacy,kills,heads,best,runs,versus,credited,creditedHeads;
    }
    public WeaponProgress[] progress=new WeaponProgress[NightWatch.Catalogue.Length];

    internal void CreditWeapon(int gun,bool versus,int count,int heads)
    {
        ref var entry=ref progress[gun];
        var before=entry;
        int delta=Math.Max(0,count-entry.credited);
        if(versus) entry.versus+=delta;
        else
        {
            entry.kills+=delta;
            entry.heads+=Math.Max(0,heads-entry.creditedHeads);
            entry.best=Math.Max(entry.best,count);
            if(entry.credited<10 && count>=10) entry.runs++;
        }
        entry.credited=Math.Max(entry.credited,count);
        entry.creditedHeads=Math.Max(entry.creditedHeads,heads);
        if(NightWatch.Catalogue[gun].Wonder) return;
        for(int i=0;i<Camos.Length;i++)
            if(!Camos[i].Unlocked(before) && Camos[i].Unlocked(entry)) entry.unseen|=1L<<(4+i);
        for(int i=Tier((long)before.legacy+before.kills+before.versus)+1;i<=Tier(WeaponKills(gun));i++)
            entry.unseen|=1L<<TierFinish(i);
    }

    internal int NewGun
    {
        get
        {
            for(int i=0;i<progress.Length;i++) if(progress[i].unseen!=0) return i;
            return -1;
        }
    }

    internal void Seen(int gun,int finish)
    {
        if(!progress[gun].New(finish)) return;
        progress[gun].unseen &= ~(1L<<finish);
        OplooSave.Save();
    }

    internal sealed class Camo
    {
        internal readonly string Name,Goal;
        internal readonly int Target;
        internal readonly Func<WeaponProgress,long> Count;
        internal readonly int style;
        readonly Color dark,mid;
        internal readonly Color light;
        Texture2D texture;
        internal Camo(string name,string goal,int target,Func<WeaponProgress,long> count,int style,int a,int b,int c)
        {
            Name=name;Goal=goal;Target=target;Count=count;this.style=style;
            Color Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            dark=Ink(a);mid=Ink(b);light=Ink(c);
        }
        internal bool Unlocked(WeaponProgress data)=>Count(data)>=Target;
        internal Texture2D Pattern=>texture?texture:texture=Bake();

        // Periodic noise tiles and ridges give the finish detail across UV seams.
        static float Grain(int x,int y,int seed)
        {
            unchecked
            {
                uint h=(uint)(x*1836311903 ^ y*297121507 ^ seed*480752697);
                h=(h^(h>>16))*0x7feb352d;
                h=(h^(h>>15))*0x846ca68b;
                return ((h^(h>>16))&65535)/32767.5f-1;
            }
        }
        static float Noise(int i,int j,int scale,int seed)
        {
            int x=i/scale,y=j/scale,mask=512/scale-1;
            float u=(i%scale)/(float)scale,v=(j%scale)/(float)scale;
            u*=u*(3-2*u);v*=v*(3-2*v);
            int a=(x+1)&mask,b=(y+1)&mask;
            return Mathf.Lerp(Mathf.Lerp(Grain(x,y,seed),Grain(a,y,seed),u),
                Mathf.Lerp(Grain(x,b,seed),Grain(a,b,seed),u),v);
        }
        // Distance to a pair of neighbouring rock faces. Wrap the sample cells for seamless tiling.
        static float Crack(float x,float y,int seed)
        {
            int col=(int)x,row=(int)y;
            float first=10,second=10;
            for(int j=row-1;j<=row+1;j++)
            for(int i=col-1;i<=col+1;i++)
            {
                float dx=i+.5f+.38f*Grain(i&7,j&7,seed)-x;
                float dy=j+.5f+.38f*Grain(i&7,j&7,seed+1)-y;
                float d=dx*dx+dy*dy;
                if(d<first){second=first;first=d;}
                else if(d<second) second=d;
            }
            return Mathf.Sqrt(second)-Mathf.Sqrt(first);
        }
        Texture2D Bake()
        {
            const int size=512;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true){name=Name,filterMode=FilterMode.Trilinear,anisoLevel=4};
            var pixels=new Color32[size*size];
            bool cobra=Name=="King Cobra",solar=Name=="Solar Rift",horizon=Name=="Event Horizon";
            int seed=Name[0]*137+Name[1]*31+Name.Length;
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float x=i*(2*Mathf.PI/size),y=j*(2*Mathf.PI/size);
                float fleck=Grain(i,j,seed);
                float fine=Noise(i,j,8,seed+3);
                float field=Noise(i,j,64,seed)+.48f*Noise(i,j,32,seed+1)+.21f*Noise(i,j,16,seed+2)+.09f*fine;
                float vein=Mathf.Abs(field),wave=Mathf.Sin(3*x-5*y+field*3);
                float value=style switch{
                    0=>field+.11f*wave,
                    1=>Mathf.Sin(4*x+9*y+field*4)*.68f+field*.65f,
                    2=>Mathf.Cos(6*x+field*2)+Mathf.Cos(9*y+wave)*.55f,
                    3=>Grain(i/16,j/16,seed)*.72f+Noise(i/16*16,j/16*16,64,seed),
                    4=>wave*.7f+Mathf.Sin(9*x+2*y+field)*.35f,
                    5=>1-2.6f*vein+.17f*Mathf.Cos(18*field),
                    6=>Mathf.Cos(9*x+3*Mathf.Abs(Mathf.Sin(6*y+field)))+.18f*wave,
                    7=>1-3.1f*vein+.24f*wave,
                    8=>Mathf.Cos(6*x+3*y)+Mathf.Cos(6*x-3*y)+field*.28f,
                    9=>.46f+.42f*field+.21f*wave,
                    10=>1-2.25f*vein+.25f*Mathf.Sin(7*y+field*5),
                    _=>Mathf.Sin(4*y+5*field+1.4f*wave)*.59f+.38f*field
                };
                float highlight=style switch{
                    0=>.66f,1=>.81f,2=>1.15f,3=>.62f,4=>.67f,5=>.9f,
                    6=>.82f,7=>.86f,8=>1.42f,9=>.88f,10=>.74f,_=>.69f
                };
                Color ink=Color.Lerp(dark,mid,Mathf.Clamp01((value+.22f)*(style>=6?1.7f:5f)));
                float edge=Mathf.Abs(value-highlight);
                ink=Color.Lerp(ink,light,Mathf.Clamp01((value-highlight)*9+.5f));
                // Finer details use integer periods so the pattern still tiles on every UV island.
                float ripple=Mathf.Sin(21*x-13*y+field*9);
                switch(style)
                {
                    case 0: // Topographic contour lines.
                        float line=Mathf.Abs(Mathf.Sin(field*17));
                        ink=Color.Lerp(ink,light,.4f*Mathf.Clamp01(1-line*4));
                        break;
                    case 1: // Fine cuts along the larger stripes.
                        if(Mathf.Abs(value+.19f)<.052f) ink=light;
                        if(ripple>.87f && value<-.3f) ink=Color.Lerp(dark,mid,.52f);
                        break;
                    case 2: // Recessed overlapping scales.
                        float scale=Mathf.Cos(24*x)+Mathf.Cos(32*y+1.6f*Mathf.Sin(24*x));
                        ink*=.9f+.1f*scale;
                        if(scale>1.82f && value>.05f) ink=light;
                        break;
                    case 3: // Small digital chips and stitched block edges.
                        if(Grain(i/4,j/4,seed)>.87f) ink=Color.Lerp(ink,light,.63f);
                        if((i%16==0 || j%16==0) && fleck>.05f) ink*=.54f;
                        break;
                    case 4: // Flowing bands of layered enamel.
                        ink=Color.Lerp(ink,light,.45f*Mathf.Pow(.5f+.5f*ripple,8));
                        if(Mathf.Abs(value+.36f)<.037f) ink=light;
                        break;
                    case 5: // Electric veins with a second, thinner fork.
                        ink=Color.Lerp(ink,light,.85f*Mathf.Clamp01(1-23*Mathf.Abs(field+.21f*fine-.18f)));
                        break;
                    case 6: // Copperhead, dark chevrons with engraved copper scales.
                        float lattice=Mathf.Abs(Mathf.Cos(27*x+18*y)+Mathf.Cos(27*x-18*y));
                        ink=Color.Lerp(ink,light,lattice<.13f?.42f:0);
                        break;
                    case 7: // Glacier, translucent ice with hairline fractures.
                        ink=Color.Lerp(ink,mid,.26f+.21f*fine);
                        if(Mathf.Abs(field+.28f*fine)<.024f) ink=light;
                        break;
                    case 8: // Royal Guard, double gilt outlines.
                        if(Mathf.Abs(value)<.09f || Mathf.Abs(value-.29f)<.035f) ink=light;
                        break;
                    case 9: // White Gold, marble with branching gold inlay.
                        if(vein<.066f || Mathf.Abs(field+.24f*fine)<.026f) ink=light;
                        else ink=Color.Lerp(ink,Color.white,.18f);
                        break;
                    case 10: // Dark basalt plates with a narrow incandescent core.
                        float fault=Crack(i/64f+.12f*field+8,j/64f+.08f*fine+8,seed);
                        float heat=Mathf.Exp(-11*fault);
                        ink=Color.Lerp(dark,mid,.06f+.05f*fine+.86f*heat);
                        ink=Color.Lerp(ink,light,heat*heat);
                        if(fault<.009f || fleck>.997f) ink=Color.white;
                        break;
                    case 11: // Thin blue filaments and star clusters crossing a dark sky.
                        float swirl=Mathf.Sin(2*x+3*y+field*3+.6f*Mathf.Cos(5*x-2*y));
                        float cloud=Mathf.Clamp01(.53f+.52f*field+.24f*fine);
                        float ribbon=Mathf.Exp(-Mathf.Abs(swirl)*4);
                        ink=Color.Lerp(dark,mid,cloud*cloud*(.5f+.5f*wave));
                        ink=Color.Lerp(ink,light,ribbon*(.18f+.82f*cloud));
                        if(fleck>1-.042f*cloud*cloud || fleck>.998f) ink=Color.white;
                        break;
                }
                if(cobra)
                {
                    float scaleY=10*y+1.4f*Mathf.Cos(13*x);
                    float ridge=Mathf.Cos(scaleY);
                    ink=Color.Lerp(dark,mid,.45f+.35f*Mathf.Sin(scaleY)+.18f*field);
                    if(ridge>.9f || Mathf.Cos(13*x)>.94f && ridge>.05f) ink=light;
                }
                if(solar)
                {
                    float flare=Mathf.Abs(Mathf.Sin(x+5*y+3*field));
                    ink=Color.Lerp(dark,mid,Mathf.Clamp01(.58f+wave*.52f));
                    ink=Color.Lerp(ink,light,Mathf.Exp(-6*flare));
                }
                if(horizon)
                {
                    float rings=Mathf.Cos(14*x+12*y+6*field);
                    ink=Color.Lerp(dark,mid,.52f+.42f*wave);
                    ink=Color.Lerp(ink,light,Mathf.Clamp01((rings-.76f)*4.2f));
                }
                float glint=style>=6?.09f*Mathf.Sin(2*x+3*y+field)+.12f*Mathf.Clamp01(1-10*edge):0;
                ink*=.96f+.065f*fine+.052f*fleck+glint;
                ink.a=1;
                pixels[j*size+i]=ink;
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }
    }
}
