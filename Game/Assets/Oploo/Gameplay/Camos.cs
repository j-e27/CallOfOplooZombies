using System;
using UnityEngine;

public sealed partial class SaveData
{
    // IDs 0–3 are the original mastery finishes. Keep subsequent entries in save order.
    internal static readonly Camo[] Camos={
        new("Peat Moss","Zombies kills",10,d=>d.kills,0,0x172b27,0x587145,0xd4cc85),
        new("Blood Trail","Zombies kills",50,d=>d.kills,1,0x200f19,0xad1937,0xff8167),
        new("Bone Yard","Zombies kills",100,d=>d.kills,2,0x292831,0xa69b85,0xffefce),
        new("Acid Rain","Zombies kills",250,d=>d.kills,3,0x0b201f,0x458e45,0xc0ff24),
        new("Afterglow","Zombies kills",500,d=>d.kills,4,0x27153c,0xcf326f,0xffb345),
        new("Black Plague","Zombies kills",1000,d=>d.kills,5,0x110e21,0x473277,0xe688ff),

        new("Frostbite","headshots",5,d=>d.heads,5,0x133352,0x58bee3,0xfaffff),
        new("Viper","headshots",20,d=>d.heads,2,0x0a2521,0x1fad83,0xc6f59b),
        new("Rust Belt","headshots",50,d=>d.heads,0,0x39211d,0xc05529,0xfeb563),
        new("Night Vision","headshots",100,d=>d.heads,3,0x061d13,0x198c55,0x71ffa2),
        new("Wildfire","headshots",250,d=>d.heads,1,0x321321,0xff4728,0xffe379),
        new("Event Horizon","headshots",500,d=>d.heads,4,0x100b32,0x5c33fa,0x53fffc),

        new("Dawn Patrol","kills in one run",10,d=>d.best,4,0x492248,0xef777c,0xffdb94),
        new("Canal Fog","kills in one run",25,d=>d.best,0,0x182632,0x648999,0xd0e3db),
        new("Hornet","kills in one run",50,d=>d.best,1,0x1a1618,0xe9a824,0xffed56),
        new("Deep Freeze","kills in one run",100,d=>d.best,3,0x132154,0x4259d6,0x60deff),
        new("Catacomb","kills in one run",200,d=>d.best,2,0x231529,0x8e5887,0xffccd1),
        new("Solar Rift","kills in one run",350,d=>d.best,5,0x2a1019,0xc82e0d,0xffdb62),

        new("Featherweight","runs with 10+ kills",1,d=>d.runs,1,0x352a35,0x9a7165,0xffdbb5),
        new("Last Stop","runs with 10+ kills",2,d=>d.runs,3,0x1b2635,0x44667a,0xffc42a),
        new("Sanctuary","runs with 10+ kills",3,d=>d.runs,5,0x301253,0x914cc8,0xffcf70),
        new("Lone Wolf","runs with 10+ kills",5,d=>d.runs,0,0x1b1b2b,0x50516a,0xc6c7ea),
        new("Lifeline","runs with 10+ kills",10,d=>d.runs,4,0x8c172d,0xff6262,0xfff2e7),
        new("Giant Slayer","runs with 10+ kills",20,d=>d.runs,2,0x231d16,0xba7b21,0xffef8e),

        new("Urban Fox","versus kills",1,d=>d.versus,3,0x252631,0x797886,0xff8037),
        new("Breakwater","versus kills",5,d=>d.versus,0,0x142447,0x2569ba,0x86e7fc),
        new("Dead Heat","versus kills",10,d=>d.versus,1,0x211428,0xe41e55,0xffc7cf),
        new("First Light","versus kills",25,d=>d.versus,4,0x223174,0xba57a2,0xffce88),
        new("King Cobra","versus kills",50,d=>d.versus,2,0x122f30,0x388b82,0xffdb66),
        new("Overload","versus kills",100,d=>d.versus,5,0x171932,0x4255eb,0xff95fc)
    };
    [Serializable]
    public struct WeaponProgress
    {
        public int paint,kills,heads,best,runs,versus,credited,creditedHeads;
    }
    public WeaponProgress[] progress=new WeaponProgress[NightWatch.Catalogue.Length];

    internal void CreditWeapon(int gun,bool versus,int count,int heads)
    {
        ref var entry=ref progress[gun];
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
    }

    internal sealed class Camo
    {
        internal readonly string Name,Goal;
        internal readonly int Target;
        internal readonly Func<WeaponProgress,long> Count;
        readonly int style;
        readonly Color dark,mid,light;
        Texture2D texture;
        internal Camo(string name,string goal,int target,Func<WeaponProgress,long> count,int style,int a,int b,int c)
        {
            Name=name;Goal=goal;Target=target;Count=count;this.style=style;
            Color Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            dark=Ink(a);mid=Ink(b);light=Ink(c);
        }
        internal bool Unlocked(WeaponProgress data)=>Count(data)>=Target;
        internal Texture2D Pattern=>texture?texture:texture=Bake();

        // Periodic fields wrap at UV seams. Bake once for both the swatch and the weapon.
        Texture2D Bake()
        {
            const int size=256;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true){name=Name};
            var pixels=new Color32[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float x=i*(2*Mathf.PI/size),y=j*(2*Mathf.PI/size);
                float ripple=Mathf.Sin(3*x+2*y)+.55f*Mathf.Cos(5*y-x)+.27f*Mathf.Sin(9*x-7*y);
                float value=style switch{
                    0=>ripple+.6f*Mathf.Cos(4*x-3*y)+.23f*Mathf.Sin(14*x+12*y),
                    1=>Mathf.Sin(7*x+3*y+2*ripple+.3f*Mathf.Sin(17*y)),
                    2=>Mathf.Cos(8*x+Mathf.Sin(6*y))+Mathf.Cos(12*y),
                    3=>Mathf.Sin(i/8*43+j/8*73)+.65f*Mathf.Cos(i/24*17+j/16*37),
                    4=>Mathf.Sin(3*y+ripple*2+Mathf.Cos(x)),
                    _=>1-4*Mathf.Abs(ripple)
                };
                Color ink=style==4?Color.Lerp(dark,light,value*.5f+.5f):value<-.2f?dark:value>.75f?light:mid;
                if(style==4 && Mathf.Abs(value)<.8f) ink=mid;
                pixels[j*size+i]=ink;
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }
    }
}
