using UnityEngine;

// The badges on a player card, drawn like the team icons: one colour, cut out of plain shapes.
internal sealed partial class NightOverlay
{
    readonly Texture2D[] emblems=new Texture2D[EmblemCount];
    internal const int EmblemCount=15;
    // Made the first time somebody shows one.
    public void Emblem(int kind,float cx,float cy,float size,Color tint)
    {
        if(!emblems[kind]) emblems[kind]=TeamInk((u,v)=>EmblemShape(kind,u,v));
        Stamp(emblems[kind],cx-size*.5f,cy-size*.5f,size,size,0,tint);
    }

    // A background, the emblem on a dark field, the name and what they have reached.
    public void Card(float x,float y,float w,float h,SaveData.Card card,string name,string line)
    {
        var back=SaveData.Backgrounds[card.Background];
        Board(x,y,w,h,back.A);
        Wash(x+h,y,w-h,h,back.B,0,w-h,true);
        Board(x,y,h,h,Theme.Fade(Theme.Night,.62f));
        Panel(x,y+h-4,w,4,Theme.Fade(Theme.Night,.5f));
        Emblem(card.Emblem,x+h*.5f,y+h*.5f,h*.68f,card.Prestige>0?Theme.Lamp:Theme.Bone);
        float left=x+h+18,room=w-h-34,mark=0;
        if(card.Prestige>0)
        {
            string rank=SaveData.Roman[card.Prestige];
            mark=Mathf.Max(40,Measure(rank,24)+22);
            Plaque(x+w-mark-14,y+14,mark,34,Theme.Night,Theme.Lamp);
            Label(x+w-mark-14,y+13,mark,34,rank,24,Theme.Lamp,true);
            mark+=12;
        }
        int size=Mathf.RoundToInt(h*.28f);
        while(size>16 && Measure(name,size)>room-mark) size--;
        Label(left,y+h*.10f,room-mark,h*.36f,name,size,Theme.Chalk,false);
        Label(left,y+h*.45f,room,h*.24f,SaveData.Titles[card.Title].Name,Mathf.RoundToInt(h*.155f),Theme.Bone,false);
        Label(left,y+h*.68f,room,h*.22f,line,Mathf.RoundToInt(h*.14f),Theme.Lamp,false);
    }

