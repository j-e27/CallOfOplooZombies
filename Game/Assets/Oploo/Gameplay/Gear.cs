using UnityEngine;

public sealed partial class NightWatch
{
    // A weapon's numbers, BO2 style: base damage per shot never scales with the
    // round, it drops off between two ranges, and a headshot multiplies it by the
    // weapon class (shotguns carry no headshot bonus). Pellet damage is per pellet.
    public struct Shot
    {
        public readonly int Close,Far,Pellets;
        public readonly float Head;
        public readonly float Splash;
        public readonly bool Explosive;
        // A bolt's blast, on top of the direct hit: damage in the middle and at the edge of Splash.
        public readonly int BlastCentre,BlastEdge;
        public Shot(int close,int far,int pellets,float head,bool explosive=false,float splash=0,int centre=0,int edge=0)
        { Close=close;Far=far;Pellets=pellets;Head=head;Explosive=explosive;Splash=splash;BlastCentre=centre;BlastEdge=edge; }
    }
    // Crosshair family / real-weapon handling class, indexed like Catalogue.
    public enum WeaponClass { Pistol, Smg, Rifle, Lmg, Shotgun, Sniper, Energy, Wind, Launcher, Crossbow }
    public sealed class Gear
    {
        public readonly string Key,Name,Packed;
        public readonly int Size,PackedSize,Price;
        public readonly float Interval,PackedInterval,AimScale;
        public readonly bool Repeat;
        public readonly Shot Base,Upgraded;
        // Real-range and spread data (BO2 style): hard cutoff, damage falloff
        // window, hip-fire cone half-angle in degrees and the ADS multiplier.
        public readonly WeaponClass Class;
        public readonly float MaxRange,FalloffStart,FalloffEnd,HipSpread,AdsSpread;
        // Full reload in seconds, before Speed Cola halves it. A belt-fed LMG takes
        // longer than a magazine swap, so this is per gun instead of one constant.
        public const float DefaultReload=1.25f;
        public readonly float ReloadSeconds;
        // Wonder weapons: rarer in the box, and too odd a shape to hang attachments on.
        public bool Wonder=>Class is WeaponClass.Energy or WeaponClass.Wind;
        public bool LadderOnly=>Class is WeaponClass.Launcher or WeaponClass.Crossbow;
        public float LookScale(float blend)=>Mathf.Lerp(1,AimScale,blend);
        // BO2 ADS move speed for this weapon's class (see AimMoveScale).
        public float AimMove{get{int i=System.Array.IndexOf(Catalogue,this);return AimMoveScale[i<0?0:i];}}
        public Gear(string key,string name,string packed,int size,int packedSize,float interval,float packedInterval,
            bool repeat,int price,float aimScale,WeaponClass cls,float maxRange,float falloffStart,float falloffEnd,
            float hipSpread,float adsSpread,Shot baseShot,Shot upgraded,float reload=DefaultReload)
        {
            Key=key;Name=name;Packed=packed;Size=size;PackedSize=packedSize;
            Interval=interval;PackedInterval=packedInterval;Repeat=repeat;Price=price;AimScale=aimScale;
            Class=cls;MaxRange=maxRange;FalloffStart=falloffStart;FalloffEnd=falloffEnd;
            HipSpread=hipSpread;AdsSpread=adsSpread;
            Base=baseShot;Upgraded=upgraded;
            ReloadSeconds=reload;
        }
        public Shot Fire(bool packed)=>packed?Upgraded:Base;
        public int Magazine(bool packed)=>packed?PackedSize:Size;
        public float Cadence(bool packed)=>packed?PackedInterval:Interval;
        // BO2 zombie reserves per gun, as a multiple of the magazine: M1911 8/80, MP5 30/120,
        // Remington 6/48, AK74u 20/160, RPD 100/400, Python 6/84, MP40 32/192, AN-94 30/300,
        // DSR-50 4/48, MSMC 30/120. Packed: Mustang & Sally 12/50 (48 here), Remington 10/70,
        // AK74u 40/280, RPD 125/750, MP40 64/256, AN-94 45/540, DSR-50 8/96, M16 30/270.
        // Ray Gun 20/160, packed 30/150 (BO2: 40/200). The Klap v/d molenwiek 2/12, packed 4/24, like the Thundergun.
        // Five-seveN 20/120, M1927 50/350, Galil 35/315, FAL 20/180, M14 8/96, S12 10/60,
        // HAMR 125/375, Barrett 10/60. Uzi 32/160, P90 50/250, Olympia 2/40, StG-44 30/180, SCAR-H 20/160,
        // FAMAS 25/200, MG42 75/375, SVD 10/80. Luger 8/64, PPK 7/63, Sten 32/160, Skorpion 20/140,
        // M1 Carbine 15/120, Lee-Enfield 10/50.
        public static readonly int[] BaseReserve={10,4,8,8,4,4,14,6,10,4,4,12,4,8,6,6,7,9,9,12,6,3,6,5,5,20,6,8,8,5,8,8,9,5,7,8,5,5,8};
        public static readonly int[] PackedReserve={4,4,7,7,6,4,14,4,12,9,4,12,4,5,6,6,5,10,12,12,6,4,6,4,5,30,6,8,8,5,8,8,8,5,6,8,5,5,8};
        public static int ReserveCount(Gear gun,bool packed,int magazine)
        {
            int i=System.Array.IndexOf(Catalogue,gun);
            if(i<0) i=0;
            return magazine*(packed?PackedReserve[i]:BaseReserve[i]);
        }
        // A packed gun keeps the same belt-change animation in BO2.
        public float ReloadTime(bool packed)=>ReloadSeconds;
    }
    // Black Ops II class numbers: pistols 20-450, SMGs 85-110, rifles 120-170,
    // shotgun 4 pellets of 150-310, LMG 140, sniper 800 with a x8 head. The first
    // four after the starter are the three wall buys and the box LMG.
    public static readonly Gear[] Catalogue={
        // key, name, packed, size, packedSize, interval, packedInterval, repeat, price, aimScale,
        // class, maxRange, falloffStart, falloffEnd, hipSpread, adsSpread, base, upgraded[, reload]
        new("op12","M1911 CLASSIC","MUSTANG & SALLY",8,12,.10f,.20f,false,0,.78f,
            WeaponClass.Pistol,25,8,25,2.2f,.15f,
            new Shot(20,11,1,3.5f),new Shot(1000,700,1,1,true,2.2f),1.25f),
        new("spark","MP5 TACTICAL","MP5 K RAPID",24,36,.10f,.075f,true,1000,.72f,
            WeaponClass.Smg,25,8,25,3.0f,.15f,
            new Shot(90,40,1,4),new Shot(140,80,1,5),1.85f),
        new("cinder","REMINGTON 870","REMINGTON 870 STRIKER",6,10,.75f,.75f,false,1500,.65f,
            WeaponClass.Shotgun,15,3,14,7.0f,.20f,
            new Shot(310,15,4,1),new Shot(600,30,4,1),0.55f),
        new("vespers","AK-74 RIFLE","AK-74FU2",20,40,.08f,.08f,true,1200,.55f,
            WeaponClass.Rifle,40,8,28,2.4f,.12f,
            new Shot(120,80,1,5),new Shot(190,140,1,5),2.1f),
        // BO2 RPD: a 100-round belt (125 packed), the game's ReserveCount rule
        // gives 600/750, and its belt change is the slowest in the class (4.8 s, 2.4 s
        // with Speed Cola) so the extra bullets are paid for with a long reload.
        new("eclipse","RPD LIGHT MACHINE","RPD HEAVY",100,125,.08f,.08f,true,0,.62f,
            WeaponClass.Lmg,35,8,28,4.0f,.15f,
            new Shot(140,100,1,4),new Shot(180,140,1,5),4.8f),
        new("k12","M9 SERVICE PISTOL","M9 TACTICAL",9,15,.13f,.11f,false,0,.78f,
            WeaponClass.Pistol,25,8,25,2.0f,.15f,
            new Shot(110,60,1,3),new Shot(260,170,1,4),1.3f),
        new("wolf",".44 MAGNUM",".44 COBRA",6,9,.5f,.44f,false,0,.72f,
            WeaponClass.Pistol,25,8,25,2.8f,.12f,
            new Shot(450,120,1,4),new Shot(900,300,1,5),2.8f),
        new("duin","MP40 CLASSIC","MP40 TWIN",32,64,.112f,.10f,true,1250,.74f,
            WeaponClass.Smg,25,8,25,3.2f,.15f,
            new Shot(110,60,1,3),new Shot(200,120,1,4),2.1f),
        new("brak","AN-94 RIFLE","AN-94 HYPERBURST",30,45,.11f,.095f,true,2000,.55f,
            WeaponClass.Rifle,40,8,28,2.2f,.12f,
            new Shot(120,75,1,5),new Shot(200,160,1,5),2.5f),
        new("peel","M16A1 RIFLE","M16 FULL-AUTO",20,30,.26f,.22f,false,0,.52f,
            WeaponClass.Rifle,40,8,28,2.6f,.12f,
            new Shot(170,100,1,5),new Shot(260,200,1,5),1.9f),
        new("donder","AA-12 AUTO SHOTGUN","AA-12 STRIKER",12,18,.21f,.17f,true,0,.66f,
            WeaponClass.Shotgun,15,3,14,8.0f,.22f,
            new Shot(150,20,4,1),new Shot(560,80,4,1),2.8f),
        new("reiger","DSR-50 SNIPER","DSR-50 MASTER",4,8,1.2f,.95f,false,0,.32f,
            WeaponClass.Sniper,65,20,60,5.0f,.01f,
            new Shot(800,550,1,8),new Shot(1000,690,1,9),2.9f),
        new("msmc","MSMC","MSMC NIGHT SHIFT",30,45,.083f,.067f,true,0,.74f,
            WeaponClass.Smg,24,7,23,3.3f,.14f,
            new Shot(85,36,1,4),new Shot(145,85,1,5),1.75f),
        // The Ray Gun: 1,000 on a direct hit and 300-1,500 in the blast, 181 rounds a minute.
        // It fires bolts (Bolts.cs), so MaxRange is how far one flies and nothing falls off.
        // The bolt goes exactly where the dot is: no spread, from the hip or aimed.
        // Black Ops 2 adds only ammo with Pack-a-Punch (40/200); here the direct hit doubles
        // too and the blast grows by half, so that a shot at the ground still counts in later rounds.
        // To pay for that, the packed gun holds 30 and 150: as many shots in all as the plain one.
        new("straal","RAY GUN","KORENBLIKSEM",20,30,.331f,.331f,false,0,.74f,
            WeaponClass.Energy,60,59,60,0,.10f,
            new Shot(1000,1000,1,1,true,3.2f,1500,300),new Shot(2000,2000,1,1,true,3.2f,2250,450),3f),
        // The Klap v/d molenwiek, the miller's staff. Its gust (Gust.cs) kills whatever it catches in any round,
        // so the damage is only a label. MaxRange is how far it kills; it knocks back to twice that.
        new("wiek","KLAP V/D MOLENWIEK","MOLENKLOENKER",2,4,.6f,.6f,false,0,.78f,
            WeaponClass.Wind,10,9,10,3.0f,.20f,
            new Shot(9999,9999,1,1,true),new Shot(9999,9999,1,1,true),3.4f),
        new("vijf","FIVE-SEVEN PISTOL","FIVE-SEVEN VIOLET",20,30,.12f,.10f,false,0,.78f,
            WeaponClass.Pistol,25,8,25,2.1f,.15f,
            new Shot(140,85,1,4),new Shot(280,190,1,4),1.5f),
        // The drum pays for its 50 rounds with a slower swap and slower aiming than the other SMGs.
        new("trom","M1927 CLASSIC","M1927 MIDNIGHT",50,75,.092f,.08f,true,0,.72f,
            WeaponClass.Smg,25,8,25,3.4f,.15f,
            new Shot(115,60,1,4),new Shot(200,120,1,5),2.6f),
        new("galm","GALIL RIFLE","GALIL THUNDER",35,50,.08f,.08f,true,0,.55f,
            WeaponClass.Rifle,40,8,28,2.4f,.12f,
            new Shot(140,95,1,5),new Shot(220,170,1,5),2.3f),
        new("valk","FAL BATTLE RIFLE","FAL HEAVY",20,30,.11f,.10f,false,0,.53f,
            WeaponClass.Rifle,42,10,30,2.6f,.12f,
            new Shot(200,130,1,5),new Shot(320,240,1,5),2.2f),
        new("eik","M14 CLASSIC","M14 MARKSMAN",8,16,.13f,.11f,false,0,.52f,
            WeaponClass.Rifle,45,10,32,2.6f,.10f,
            new Shot(190,120,1,5),new Shot(320,240,1,5),2.2f),
        new("storm","S12 SHOTGUN","S12 STORM",10,15,.17f,.15f,false,0,.66f,
            WeaponClass.Shotgun,15,3,14,7.5f,.22f,
            new Shot(160,15,4,1),new Shot(580,80,4,1),2.5f),
        // A drum of 125 at 625 rounds a minute, with a little less waiting than the belt of the RPD.
        new("hamer","HAMR LIGHT MACHINE","HAMR ANVIL",125,150,.096f,.088f,true,0,.60f,
            WeaponClass.Lmg,36,8,30,3.8f,.15f,
            new Shot(160,110,1,4),new Shot(210,160,1,5),4.2f),
        // Weaker shots than the DSR-50, but it needs no bolt between them.
        new("kanon","BARRETT M82","BARRETT TITAN",10,15,.62f,.54f,false,0,.32f,
            WeaponClass.Sniper,65,20,60,5.5f,.01f,
            new Shot(675,470,1,6),new Shot(1000,725,1,7),3.1f),
        // The third delivery. Real magazines, with numbers that sit between the guns of their class.
        new("kort","UZI CLASSIC","UZI CYCLONE",32,64,.10f,.085f,true,0,.74f,
            WeaponClass.Smg,25,8,25,3.2f,.15f,
            new Shot(105,50,1,4),new Shot(190,115,1,5),2.0f),
        new("zwerm","P90 COMPACT","P90 SWARM",50,75,.067f,.06f,true,0,.72f,
            WeaponClass.Smg,25,8,25,3.1f,.14f,
            new Shot(90,38,1,4),new Shot(150,85,1,5),2.6f),
        // Two barrels stay two barrels in the Pack-a-Punch, so all of the upgrade goes into the shells.
        new("dubbel","OLYMPIA SHOTGUN","OLYMPIA EMBER",2,2,.30f,.24f,false,0,.65f,
            WeaponClass.Shotgun,16,4,15,6.0f,.20f,
            new Shot(400,30,4,1),new Shot(1125,120,4,1),2.9f),
        new("oud","STG-44 CLASSIC","STG-44 IRON",30,45,.115f,.10f,true,0,.55f,
            WeaponClass.Rifle,38,8,27,2.3f,.12f,
            new Shot(150,100,1,4),new Shot(240,180,1,5),2.3f),
        new("schar","SCAR-H RIFLE","SCAR-H TEMPEST",20,30,.10f,.09f,true,0,.53f,
            WeaponClass.Rifle,42,10,30,2.6f,.12f,
            new Shot(170,115,1,5),new Shot(270,200,1,5),2.2f),
        new("haan","FAMAS RIFLE","FAMAS ROOSTER",25,40,.06f,.055f,true,0,.54f,
            WeaponClass.Rifle,40,8,28,2.5f,.12f,
            new Shot(120,75,1,5),new Shot(190,140,1,5),2.4f),
        // 1,200 rounds a minute: each one is lighter than those of the other machine guns.
        new("zaag","MG42 LIGHT MACHINE","MG42 BUZZSAW",75,125,.05f,.048f,true,0,.62f,
            WeaponClass.Lmg,36,8,30,4.4f,.16f,
            new Shot(130,90,1,4),new Shot(170,130,1,5),4.4f),
        // The lightest of the snipers, and the quickest.
        new("sperwer","SVD SNIPER","SVD HAWK",10,15,.24f,.20f,false,0,.34f,
            WeaponClass.Sniper,60,20,55,5.2f,.01f,
            new Shot(420,300,1,6),new Shot(700,500,1,7),2.6f),
        // Six that nobody hopes for, though the M1 Carbine is a cheap start on the second floor. The box needs them: without a poor prize a good one is no luck.
        // All are weaker than the AK-74 from the church wall.
        new("haak","LUGER PISTOL","LUGER VIPER",8,14,.17f,.15f,false,0,.78f,
            WeaponClass.Pistol,25,8,25,2.1f,.15f,
            new Shot(100,55,1,3),new Shot(300,190,1,4),1.6f),
        new("zak","PPK POCKET PISTOL","PPK AGENT",7,12,.14f,.12f,false,0,.80f,
            WeaponClass.Pistol,22,7,21,2.4f,.15f,
            new Shot(70,35,1,3),new Shot(260,160,1,4),1.3f),
        new("pijp","STEN GUN","STEN MIDNIGHT",32,48,.12f,.10f,true,0,.74f,
            WeaponClass.Smg,24,7,23,3.8f,.17f,
            new Shot(75,35,1,3),new Shot(190,110,1,4),2.5f),
        new("prik","SKORPION","SKORPION STING",20,35,.071f,.063f,true,0,.76f,
            WeaponClass.Smg,20,6,18,4.0f,.18f,
            new Shot(50,22,1,3),new Shot(120,65,1,4),1.7f),
        new("licht","M1 CARBINE","M1 CARBINE COURIER",15,25,.15f,.13f,false,600,.56f,
            WeaponClass.Rifle,38,9,28,2.7f,.12f,
            new Shot(115,75,1,3),new Shot(280,200,1,4),2.2f),
        // One round at a time, by hand. A headshot still counts for a lot.
        new("boer","LEE-ENFIELD","LEE-ENFIELD POACHER",10,15,1.05f,.9f,false,0,.50f,
            WeaponClass.Rifle,55,15,48,3.6f,.06f,
            new Shot(400,300,1,4),new Shot(1100,800,1,5),3.0f),
        // Only the last two stages of Gun Game. One shot, then a full reload.
        new("buis","BAZOOKA","BAZOOKA",1,1,1f,1f,false,0,.62f,
            WeaponClass.Launcher,70,20,65,3f,.08f,
            new Shot(120,120,1,1,true,2.6f,115,0),new Shot(120,120,1,1,true,2.6f,115,0),2.65f),
        new("boog","CROSSBOW","CROSSBOW",1,1,1f,1f,false,0,.55f,
            WeaponClass.Crossbow,75,25,70,2f,.05f,
            new Shot(110,110,1,1),new Shot(110,110,1,1),1.85f)
    };
    internal static readonly int BoxEnd=System.Array.FindIndex(Catalogue,g=>g.LadderOnly);
    // BO2 ADS move-speed multiplier per class, indexed like Catalogue (additive):
    // op12 pistol 1.0, spark SMG .80, cinder shotgun .80, vespers rifle .70,
    // eclipse LMG .60, k12 pistol 1.0, wolf pistol 1.0, duin SMG .80,
    // brak rifle .70, peel rifle .70, donder shotgun .80, reiger sniper .45, msmc SMG .80,
    // straal 1.0 like the pistols, wiek .80, vijf 1.0, trom .80, galm, valk and eik .70, storm .80,
    // hamer .60, kanon .45, kort, zwerm and dubbel .80, oud, schar and haan .70, zaag .60, sperwer .45,
    // haak and zak 1.0, pijp and prik .80, licht and boer .70.
    public static readonly float[] AimMoveScale={1.0f,.80f,.80f,.70f,.60f,1.0f,1.0f,.80f,.70f,.70f,.80f,.45f,.80f,1.0f,.80f,1.0f,.80f,.70f,.70f,.70f,.80f,.60f,.45f,.80f,.80f,.80f,.70f,.70f,.70f,.60f,.45f,1.0f,1.0f,.80f,.80f,.70f,.70f,.55f,.75f};
    public Gear Current {get;private set;}
    // A sight that magnifies fills the view once it is at the eye.
    public bool Scoped(float aim)=>Magnification>0 && aim>=.8f && !Out && !Finished;
    static readonly float[] ZoomSteps={2.5f,5,8};
    int zoomStep=1;
    // How many times a scope enlarges what you see, or 0 for a gun without one.
    public float Magnification=>Current.Class==WeaponClass.Sniper?Fitted==Mod.Zoom?ZoomSteps[zoomStep]:4:Fitted==Mod.Scope?3:0;
    // The scroll wheel stops at either end, a key goes round.
    public void Zoom(int by,bool round=false)
    {
        int next=zoomStep+by;
        zoomStep=round?(next+ZoomSteps.Length)%ZoomSteps.Length:Mathf.Clamp(next,0,ZoomSteps.Length-1);
    }
    // AimScale belongs to the ordinary view over the sights, or to the four times scope of a sniper rifle.
    // More zoom slows the mouse down by as much, so a target feels equally far away on the screen.
    const float PlainZoom=1.55f;
    public float AimLook(float blend)=>Mathf.Lerp(1,Magnification==0?Current.AimScale:
        Current.AimScale*(Current.Class==WeaponClass.Sniper?4:PlainZoom)/Magnification,blend);
    public Gear Spare {get;private set;}
    public Gear Offer {get;private set;}
    public Site Box {get;private set;}
    public float OfferTime {get;private set;}
    // Seconds the weapons roll by in the open box, and how long the prize then waits.
    public const float BoxRoll=4.5f,BoxWait=10;
    public const int RollCost=950,PackCost=5000,RepackCost=2500;
    public static readonly string[] Attachments={"Grip","Reflex sight","Long barrel","Stock","Quickdraw","Drum magazine","3x scope","Variable scope"};
    // Classes are saved with these numbers, so new ones go at the end.
    public enum Mod { None,Grip,Reflex,Barrel,Stock,Quickdraw,Drum,Scope,Zoom }
    internal const Mod LastMod=Mod.Zoom;
    public Mod Fitted {get;private set;}
    Mod spareMod;
    // A shuffled cycle per weapon and match. Derive it from shared state so reading
    // a prompt, swapping guns or reconnecting never rerolls the offer.
    internal int attachmentSeed;
    readonly Mod[] cycle=new Mod[(int)LastMod];
    Gear cycleGun;
    int cycleSeed,cycleLength;
    Mod NextMod
    {
        get
        {
            if(cycleGun!=Current || cycleSeed!=attachmentSeed)
            {
                cycleGun=Current;
                cycleSeed=attachmentSeed;
                var random=new System.Random(unchecked(attachmentSeed+GunIndex*7919));
                cycleLength=0;
                for(var mod=Mod.Grip;mod<=LastMod;mod++)
                {
                    if(mod is Mod.Reflex or Mod.Scope or Mod.Zoom && !Fits(Current,mod)) continue;
                    int at=random.Next(cycleLength+1);
                    cycle[cycleLength++]=cycle[at];
                    cycle[at]=mod;
                }
            }
            int index=System.Array.IndexOf(cycle,Fitted,0,cycleLength);
            return cycle[(index+1)%cycleLength];
        }
    }
    public string ModName=>Fitted==Mod.None?"":Attachments[(int)Fitted-1];
    public float AimedSpeed=>Current.AimMove*(Fitted==Mod.Stock?1.22f:1f);
    public float AimTime=>Ads[GunIndex]*(Fitted switch{Mod.Quickdraw=>.63f,Mod.Reflex=>.9f,Mod.Scope=>1.15f,_=>1});
    public float RangeScale=>Fitted==Mod.Barrel?1.25f:1f;
    // How far a bullet still hits. A scope reaches further, but does not keep the damage up.
    public float Reach=>Current.MaxRange*(Fitted==Mod.Scope?1.5f:RangeScale);
    static int MagSize(Gear gun,bool packed,Mod mod)=>gun.Magazine(packed)+
        (mod==Mod.Drum?Mathf.CeilToInt(gun.PackedSize*.4f):0);
    int SpareCapacity=>MagSize(Spare,SparePacked,spareMod);
    public bool Packed {get;private set;}
    public bool SparePacked {get;private set;}
    public int Repacks {get;private set;}
    readonly System.Collections.Generic.HashSet<Gear> boxTaken=new();
    public float NameTime {get;private set;}
    int stored,stock;
    void ResetGear()
    {
        otherRoll=false;
        NameTime=0;
        Current=Catalogue[0];
        Spare=Offer=null;
        third=default; extraSlot=0;
        Box=Site.None;
        OfferTime=stored=stock=0;
        boxTaken.Clear();
        ClearPress();
        otherPress=false;
        Packed=SparePacked=false;
        Fitted=spareMod=Mod.None;
        Repacks=0;
    }
    void Equip(Gear item)
    {
        if(Spare==null){Spare=Current;stored=Ammo;stock=Reserve;SparePacked=Packed;spareMod=Fitted;}
        else if(Has(1) && third.gun==null){third=HeldGun;extraSlot=0;}
        NameTime=2.5f;
        Current=item;
        ChangeWeapon();
        Packed=false;
        Fitted=Mod.None;
        Ammo=item.Size;
        Reserve=Gear.ReserveCount(item,false,Ammo);
        Reload=0;
    }
    public bool Swap()
    {
        if(Drinking) return false;
        if(Spare==null || Finished) return false;
        // Nothing to change to while the other gun is in the Pack-a-Punch.
        if(InPress!=null && Spare==InPress && third.gun==null) return false;
        NameTime=2.5f;
        Rotate();
        if(InPress!=null && Current==InPress) Rotate();
        Reload=0;
        ChangeWeapon();
        if(Ammo==0 && Reserve>0) BeginReload();
        return true;
    }
    void Rotate()
    {
        if(third.gun!=null)
        {
            (HeldGun,SecondGun,third)=(SecondGun,third,HeldGun);
            extraSlot=(extraSlot+2)%3;
        }
        else (HeldGun,SecondGun)=(SecondGun,HeldGun);
    }
    // Wall-buy ammo is half price for a gun you own; a Pack-a-Punched copy costs
    // full price, so upgrading a wall gun also makes its bullets cost more.
    int AmmoCost(Gear item)=>(Own(item) && !(item==Current?Packed:item==Spare?SparePacked:third.packed))?item.Price/2:item.Price;
    // Which guns hang on the walls, from HouseWall on.
    internal static readonly int[] WallGuns={1,2,3,System.Array.FindIndex(Catalogue,g=>g.Key=="licht"),7,8};
    static Gear Wall(Site site)=>Catalogue[WallGuns[site-Site.HouseWall]];
    bool Own(Gear item)=>Current==item || Spare==item || third.gun==item;
    internal string CompareGear(Site site)
    {
        if(site<Site.HouseWall || site>LastBox) return null;
        if(site>=Site.GardenBox && (BoxBusy || OfferTime<=0 || OfferTime>BoxWait || site!=Box)) return null;
        var item=site>=Site.GardenBox?Offer:Wall(site);
        if(item==null || Own(item) || !otherPress && item==InPress) return null;
        var old=Packed?Current.Upgraded:Current.Base;
        int damage=item.Base.Close*item.Base.Pellets-old.Close*old.Pellets;
        int size=item.Size-Current.Magazine(Packed);
        int rpm=Mathf.RoundToInt(60/item.Interval-60/Current.Cadence(Packed));
        string changes=(damage==0?"":$"    Close damage {damage:+0;-0}")+
            (size==0?"":$"    Mag {size:+0;-0}")+(rpm==0?"":$"    RPM {rpm:+0;-0}");
        return changes==""?null:"vs equipped"+changes;
    }
    public string GearPrompt(Site site,string key)
    {
        if(site>=Site.GardenBox)
        {
            if(BoxBusy) return "Teammate using weapon box";
            if(OfferTime<=0) return $"[{key}]   Weapon box   /   {RollCost} pts";
            if(site!=Box) return "Collect your other roll first";
            if(OfferTime>BoxWait) return "Rolling...";
            string swap=FreeSlot?"":"Replace "+Current.Name+"   /   ";
            return $"[{key}]   Take {Offer.Name}   /   {swap}{Mathf.CeilToInt(OfferTime)}s left";
        }
        var item=Wall(site);
        if(!otherPress && item==InPress) return $"{item.Name}   /   In the Pack-a-Punch";
        if(Own(item) && Rules.Ammo) return $"{item.Name}   /   Ammo is unlimited";
        if(Own(item)) return $"[{key}]   {item.Name} ammo   /   {AmmoCost(item)} pts";
        return $"[{key}]   {item.Name}   /   {item.Price} pts"+(FreeSlot?"":"   /   Replace "+Current.Name);
    }
    // Like BO2 the box can also hand out the wall-buy guns; a gun already taken from the box
    // is skipped while a fresh one remains. The Ray Gun turns up two times for every three of another gun, and so does the Klap v/d molenwiek.
    Gear DrawFromBox()
    {
        const int First=1;
        static int Weight(Gear gun)=>gun.Wonder?2:3;
        bool fresh=false;
        for(int i=First;i<BoxEnd && !fresh;i++) if(!Own(Catalogue[i]) && !boxTaken.Contains(Catalogue[i])) fresh=true;
        int available=0;
        for(int i=First;i<BoxEnd;i++) if(!Own(Catalogue[i]) && (!fresh || !boxTaken.Contains(Catalogue[i]))) available+=Weight(Catalogue[i]);
        if(available==0) return null;
        int choice=loot.Next(available);
        for(int i=First;i<BoxEnd;i++)
            if(!Own(Catalogue[i]) && (!fresh || !boxTaken.Contains(Catalogue[i])) && (choice-=Weight(Catalogue[i]))<0) return Catalogue[i];
        return null;
    }
    bool BuyGear(Site site)
    {
        if(site>=Site.GardenBox)
        {
            if(BoxBusy) return false;
            if(OfferTime>0)
            {
                if(Box!=site || OfferTime>BoxWait) return false;
                boxTaken.Add(Offer);
                Equip(Offer);
                MessageLeft=0;
                CloseRoll();
                return true;
            }
            if(Points<RollCost) return Notify($"Need {RollCost-Points} more points");
            boxUse++;
            if(TeddyRoll())
            {
                firstBox=false;
                RelocateBox();
                return true;
            }
            var drawn=DrawFromBox();
            if(drawn==null) return Notify("Weapon box has nothing left");
            Offer=drawn;
            rolls++;
            Box=site;
            OfferTime=BoxRoll+BoxWait;
            Points-=RollCost;
            return true;
        }
        var item=Wall(site);
        if(!otherPress && item==InPress) return Notify($"{item.Name} is in the Pack-a-Punch");
        int cost=AmmoCost(item);
        if(Own(item) && Rules.Ammo) return Notify("Reserve full");
        if(Own(item) && (item==Current?Reserve:item==Spare?stock:third.stock)>=Gear.ReserveCount(item,item==Current?Packed:item==Spare?SparePacked:third.packed,item==Current?Capacity:item==Spare?SpareCapacity:ThirdCapacity)) return Notify("Reserve full");
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        if(!Own(item)){Equip(item);MessageLeft=0;return true;}
        if(item==third.gun) third.stock=Gear.ReserveCount(third.gun,third.packed,ThirdCapacity);
        else if(item==Spare) stock=Gear.ReserveCount(Spare,SparePacked,SpareCapacity);
        else
        {
            Reserve=Gear.ReserveCount(Current,Packed,Capacity);
            if(Ammo==0 && Reload<=0) BeginReload();
        }
        return Notify(item.Name+" reserve filled",true);
    }

