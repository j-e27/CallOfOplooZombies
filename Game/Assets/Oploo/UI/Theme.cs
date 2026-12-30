using UnityEngine;

// Red Zone menus use warm charcoal and bone. The village signs and team markers keep teal.
internal static class Theme
{
    public static readonly Color Red=new(.79f,.145f,.11f);
    public static readonly Color Coal=new(.091f,.074f,.064f);
    public static readonly Color Slate=new(.205f,.17f,.155f);
    public static readonly Color Bone=new(1,.92f,.82f);
    public static readonly Color Night=new(.026f,.042f,.052f);
    public static readonly Color Panel=new(.047f,.077f,.09f,.95f);
    public static readonly Color Chalk=new(.97f,.945f,.865f);
    public static readonly Color Haze=new(.73f,.8f,.79f);
    public static readonly Color Sign=new(.085f,.345f,.373f);
    // Yellow diversion signs: the other side, in a match between teams.
    public static readonly Color Detour=new(1,.67f,.05f);
    public static readonly Color SignInk=new(.025f,.15f,.17f);
    // The game blends in linear space, where thin white washes turn into pale grey.
    // These are slate tints instead, so quiet buttons stay dark behind their labels.
    public static readonly Color Track=new(.135f,.182f,.20f,.94f);
    public static readonly Color Line=new(.33f,.36f,.42f,.6f);
    public static readonly Color Lamp=new(1,.67f,.285f);
    public static readonly Color Danger=new(.95f,.2f,.13f);
    public static readonly Color Good=new(.45f,.86f,.6f);

    // Eight squad colours.
    public static readonly Color[] Team={
        new(.35f,.86f,1),new(1,.62f,.22f),new(.45f,1,.46f),new(1,.38f,.46f),
        new(.78f,.56f,1),new(1,.93f,.34f),new(.21f,1,.8f),new(1,.55f,.84f)};

    public static Color Fade(Color c,float alpha)=>new(c.r,c.g,c.b,c.a*alpha);
}
