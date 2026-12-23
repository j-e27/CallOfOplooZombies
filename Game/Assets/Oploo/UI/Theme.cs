using UnityEngine;

// One colour language for every screen, borrowed from the signs around Oploo:
// road-sign blue is a place or the thing you have selected, lamp amber is a value you can
// change or spend, and red is only ever danger. The Colours setting swaps the
// hues that carry meaning; text and layout never change with it.
internal static class Theme
{
    public static readonly string[] Schemes={"Standard","Red-green safe","Blue-yellow safe"};
    public static readonly string[] CrosshairNames={"White","Green","Cyan","Yellow","Pink"};
    public static int Scheme,CrosshairTint;

    public static readonly Color Night=new(.022f,.03f,.047f);
    public static readonly Color Panel=new(.03f,.042f,.066f,.86f);
    public static readonly Color Chalk=new(.95f,.95f,.92f);
    public static readonly Color Haze=new(.69f,.735f,.79f);
    public static readonly Color Sign=new(.075f,.265f,.62f);
    public static readonly Color SignInk=new(.05f,.17f,.42f);
    // The game blends in linear space, where thin white washes turn into pale grey.
    // These are slate tints instead, so quiet buttons stay dark behind their labels.
    public static readonly Color Track=new(.19f,.215f,.26f,.94f);
    public static readonly Color Line=new(.33f,.36f,.42f,.6f);
    static readonly Color[] lamp={new(1,.735f,.31f),new(.98f,.89f,.3f),new(1,.74f,.78f)};
    static readonly Color[] danger={new(.95f,.2f,.13f),new(1,.45f,.02f),new(.96f,.16f,.16f)};
    static readonly Color[] good={new(.45f,.86f,.6f),new(.4f,.76f,1),new(.2f,.86f,.84f)};
    public static Color Lamp=>lamp[Scheme];
    public static Color Danger=>danger[Scheme];
    public static Color Good=>good[Scheme];

    static readonly Color[] crosshair={Color.white,new(.35f,1,.42f),new(.3f,.95f,1),new(1,.95f,.25f),new(1,.45f,.85f)};
    public static Color Crosshair=>crosshair[CrosshairTint];

    // Eight squad colours. The safe set differs in lightness as well as hue.
    static readonly Color[] team={
        new(.35f,.86f,1),new(1,.62f,.22f),new(.45f,1,.46f),new(1,.38f,.46f),
        new(.78f,.56f,1),new(1,.93f,.34f),new(.21f,1,.8f),new(1,.55f,.84f)};
    static readonly Color[] safeTeam={
        new(.4f,.76f,1),new(.93f,.62f,0),new(.98f,.92f,.35f),new(.86f,.42f,.08f),
        new(.85f,.52f,.7f),new(.96f,.96f,.96f),new(.1f,.68f,.52f),new(.3f,.45f,.95f)};
    public static Color[] Team=>Scheme==0?team:safeTeam;

    public static Color Fade(Color c,float alpha)=>new(c.r,c.g,c.b,c.a*alpha);
}