    // A wonder weapon has nowhere to fit an attachment, so its first upgrade is also its last.
    bool FullyPacked=>Packed && Current.Wonder;
    int PackPrice=>Packed?RepackCost:FreePacks>0?0:PackCost;
    public string PackPrompt(string key)=>PressBusy?"Teammate using the Pack-a-Punch":
        InPress!=null?PressReady?$"[{key}]   Take {InPress.Packed}{(PressAfter==Mod.None?"":" + "+Attachments[(int)PressAfter-1])}   /   {Mathf.CeilToInt(PressTime)}s left":$"Upgrading {InPress.Name}...":
        FullyPacked?$"{Current.Packed}   /   Fully upgraded":Packed
        ?$"[{key}]   Fit {Attachments[(int)NextMod-1]}   /   {Current.Packed}   /   {RepackCost} pts"
        :$"[{key}]   Pack-a-Punch   {Current.Name}   /   {(PackPrice==0?"Free, from the giant":PackCost+" pts")}";
    bool BuyPack()
    {
        if(!Powered) return Notify("Pack-a-Punch needs the mill generator");
        if(PressBusy) return false;
        if(InPress!=null) return PressReady && TakeGun();
        if(FullyPacked) return Notify("Already fully upgraded");
        int cost=PackPrice;
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        MessageLeft=0;
        if(cost==0) FreePacks--;
        InsertGun();
        return true;
    }

