using UnityEngine;

// One colour language for every screen, borrowed from the signs around Oploo:
// road-sign blue is a place or the thing you have selected, lamp amber is a value you can
// change or spend, and red is only ever danger.
internal static class Theme
{
    public static readonly Color Night=new(.022f,.03f,.047f);
    public static readonly Color Panel=new(.038f,.047f,.064f,.97f);
    public static readonly Color Chalk=new(.95f,.95f,.92f);
    public static readonly Color Haze=new(.69f,.735f,.79f);
    public static readonly Color Sign=new(.075f,.265f,.62f);
    // Yellow diversion signs: the other side, in a match between teams.
    public static readonly Color Detour=new(1,.67f,.05f);
    public static readonly Color SignInk=new(.05f,.17f,.42f);
    // The game blends in linear space, where thin white washes turn into pale grey.
    // These are slate tints instead, so quiet buttons stay dark behind their labels.
    public static readonly Color Track=new(.19f,.215f,.26f,.94f);
    public static readonly Color Line=new(.33f,.36f,.42f,.6f);
    public static readonly Color Lamp=new(1,.735f,.31f);
    public static readonly Color Danger=new(.95f,.2f,.13f);
    public static readonly Color Good=new(.45f,.86f,.6f);

    // Eight squad colours.
    public static readonly Color[] Team={
        new(.35f,.86f,1),new(1,.62f,.22f),new(.45f,1,.46f),new(1,.38f,.46f),
        new(.78f,.56f,1),new(1,.93f,.34f),new(.21f,1,.8f),new(1,.55f,.84f)};

    public static Color Fade(Color c,float alpha)=>new(c.r,c.g,c.b,c.a*alpha);
}
