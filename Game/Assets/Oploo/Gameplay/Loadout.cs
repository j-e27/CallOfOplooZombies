using UnityEngine;

// What a player brings to a match between players: two guns with an attachment each, two kinds of
// grenade and three perks. Gun game hands out its own guns and ignores all of this.
public sealed partial class NightWatch
{
    public enum Throw : byte { Grenade, Flash, Smoke }
    public static readonly string[] ThrowNames={"Grenade","Flashbang","Smoke"};
    // Perks in a match between players, one bit each in Kit.Perks.
    public enum Boon { Oranje, DoubleTap, Deadshot, Meal, QuickRevive, Juggernog }
    public static readonly string[] BoonNames={"Oploo Oranje","Double Tap II","Deadshot",MealName,"Quick Revive","Juggernog"};
    public static readonly string[] BoonNotes={"Sprint longer and faster","Shoot a little faster","Less recoil and spread",
        "Reload twice as fast","Heal sooner after a hit","Resist blasts and flashes"};
    public const int BoonLimit=3,ClassCount=5;
    // The first kind is thrown with the grenade key, the second with the key of the lure.
    public const int FirstThrows=2,SecondThrows=1;

    public sealed class Kit
    {
        public string Name;
        public Gear Main,Side;
        public Mod MainMod,SideMod;
        public Throw First,Second=Throw.Flash;
        public int Perks;
        internal Kit(){}
        internal Kit(string name,string main,Mod mainMod,string side,Mod sideMod,Throw first,Throw second,params Boon[] perks)
        {
            Name=name;Main=Gun(main);MainMod=mainMod;Side=Gun(side);SideMod=sideMod;First=first;Second=second;
            foreach(var perk in perks) Perks|=1<<(int)perk;
        }
        public bool Has(Boon perk)=>(Perks>>(int)perk&1)!=0;
        internal int PerkCount
        {
            get
            {
                int count=0;
                for(int i=0;i<BoonNames.Length;i++) count+=Perks>>i&1;
                return count;
            }
        }
        // False when there is no room for another perk.
        internal bool Toggle(Boon perk)
        {
            if(!Has(perk) && PerkCount>=BoonLimit) return false;
            Perks^=1<<(int)perk;
            return true;
        }
        internal Kit Copy()=>(Kit)MemberwiseClone();
        // Another player or an old save can ask for anything, so what is not allowed becomes ordinary.
        internal Kit Sound(Kit ordinary)
        {
            var k=Copy();
            if(k.Main==null || !Primary(k.Main)){k.Main=ordinary.Main;k.MainMod=ordinary.MainMod;}
            if(k.Side==null || !Secondary(k.Side)){k.Side=ordinary.Side;k.SideMod=ordinary.SideMod;}
            if(!Fits(k.Main,k.MainMod)) k.MainMod=Mod.None;
            if(!Fits(k.Side,k.SideMod)) k.SideMod=Mod.None;
            if(k.First>Throw.Smoke) k.First=Throw.Grenade;
            if(k.Second is not (Throw.Flash or Throw.Smoke)) k.Second=Throw.Flash;
            k.Perks&=(1<<BoonNames.Length)-1;
            for(int i=BoonNames.Length-1;i>=0 && k.PerkCount>BoonLimit;i--) k.Perks&=~(1<<i);
            k.Name=CleanName(k.Name,ordinary.Name);
            return k;
        }

        public const int NameLength=14;
        internal static string CleanName(string name,string otherwise)
        {
            var text=new System.Text.StringBuilder();
            foreach(char c in name??"") if(text.Length<NameLength && (char.IsLetterOrDigit(c) || c==' ' || c=='_')) text.Append(c);
            string clean=text.ToString().Trim();
            return clean.Length==0?otherwise:clean;
        }
        // Guns are saved by key, because their place in the Catalogue can change.
        internal string Save()=>string.Join("|",Name,Main.Key,(int)MainMod,Side.Key,(int)SideMod,(int)First,(int)Second,Perks);
        internal static Kit Load(string line,Kit ordinary)
        {
            var part=(line??"").Split('|');
            if(part.Length!=8) return ordinary.Copy();
            int Number(int i)=>int.TryParse(part[i],out int value) && value>=0 && value<256?value:0;
            return new Kit{Name=part[0],Main=Gun(part[1]),MainMod=(Mod)Number(2),Side=Gun(part[3]),SideMod=(Mod)Number(4),
                First=(Throw)Number(5),Second=(Throw)Number(6),Perks=Number(7)}.Sound(ordinary);
        }
    }
    // The classes everybody starts with. Players can change them.
    public static Kit[] Kits=>Armoury.Kits;
    public static bool Primary(Gear gun)=>gun.Class!=WeaponClass.Pistol && !gun.Wonder && !gun.LadderOnly;
    public static bool Secondary(Gear gun)=>gun.Class==WeaponClass.Pistol;
    // What can be hung on a gun and also does something there.
    public static bool Fits(Gear gun,Mod mod)
    {
        bool pistol=gun.Class==WeaponClass.Pistol,loose=gun.Key is "cinder" or "wolf" or "dubbel";
        return mod switch {
            Mod.None or Mod.Barrel or Mod.Grip=>true,
            Mod.Quickdraw=>!loose && gun.Key!="zwerm",
            Mod.Reflex=>gun.Class!=WeaponClass.Sniper,
            Mod.Scope=>gun.Class is WeaponClass.Rifle or WeaponClass.Lmg,
            Mod.Zoom=>gun.Class==WeaponClass.Sniper,
            Mod.Stock=>!pistol,
            Mod.Drum=>!loose && gun.Key is not ("zwerm" or "pijp"),
            _=>false};
    }
    // The numbers against players, for the page where classes are made.
    internal static string GunNote(Gear gun,Mod mod)
    {
        int pellets=gun.Base.Pellets;
        string damage=RivalBase(gun).close+(pellets>1?$" x {pellets}":"")+" damage";
        return $"{damage}, {Mathf.RoundToInt(60/gun.Interval)} a minute, {MagSize(gun,false,mod)} rounds";
    }

    // ---- what the class does in a match

    int boons;
    internal Throw FirstThrow {get;private set;}
    internal Throw SecondThrow {get;private set;}
    // Quick Revive and Juggernog have another meaning here than against zombies, so they are kept apart.
    internal bool Swift=>(boons>>(int)Boon.QuickRevive&1)!=0;
    internal bool Tough=>(boons>>(int)Boon.Juggernog&1)!=0;
    float TapRate=>!DoubleTap?1:Versus?.87f:.75f;
    const float ToughBlast=.6f,ToughFlash=.5f;

    void TakeKit(Kit kit)
    {
        System.Array.Clear(perks,0,perks.Length);
        boons=kit?.Perks??0;
        bool Got(Boon perk)=>kit!=null && kit.Has(perk);
        perks[0]=Got(Boon.Oranje);
        perks[2]=Got(Boon.DoubleTap);
        perks[3]=Got(Boon.Deadshot);
        MealPerk=Got(Boon.Meal);
        FirstThrow=kit?.First??Throw.Grenade;
        SecondThrow=kit?.Second??Throw.Flash;
        Frags=kit==null?0:FirstThrows;
        Lures=kit==null?0:SecondThrows;
    }
    // Used from the next life on, or at once while everyone waits for the start.
    internal void ChooseKit(OplooParty.Member m,Kit kit)
    {
        m.kit=kit.Sound(Kits[0]);
        if(Waiting && Mode!=Contest.GunGame) m.survivor.Arm();
    }
}