    // Test hooks: the scripted runs shop without walking an economy first.
    internal void Grant(int points)=>Points+=points;
    // The survival milestone hands the scripted player the loadout a real player owns
    // by Round 5: a bought rifle, packed, both upgrade perks and the field kit. Buying
    // them through the shops is what VerifyUpgrades covers.
    internal void PreviewSight(Mod mod,int zoom=0){Fitted=mod;Zoom(-9);Zoom(zoom);}
    internal void SimulateLoadout(Gear item,bool packed,bool doubleTap,bool deadshot)
    {
        Equip(item);
        if(packed)
        {
            Packed=true;
            Ammo=Capacity;
            Reserve=Gear.ReserveCount(Current,true,Capacity);
        }
        if(doubleTap) perks[2]=true;
        if(deadshot) perks[3]=true;
        Health=MaxHealth=FieldKitHealth;
        Points=6000;
        otherRoll=false;
        NameTime=0;
    }

    // Inspect a settled mid-reload pose without generating a muzzle flash.
    internal void SimulateReload()
    {
        Ammo=Capacity==1?0:1;
        ReadyIn=0;
        BeginReload();
        Reload=ReloadDuration*.54f;
    }

    internal bool VerifyGear(System.Action<Vector3,float,string> shot)
    {
        // ADS move-speed table: one multiplier per catalogue entry, in catalogue order.
        bool ads=AimMoveScale.Length==Catalogue.Length &&
            Catalogue[0].AimMove==1f && Catalogue[1].AimMove==.80f && Catalogue[2].AimMove==.80f &&
            Catalogue[3].AimMove==.70f && Catalogue[4].AimMove==.60f && Catalogue[5].AimMove==1f &&
            Catalogue[6].AimMove==1f && Catalogue[7].AimMove==.80f && Catalogue[8].AimMove==.70f &&
            Catalogue[9].AimMove==.70f && Catalogue[10].AimMove==.80f && Catalogue[11].AimMove==.45f && Catalogue[13].AimMove==1f;
        var scaleList=new System.Text.StringBuilder();
        foreach(var gun in Catalogue) scaleList.Append(gun.Key).Append('=').Append(gun.AimMove).Append(' ');
        Debug.Log($"ADS move scales={ads} {scaleList}");
        Reset();
        Vector3 home=new(17,.08f,-22.9f),garden=new(35.6f,.08f,-18.4f),yard=new(72.25f,.08f,43);
        bool UseAt(Site site,Vector3 p)=>Use(site,p,(Sites[(int)site]-p-Vector3.up*1.52f).normalized,false);
        bool ok=!UseAt(Site.HouseWall,home) && !UseAt(Site.GardenBox,garden) && Points==0;
        Points=10000;
        MessageLeft=0;
        shot(home,90,"WallBuy");
        ok &= UseAt(Site.HouseWall,home) && Points==10000-Catalogue[1].Price && Capacity==24 && !UseAt(Site.HouseWall,home);
        Reserve-=3;
        ok &= Swap() && Capacity==Catalogue[0].Size && UseAt(Site.HouseWall,home) && Points==10000-Catalogue[1].Price*3/2 && Swap() && Reserve==96;
        Debug.Log($"Wall buy and swap={ok}");
        // A Pack-a-Punched wall gun loses the half-price ammo: prompt and charge agree on full price.
        bool halfPrompt=GearPrompt(Site.HouseWall,"E").Contains($"{Catalogue[1].Price/2} pts");
        Packed=true;
        Reserve-=4;
        int packedBefore=Points;
        ok &= halfPrompt && UseAt(Site.HouseWall,home) && Points==packedBefore-Catalogue[1].Price &&
            Reserve==4*Catalogue[1].PackedSize && Packed &&
            GearPrompt(Site.HouseWall,"E").Contains($"{Catalogue[1].Price} pts");
        Debug.Log($"Pack-a-Punched wall ammo={ok}");
        int after=Points;
        ok &= UseAt(Site.GardenBox,garden) && Points==after-RollCost && !UseAt(Site.GardenBox,garden);
        MessageLeft=0;
        // Half a second in, the lid is open and the weapons are rolling.
        TickSites(.5f);
        shot(garden,0,"RandomBoxRolling");
        ok &= OfferTime>BoxWait && !UseAt(Site.GardenBox,garden);
        MessageLeft=0;
        TickSites(BoxRoll-.4f);
        shot(garden,0,"RandomBox");
        ok &= Offer!=Current && Offer!=Spare && UseAt(Site.GardenBox,garden) && Current==Offer && Points==after-RollCost;
        Debug.Log($"Garden box={ok}");
        var mill=MillPoint(1.5f,.08f,0);
        var nave=ChurchPoint(9,.08f,2.77f);
        var bikeShop=WatchView.SchoolRoute.Along(35.32f,-7.35f)+Vector3.up*.08f;
        var hall=HallPoint(4.3f,.08f,-3.6f);
        ok &= !UseAt(Site.BikeShopWall,bikeShop) && !UseAt(Site.HallWall,hall);
        ok &= !UseAt(Site.MillWall,mill) && !UseAt(Site.ChoirWall,nave) && !UseAt(Site.GraveBox,yard);
        StairsOpen=StreetOpen=ChurchOpen=MillOpen=true;
        Equip(Catalogue[4]);
        bool west=UseAt(Site.MillWall,mill);
        MessageLeft=0;
        shot(mill,19,"MillBuy");
        bool east=UseAt(Site.ChoirWall,nave);
        MessageLeft=0;
        shot(nave,-20.6f,"ChoirBuy");
        var upper=new Vector3(10.7f,Upstairs.Level,-24.4f);
        bool above=UseAt(Site.UpperWall,upper) && Current.Key=="licht" && !UseAt(Site.UpperWall,new(10.7f,.08f,-24.4f));
        MessageLeft=0;
        shot(upper,0,"UpperBuy");
        Points=10000;
        bool south=UseAt(Site.BikeShopWall,bikeShop) && Current.Key=="duin";
        shot(bikeShop,-126.87f,"BikeShopBuy");
        bool north=UseAt(Site.HallWall,hall) && Current.Key=="brak";
        Debug.Log($"Bike shop wall={south} hall wall={north}");
        ok &= south && north;
        ActiveBox=Site.GraveBox;
        var before=Current;
        bool box=UseAt(Site.GraveBox,yard);
        TickSites(16);
        bool expired=OfferTime==0 && Current==before;
        Debug.Log($"Mill wall={west} choir wall={east} upper wall={above} grave box={box} expired={expired}");
        Reset();
        return ok && ads && west && east && above && box && expired && Current==Catalogue[0] && Spare==null && OfferTime==0;
    }