    static readonly float[] Hat={-.40f,.02f,-.14f,.66f,.10f,.98f,.20f,.70f,.40f,.02f};
    static readonly float[] Beard={-.37f,-.10f,-.26f,-.48f,0,-.68f,.26f,-.48f,.37f,-.10f};
    static readonly float[] Coat={-.30f,-.36f,-.56f,-.92f,.56f,-.92f,.30f,-.36f};
    static readonly float[] Horn={-.16f,.10f,-.94f,.50f,-.94f,-.42f,-.16f,0};
    static readonly float[] LeftPage={-.94f,-.50f,-.94f,.54f,-.50f,.64f,-.06f,.46f,-.06f,-.66f,-.50f,-.44f};
    static readonly float[] Wing={-.10f,.10f,-.86f,.80f,-.62f,.16f,-.26f,-.18f};
    static readonly float[] Tail={-.34f,-.10f,-.98f,-.30f,-.94f,-.56f,-.20f,-.38f};
    static bool Disc(float u,float v,float x,float y,float r)=>(u-x)*(u-x)+(v-y)*(v-y)<r*r;
    internal static bool EmblemShape(int kind,float u,float v)
    {
        switch(kind)
        {
            case 0: return MillShape(u,v);
            case 1: return ChurchShape(u,v);
            case 2: return SkullShape(u,v);
            case 3: // a knife, point up
            {
                float along=(u+v)*.7071f,side=(u-v)*.7071f;
                bool blade=along>-.14f && along<.98f && side>-.16f && side<.13f && side<(.98f-along)*.62f-.14f;
                bool guard=Mathf.Abs(along+.22f)<.055f && Mathf.Abs(side)<.27f;
                bool grip=along>-.94f && along<-.32f && Mathf.Abs(side)<.125f;
                return blade || guard || grip && Mathf.Abs(along+.62f)>.05f;
            }
            case 4: return PerkShape(GrenadeIcon,u,v);
            case 5: // a sparrow on the wing
            {
                bool body=(u-.10f)*(u-.10f)/.26f+(v+.20f)*(v+.20f)/.10f<1;
                bool head=Disc(u,v,.54f,.12f,.25f);
                bool beak=u>.72f && u<.99f && Mathf.Abs(v-.12f)<(.99f-u)*.42f;
                bool wing=InPoly(u,v,Wing),gap=!wing && InPoly(u+.05f,v-.07f,Wing);
                return wing || (body || head || beak || InPoly(u,v,Tail)) && !gap && !Disc(u,v,.60f,.17f,.055f);
            }
            case 6: // a crosshair
            {
                float r=Mathf.Sqrt(u*u+v*v);
                float near=Mathf.Min(Mathf.Abs(u),Mathf.Abs(v));
                return r>.56f && r<.70f || near<.055f && r>.30f && r<.95f || r<.085f;
            }
            case 7: return Mathf.Abs(u)<.27f && Mathf.Abs(v)<.82f || Mathf.Abs(v)<.27f && Mathf.Abs(u)<.82f;
            case 8: return PerkShape(1,u,v);
            case 9: // a gravestone with a cross cut out
            {
                bool stone=Mathf.Abs(u)<.52f && v>-.72f && v<.38f || Disc(u,v,0,.38f,.52f);
                bool cross=Mathf.Abs(u)<.075f && v>-.20f && v<.62f || Mathf.Abs(v-.34f)<.075f && Mathf.Abs(u)<.27f;
                return stone && !cross || Mathf.Abs(u)<.82f && v>-.92f && v<-.78f;
            }
            case 10: return PerkShape(PrizeIcon+2,u,v);
            case 11: // a garden gnome: hat, nose, beard and coat
            {
                if(InPoly(u,v,Hat)) return true;
                if(Disc(u,v,0,-.10f,.12f)) return true;
                if(Disc(u,v,0,-.10f,.17f)) return false;
                if(InPoly(u,v,Beard)) return true;
                return InPoly(u,v,Coat) && !InPoly(u*.88f,(v+.05f)*.92f,Beard);
            }
            case 12: // an air-raid siren: a horn to each side on a mast
            {
                float a=Mathf.Abs(u);
                bool horns=InPoly(-a,v,Horn);
                bool motor=a<.14f && v>-.16f && v<.30f;
                bool mast=a<.065f && v<-.10f && v>-.94f || a<.30f && v<-.80f && v>-.94f;
                bool sound=false;
                for(int i=0;i<2;i++)
                {
                    float r=Mathf.Sqrt(u*u+(v-.30f)*(v-.30f)),at=.34f+i*.24f;
                    sound|=Mathf.Abs(r-at)<.05f && v>.30f+a*.9f;
                }
                return horns || motor || mast || sound;
            }
            case 13: // an open book
            {
                float a=-Mathf.Abs(u);
                if(!InPoly(a,v,LeftPage)) return false;
                float slope=v-(.1f-Mathf.Abs(a+.50f)*.28f);
                bool line=a>-.82f && a<-.20f && (Mathf.Abs(slope-.24f)<.035f || Mathf.Abs(slope)<.035f || Mathf.Abs(slope+.24f)<.035f);
                return !line;
            }
            default: // a five-pointed star
            {
                float turn=Mathf.Atan2(u,v+.06f),r=Mathf.Sqrt(u*u+(v+.06f)*(v+.06f));
                float part=Mathf.Repeat(turn+Mathf.PI*.2f,Mathf.PI*.4f)-Mathf.PI*.2f;
                // The edge of a point runs from the tip at .98 to the notch at .40.
                const float tip=.98f,notch=.40f,half=Mathf.PI*.2f;
                float x=Mathf.Abs(Mathf.Sin(part))*r,y=Mathf.Cos(part)*r;
                float nx=Mathf.Sin(half)*notch,ny=Mathf.Cos(half)*notch;
                return (x-0)*(ny-tip)-(y-tip)*(nx-0)>0;
            }
        }
    }
}