    // Why a machine could not be reached: each ring sample, what it answered instead,
    // and whether a wall stood in the way.
    string Probe(Site site)
    {
        var centre=Sites[(int)site];
        var report=new System.Text.StringBuilder();
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI/4;
            var p=centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.35f;
            p.y=.08f;
            var dir=(centre-Vector3.up*1.52f-p).normalized;
            report.Append($"[{p.x:F1},{p.z:F1}]={Nearby(p,dir)}{(Physics.Linecast(p+Vector3.up*1.52f,centre,1)?"/wall":"")} ");
        }
        return report.ToString();
    }
    // A stand-in for a player walking up to a station: sample a ring around it for a
    // spot the station answers from, so a machine buried in a wall fails the test.
    bool Approach(Site site,out Vector3 spot,out Vector3 aim)
    {
        var centre=Sites[(int)site];
        // The Pack-a-Punch is solid and wider than the ring, so begin right in front of it.
        var front=site==Site.Pack?PackRotation*Vector3.back:Vector3.right;
        float first=Mathf.Atan2(front.z,front.x);
        for(int i=0;i<16;i++)
        {
            float angle=first+i*Mathf.PI/8;
            var p=centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.35f;
            p.y=.08f;
            var dir=(centre-Vector3.up*1.52f-p).normalized;
            if(site==Site.Pack && AtPress(p,.31f) || Nearby(p,dir)!=site) continue;
            spot=p;
            aim=dir;
            return true;
        }
        spot=aim=Vector3.zero;
        return false;
    }

    // Every gun is offered exactly the sights that work on it, and each one is worth having.
    bool VerifyOptics()
    {
        var held=HeldGun;
        float hold=aimHold;
        int step=zoomStep;
        bool ok=true;
        aimHold=1;
        foreach(var gun in Catalogue)
        {
            if(gun.Wonder || gun.LadderOnly) continue;
            bool sniper=gun.Class==WeaponClass.Sniper;
            HeldGun=(gun,true,Mod.None,1,0);
            ok &= Magnification==(sniper?4:0) && Scoped(1)==sniper && !Scoped(.5f);
            float look=AimLook(1),reach=Reach,time=AimTime,spread=CurrentSpread;
            var seen=new System.Collections.Generic.HashSet<Mod>();
            while(seen.Add(NextMod))
            {
                Fitted=NextMod;
                if(Fitted==Mod.Reflex) ok &= Magnification==0 && AimTime<time && CurrentSpread<spread;
                else if(Fitted==Mod.Scope) ok &= Magnification==3 && Scoped(1) && Reach>reach && AimTime>time && CurrentSpread<spread && AimLook(1)<look;
                else if(Fitted==Mod.Zoom)
                {
                    Zoom(-9);
                    float near=AimLook(1);
                    ok &= Scoped(1) && Magnification==ZoomSteps[0] && near>look;
                    for(int i=1;i<ZoomSteps.Length;i++){Zoom(1);ok &= Magnification==ZoomSteps[i] && AimLook(1)<near;}
                    Zoom(1);
                    ok &= Magnification==ZoomSteps[^1];
                    Zoom(1,true);
                    ok &= Magnification==ZoomSteps[0];
                }
            }
            foreach(var sight in new[]{Mod.Reflex,Mod.Scope,Mod.Zoom}) ok &= seen.Contains(sight)==Fits(gun,sight);
        }
        HeldGun=held;
        aimHold=hold;
        zoomStep=step;
        return ok;
    }

    // Pack-a-Punch, Re-pack, Double Tap II and Deadshot on the real damage rule.
    internal bool VerifyUpgrades(System.Action<Vector3,float,string> shot)
    {
        bool ok=VerifyPress() && PackCost==5000 && RepackCost==2500;
        Reset();
        var pistol=Catalogue[0].Fire(false);
        // Pellets, class headshots, the range floor and the fact that a headshot
        // multiplies only what the class says it does.
        ok &= Catalogue[2].Fire(false).Pellets==4 && Catalogue[2].Fire(false).Head==1;
        ok &= Blast(Catalogue[2].Fire(false),1,false)==310*4 &&
            Blast(Catalogue[2].Fire(false),1,true)==310*4 &&
            Blast(Catalogue[2].Fire(false),DropEnd+5,false)==15*4;
        ok &= Blast(pistol,1,false)==20 && Blast(pistol,1,true)==70 && Blast(pistol,DropEnd+5,false)==11;
        ok &= Blast(Catalogue[3].Fire(false),1,true)==120*5;
        ok &= Catalogue[3].Fire(false).Head==5;
        // The full armoury: thirty-seven weapons, unique keys, BO2 class numbers.
        var keys=new System.Collections.Generic.HashSet<string>();
        bool roster=Catalogue.Length==39 && Catalogue[36].Key=="boer" && Catalogue[30].Key=="sperwer" && Catalogue[25].Key=="dubbel" && Catalogue[22].Key=="kanon" && Catalogue[15].Key=="vijf" && Catalogue[14].Key=="wiek" && Catalogue[13].Key=="straal" && Catalogue[12].Key=="msmc" && Catalogue[12].Class==WeaponClass.Smg &&
            AimMoveScale.Length==Catalogue.Length && Ads.Length==Catalogue.Length &&
            Empty.Length==Catalogue.Length && Rise.Length==Catalogue.Length;
        foreach(var gun in Catalogue)
        {
            roster &= keys.Add(gun.Key) && gun.Size>0 && (gun.PackedSize>gun.Size || gun.Key=="dubbel" || gun.LadderOnly) &&
                gun.Price>=0 && gun.AimScale>0 && gun.AimScale<1 && gun.Upgraded.Close>=gun.Base.Close &&
                gun.ReloadSeconds>0 && gun.ReloadSeconds<=5.5f;
        }
        roster &= Catalogue[6].Base.Close==450 && Catalogue[6].Base.Head==4 &&
            Catalogue[11].Key=="reiger" && Catalogue[11].Base.Close==800 && Catalogue[11].Base.Head==8 &&
            Catalogue[10].Base.Pellets==4 && Catalogue[10].Base.Head==1 &&
            Catalogue[6].Interval>Catalogue[8].Interval && Catalogue[2].Interval>Catalogue[1].Interval &&
            // BO2 RPD: 100-round belt (125 packed) and the slowest reload in the roster.
            Catalogue[4].Size==100 && Catalogue[4].PackedSize==125 &&
            Catalogue[4].ReloadTime(false)==Catalogue[4].ReloadTime(true) &&
            Catalogue[4].ReloadSeconds>=3.5f && Catalogue[4].ReloadSeconds>Catalogue[3].ReloadSeconds;
        Debug.Log($"Roster guns={Catalogue.Length} ok={roster}");
        ok &= roster;
        // Range/spread model: every gun has a hard range, a falloff window inside it
        // and a hip cone with a tighter ADS multiplier, and the deterministic spread
        // stream reproduces the same cone offsets for the same seed.
        bool spreadData=Catalogue.Length==39;
        foreach(var gun in Catalogue)
            spreadData &= gun.MaxRange>0 && gun.FalloffStart>0 && gun.FalloffEnd>gun.FalloffStart &&
                gun.FalloffEnd<=gun.MaxRange && (gun.Class==WeaponClass.Energy?gun.HipSpread==0:gun.HipSpread>0) && gun.AdsSpread>0 && gun.AdsSpread<1;
        uint s1=ShotSeed^0x1234u,s2=s1;
        bool spreadRepeat=true;
        for(int i=0;i<16;i++)
        {
            var a=SpreadAim(Vector3.forward,7f,ref s1);
            var b=SpreadAim(Vector3.forward,7f,ref s2);
            spreadRepeat &= (a-b).sqrMagnitude<1e-12f && Vector3.Angle(Vector3.forward,a)<=7.01f &&
                a.z>0.9f && Mathf.Abs(a.magnitude-1f)<1e-4f;
        }
        spreadData &= spreadRepeat && SpreadAim(Vector3.forward,0f,ref s1)==Vector3.forward;
        Debug.Log($"Range and spread data ok={spreadData}");
        ok &= spreadData;
        // Round 1 walkers have 150 health: eight body shots or three headshots, as in BO2.
        ok &= Mathf.CeilToInt(ZombieHealth(1)/(float)Blast(pistol,1,false))==8 &&
            Mathf.CeilToInt(ZombieHealth(1)/(float)Blast(pistol,1,true))==3;
        Debug.Log($"Damage model pistol={Blast(pistol,1,false)}/{Blast(pistol,1,true)} cinder={Blast(Catalogue[2].Fire(false),1,false)} vespers={Blast(Catalogue[3].Fire(false),1,true)}");
        Points=20000;
        bool locked=!Powered && !Use(Site.Pack,Sites[(int)Site.Pack]+PackRotation*new Vector3(0,-1.27f,-1.35f),PackRotation*Vector3.forward,false);
        StreetOpen=MillOpen=ChurchOpen=true;
        // The machine answers nothing until the generator runs.
        bool dark=Approach(Site.Pack,out var spot,out var aim);
        Powered=true;
        bool found=Approach(Site.Pack,out spot,out aim);
        float facing=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
        int score=Points;
        bool pack=found && Use(Site.Pack,spot,aim,false) && !Packed && HandsEmpty && !Use(Site.Pack,spot,aim,false);
        TickSites(PackWork*.35f);
        shot(spot,facing,"PackAPunchWorks");
        TickSites(PackWork*.65f+.5f);
        shot(spot,facing,"PackAPunchReady");
        pack &= Use(Site.Pack,spot,aim,false) && Packed && Points==score-PackCost &&
            Capacity==12 && Ammo==12 && Reserve==48;
        string name=Current.Packed;
        bool punch=Blast(FireShot(),1,false)==1000 && FireShot().Splash>0;
        shot(spot,facing,"PackAPunch");
        shot(Sites[(int)Site.Pack]+PackRotation*new Vector3(0,-1.27f,-2.45f),PackRotation.eulerAngles.y,"PunchCounter");
        var offered=NextMod;
        bool repack=PackPrompt("F").Contains(Attachments[(int)offered-1]) && Use(Site.Pack,spot,aim,false);
        TickSites(PackWork);
        repack &= Use(Site.Pack,spot,aim,false) && Repacks==1 && Fitted==offered && Points==score-PackCost-RepackCost && Blast(FireShot(),1,false)==1000;
        bool VerifyReflex()
        {
            float old=aimHold;
            aimHold=1;
            bool tighter=CurrentSpread<Current.HipSpread*Current.AdsSpread;
            aimHold=old;
            return tighter;
        }
        // All six pistol attachments must appear once before the first offer repeats.
        var tested=new System.Collections.Generic.HashSet<Mod>();
        for(int i=1;i<=(int)Mod.Drum;i++)
        {
            var mod=Fitted;
            repack &= tested.Add(mod) && ModName==Attachments[(int)mod-1];
            repack &= mod switch
            {
                Mod.Grip=>CurrentSpread<Current.HipSpread,
                Mod.Reflex=>VerifyReflex(),
                Mod.Barrel=>RangeScale>1 && PelletDamage(Current,FireShot(),20,false)>Blast(FireShot(),20,false),
                Mod.Stock=>AimedSpeed>Current.AimMove,
                Mod.Quickdraw=>AimTime<.15f,
                Mod.Drum=>Capacity>Current.PackedSize && Ammo==12 && Reserve==48,
                _=>false
            };
            shot(spot,facing,"Mod"+mod);
            if(i<(int)Mod.Drum){Points+=RepackCost;repack &= BuyPack();TickSites(PackWork);repack &= BuyPack();}
        }
        repack &= NextMod==offered;
        // Put the drum back on to check its extra rounds across a weapon swap.
        for(int i=0;i<6 && Fitted!=Mod.Drum;i++)
        {
            Points+=RepackCost;
            repack &= BuyPack();TickSites(PackWork);repack &= BuyPack();
        }
        var afterDrum=NextMod;
        repack &= Capacity==17;
        BeginReload();
        ReloadTick(Reload,false,false);
        repack &= Ammo==17 && Reserve==43;
        Equip(Catalogue[1]);
        repack &= Fitted==Mod.None && Swap() && Fitted==Mod.Drum && Capacity==17;
        repack &= NextMod==afterDrum && afterDrum!=Mod.Drum;
        bool optics=VerifyOptics();
        repack &= optics;
        Debug.Log($"Pack-a-Punch locked={locked} dark={dark} found={found} packed={pack} {name} splash={FireShot().Splash} re-pack={repack} punch={punch} optics={optics}");
        // Double Tap II doubles bullets and speeds the cadence, but never the
        // explosive round the packed pistol fires.
        int explosive=Blast(FireShot(),1,false);
        Equip(Catalogue[3]);
        Packed=true;
        int bullets=Blast(FireShot(),1,false);
        float cadence=FireDelay;
        StreetOpen=ChurchOpen=true;
        var tapOK=Approach(Site.DoubleTap,out spot,out aim);
        facing=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
        Points=20000;
        bool doubleTap=tapOK && Use(Site.DoubleTap,spot,aim,false) && Has(2) &&
            Blast(FireShot(),1,false)==bullets*2 && FireDelay<cadence;
        shot(spot,facing,"DoubleTap");
        int head=Blast(FireShot(),1,true);
        var markOK=Approach(Site.Deadshot,out spot,out aim);
        if(!markOK) Debug.Log("Deadshot unreachable: "+Probe(Site.Deadshot));
        facing=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
        bool deadshot=markOK && Use(Site.Deadshot,spot,aim,false) && Has(3) && Blast(FireShot(),1,true)==head && CurrentSpread<Current.HipSpread;
        shot(spot,facing,"Deadshot");
        bool exempt=Blast(Catalogue[0].Fire(true),1,false)==explosive;
        Debug.Log($"Double Tap={doubleTap} body {bullets}->{Blast(FireShot(),1,false)} deadshot={deadshot} head {head}->{Blast(FireShot(),1,true)} explosive exempt={exempt}");
        Reset();
        // A packed shotgun keeps its four pellets and its missing headshot bonus.
        Equip(Catalogue[2]);
        Packed=true;
        bool pellets=Blast(FireShot(),1,false)==600*4 && Blast(FireShot(),1,true)==600*4;
        Reset();
        // A reload lasts the current gun's own time; Speed Cola halves it, and the HUD
        // bar reads the same ReloadDuration.
        Equip(Catalogue[4]);
        Ammo=1;
        BeginReload();
        bool reloadTime=Reload==Catalogue[4].ReloadSeconds && ReloadDuration==Catalogue[4].ReloadSeconds;
        MealPerk=true;
        BeginReload();
        reloadTime &= Mathf.Approximately(Reload,Catalogue[4].ReloadSeconds*.5f) &&
            Mathf.Approximately(ReloadDuration,Catalogue[4].ReloadSeconds*.5f);
        Debug.Log($"Reload time LMG={Catalogue[4].ReloadSeconds} speed cola={Reload} ok={reloadTime}");
        SimulateReload();
        shot(new(3,.08f,-23),-80,"ModReload");
        Reset();
        return ok && locked && !dark && found && pack && punch && repack && doubleTap && exempt && deadshot && pellets && reloadTime;
    }
}
