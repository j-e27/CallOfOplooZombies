using System.Collections.Generic;
using UnityEngine;

// The page where players make their own classes for matches against each other. A change counts at
// once: it is saved, and in a match it is what you carry from the next life on.
public partial class VillageWalk
{
    const string ClassesKey="Oploo.Classes",ClassKey="Oploo.Class";
    NightWatch.Kit[] classes;
    Page classReturn;
    // Which gun is being picked: 0 none, 1 the primary, 2 the secondary.
    int picking,classCamo;
    readonly NightWatch.Kit[] beforeReset=new NightWatch.Kit[NightWatch.ClassCount];
    // The kind of gun the picker shows, and for each weapon the attachment under the pointer.
    int rack;
    readonly int[] peek={-1,-1};
    GunStage gunStage;
    GunStage stage=>gunStage??=new GunStage(sun);
    string perkNote="";

    static readonly string[] ModNames={"None","Grip","Reflex","Long barrel","Stock","Quickdraw","Drum mag","3x scope","Var. scope"};
    static readonly string[] ModNotes={"No attachment","Less recoil and a tighter hip fire","Red dot, faster and more accurate aim","Full damage from further away",
        "Walk faster while aiming","Aim faster","More rounds before you reload","Zoom in, steadier and hits further away","Zoom 2.5, 5 or 8 times while you aim"};
    static readonly int[] ThrowIcons={NightOverlay.GrenadeIcon,NightOverlay.FlashIcon,NightOverlay.SmokeIcon};
    static readonly Color[] ThrowTints={new(.73f,.88f,.55f),new(1,.94f,.62f),new(.78f,.84f,.9f)};
    // In the order of NightWatch.Boon.
    static readonly int[] PerkIcons={1,3,4,NightOverlay.MealIcon,5,0};
    static readonly (string title,NightWatch.WeaponClass[] kinds)[] Racks={
        ("Submachine guns",new[]{NightWatch.WeaponClass.Smg}),("Rifles",new[]{NightWatch.WeaponClass.Rifle}),
        ("Shotguns",new[]{NightWatch.WeaponClass.Shotgun}),("Machine guns",new[]{NightWatch.WeaponClass.Lmg}),("Snipers",new[]{NightWatch.WeaponClass.Sniper})};

    void LoadClasses()
    {
        var ordinary=NightWatch.Kits;
        classes=new NightWatch.Kit[NightWatch.ClassCount];
        // Scripted checks always start with the same classes.
        var lines=OplooSave.Scripted?new string[0]:PlayerPrefs.GetString(ClassesKey,"").Split('\n');
        for(int i=0;i<classes.Length;i++) classes[i]=NightWatch.Kit.Load(i<lines.Length?lines[i]:null,ordinary[i]);
        if(!OplooSave.Scripted) kit=Mathf.Clamp(PlayerPrefs.GetInt(ClassKey,0),0,classes.Length-1);
    }
    void SaveClasses()
    {
        if(OplooSave.Scripted) return;
        PlayerPrefs.SetString(ClassesKey,string.Join("\n",System.Array.ConvertAll(classes,k=>k.Save())));
        PlayerPrefs.SetInt(ClassKey,kit);
        PlayerPrefs.Save();
    }
    void OpenClasses()
    {
        classReturn=page;
        classCamo=0;
        page=Page.Classes;
        picking=0;
        perkNote="";
        typing=Item.None;
        ResetFocus();
    }
    // An empty name gets its old one back.
    void EndClassName()
    {
        typing=Item.None;
        for(int i=0;i<classes.Length;i++) classes[i].Name=NightWatch.Kit.CleanName(classes[i].Name,NightWatch.Kits[i].Name);
        SaveClasses();
    }
    void ClassChanged()
    {
        SaveClasses();
        if(party.playing && watch.Versus && watch.Mode!=NightWatch.Contest.GunGame && !watch.Finished) ChooseKit(kit);
    }
    void ClassAction(Item item,int index)
    {
        if(item==Item.ClassName)
        {
            if(typing!=item) EditText(item);
            return;
        }
        if(typing==Item.ClassName) EndClassName();
        perkNote="";
        var set=classes[kit];
        switch(item)
        {
            case Item.ClassCamo:
                classCamo=index;
                Activate(Item.CamoGun,System.Array.IndexOf(NightWatch.Catalogue,index==1?set.Main:set.Side));
                return;
            case Item.Back:
                if(classCamo>0){Restore(Item.ClassCamo,classCamo);classCamo=0;return;}
                if(picking>0){ClosePicker();return;}
                page=classReturn;
                ResetFocus();
                return;
            case Item.ClassPick: kit=index;picking=0;break;
            case Item.ClassReset:
                beforeReset[kit]=set.Copy();
                classes[kit]=NightWatch.Kits[kit].Copy();
                break;
            case Item.ClassUndo:
                if(beforeReset[kit]==null) return;
                classes[kit]=beforeReset[kit];
                beforeReset[kit]=null;
                perkNote="Restored "+classes[kit].Name;
                break;
            case Item.ClassGun:
                picking=index;
                rack=Mathf.Max(0,System.Array.FindIndex(Racks,r=>System.Array.IndexOf(r.kinds,set.Main.Class)>=0));
                ResetFocus();
                return;
            case Item.ClassRack: rack=index;ResetFocus();return;
            case Item.ClassTake:
                var gun=NightWatch.Catalogue[index];
                if(picking==1){set.Main=gun;if(!NightWatch.Fits(gun,set.MainMod)) set.MainMod=NightWatch.Mod.None;}
                else {set.Side=gun;if(!NightWatch.Fits(gun,set.SideMod)) set.SideMod=NightWatch.Mod.None;}
                ClosePicker();
                break;
            case Item.ClassMain: set.MainMod=(NightWatch.Mod)index;break;
            case Item.ClassSide: set.SideMod=(NightWatch.Mod)index;break;
            case Item.ClassFirst: set.First=(NightWatch.Throw)index;break;
            case Item.ClassSecond: set.Second=(NightWatch.Throw)index;break;
            case Item.ClassPerk:
                if(set.Toggle((NightWatch.Boon)index)) break;
                perkNote="Take one off first";
                return;
            default: return;
        }
        if(item!=Item.ClassReset && item!=Item.ClassPick) beforeReset[kit]=null;
        ClassChanged();
    }
    void ClosePicker()
    {
        picking=0;
        ResetFocus();
    }

    // A choice that stays lit while it is chosen. Returns the colour for what is written on it.
    void CheckMark(float x,float y,Color ink)
    {
        for(int i=0;i<5;i++) Fill(x+i,y+6+i,3,3,ink);
        for(int i=1;i<=10;i++) Fill(x+4+i,y+10-i,3,3,ink);
    }

    Color Cell(Item item,float x,float y,float w,float h,int index,bool on,out bool over,bool mark=true)
    {
        over=Hot(item,x,y,w,h,index);
        if(over) overlay.Frame(x-2,y-2,w+4,h+4,2,Theme.Chalk);
        if(item==Item.ClassPerk && on)
        {
            overlay.Board(x,y,w,h,Theme.Slate);
            overlay.Frame(x,y,w,h,2,Gold);
            CheckMark(x+w-24,y+9,Gold);
            return Theme.Chalk;
        }
        if(over) Selected(x,y,w,h);
        else overlay.Board(x,y,w,h,on?Theme.Red:Theme.Slate);
        if(on && mark) Fill(x+w*.5f-12,y+h-6,24,3,Gold);
        return over?Theme.Coal:on?Theme.Chalk:Theme.Haze;
    }

    // One line, in smaller lettering when there is no room for it. A caption would wrap.
    void Fitted(float x,float y,float w,float h,string title,int size,Color ink)
    {
        while(size>10 && overlay.Measure(title,size)>w-4) size--;
        Caption(x,y,w,h,title,size,ink);
    }

    void ClassesPage(float x,float y,float pw)
    {
        if(classCamo>0)
        {
            CamoPanel(x,y,pw,OplooSave.Current);
            Caption(x+140,footer,pw-140,46,"Saved for this weapon across classes and modes",18,Theme.Haze);
            return;
        }
        const float Tall=518;
        // A squarer screen has less room next to the list.
        float Left=pw<1000?196:248;
        float rx=x+Left+20,rw=pw-Left-20;
        overlay.Board(x,y,Left,Tall,Theme.Coal);
        for(int i=0;i<classes.Length;i++)
        {
            float row=y+14+i*66;
            // The chosen one is a road sign, like in the row of classes during a match.
            bool over=Hot(Item.ClassPick,x+14,row,Left-28,60,i),on=i==kit;
            if(over) Selected(x+14,row,Left-28,60);
            else if(on) overlay.Plaque(x+14,row,Left-28,60,Theme.Red,Theme.Chalk);
            else overlay.Board(x+14,row,Left-28,60,Theme.Slate);
            var ink=over?Theme.Coal:on?Theme.Chalk:Theme.Haze;
            Fitted(x+28,row+3,Left-52,30,classes[i].Name,21,over?ink:Theme.Chalk);
            Fitted(x+28,row+29,Left-52,24,ShortName(classes[i].Main),16,ink);
        }
        Field(Item.ClassName,x+14,y+354,Left-28,"Name",classes[kit].Name,NightWatch.Kits[kit].Name);
        if(beforeReset[kit]!=null) Choice(Item.ClassUndo,x+14,y+460,Left-28,44,"Undo reset",true);
        else Choice(Item.ClassReset,x+14,y+460,Left-28,44,"Reset this class");
        overlay.Board(rx,y,rw,Tall,Theme.Coal);
        stage.Hurry=menuPreview;
        if(picking>0) GunPicker(rx+20,y,rw-40);
        else ClassEditor(rx+20,y,rw-40);
        Caption(x+140,footer,pw-140,46,party.playing && watch.Versus?"Changes count from your next life.":"For team deathmatch and free for all. Gun game hands out its own guns.",18,Theme.Haze);
    }
    // The real model on a dark plate. Until its picture is taken the plate stays empty.
    void Portrait(Texture picture,float x,float y,float w,float h)
    {
        if(picture) overlay.Photo(picture,x,y,w,h);
        else Fill(x,y,w,h,GunStage.Backdrop);
    }
    void ClassEditor(float x,float y,float w)
    {
        var set=classes[kit];
        float half=(w-24)*.5f;
        void Weapon(float left,int slot,string title,NightWatch.Gear gun,NightWatch.Mod mod,Item item)
        {
            bool over=Hot(Item.ClassGun,left,y+10,half,96,slot);
            if(over) Selected(left,y+10,half,96);
            else overlay.Board(left,y+10,half,96,Theme.Slate);
            var ink=over?Theme.Coal:Theme.Chalk;
            float label=overlay.Measure(title,15);
            Fitted(left+12,y+9,half-label-56,30,ShortName(gun),20,ink);
            overlay.Right(left+half-32,y+9,30,title,15,over?ink:Theme.Haze);
            overlay.Arrow(left+half-18,y+24,13,ink);
            // The attachment under the pointer is already on the gun. It is known from the frame before.
            var tried=peek[slot-1]>=0 && NightWatch.Fits(gun,(NightWatch.Mod)peek[slot-1])?(NightWatch.Mod)peek[slot-1]:mod;
            int n=System.Array.IndexOf(NightWatch.Catalogue,gun);
            Portrait(stage.Gun(n,tried,(half-8)/62),left+4,y+40,half-8,62);
            var paint=Cell(Item.ClassCamo,left,y+109,half,36,slot,false,out bool hovered,false);
            Swatch(OplooSave.Current.FinishFor(n),left+8,y+115,42,24);
            Fitted(left+61,y+109,half-92,36,"Camo   /   "+OplooSave.Current.FinishName(n),17,hovered?paint:Gold);
            overlay.Arrow(left+half-17,y+127,13,paint);
            if(OplooSave.Current.progress[n].unseen!=0) UnlockDot(left+48,y+116);
            var fitting=new List<NightWatch.Mod>();
            for(var m=NightWatch.Mod.None;m<=NightWatch.LastMod;m++) if(NightWatch.Fits(gun,m)) fitting.Add(m);
            const int Across=4;
            float cell=(half-(Across-1)*6)/Across;
            peek[slot-1]=-1;
            for(int i=0;i<fitting.Count;i++)
            {
                int m=(int)fitting[i];
                float cx=left+i%Across*(cell+6),cy=y+148+i/Across*59;
                var tint=Cell(item,cx,cy,cell,54,m,mod==fitting[i],out bool hot,false);
                if(hot) peek[slot-1]=m;
                if(m==0){Caption(cx+2,cy-1,cell-4,54,ModNames[m],16,tint,true);continue;}
                Portrait(stage.Fitting(fitting[i],(cell-6)/31),cx+3,cy+3,cell-6,31);
                // The lettering never gets smaller than this, so a narrow cell takes the short name.
                string name=overlay.Measure(ModNames[m],16)>cell-4?ModNames[m].Split(' ')[^1]:ModNames[m];
                Caption(cx-4,cy+32,cell+8,21,char.ToUpper(name[0])+name[1..],16,tint,true);
            }
            Fitted(left,y+258,half,24,tried==NightWatch.Mod.None?NightWatch.GunNote(gun,tried):ModNotes[(int)tried],16,Theme.Haze);
        }
        Weapon(x,1,"Primary",set.Main,set.MainMod,Item.ClassMain);
        Weapon(x+half+24,2,"Secondary",set.Side,set.SideMod,Item.ClassSide);
        Fill(x,y+282,w,1,Theme.Line);

        void Throws(float left,string title,Bind key,Item item,int from,int chosen)
        {
            float cap=overlay.Key(left,y+286,22,KeyName(key));
            Caption(left+cap+10,y+282,half-cap-10,30,title,19,Theme.Chalk);
            int count=3-from;
            float cell=(half-(count-1)*6)/count;
            for(int i=0;i<count;i++)
            {
                int kind=from+i;
                float cx=left+i*(cell+6);
                var tint=Cell(item,cx,y+311,cell,37,kind,chosen==kind,out bool hot);
                string name=NightWatch.ThrowNames[kind];
                bool narrow=cell<118;
                int size=narrow?15:17,icon=narrow?20:26;
                float wide=overlay.Measure(name,size)+icon+6,at=cx+(cell-wide)*.5f;
                overlay.PerkIcon(ThrowIcons[kind],at+icon*.5f,y+327,icon,hot?tint:ThrowTints[kind]);
                Caption(at+icon+6,y+308,wide-icon,37,name,size,tint);
            }
        }
        Throws(x,$"Throw {NightWatch.FirstThrows} of these",Bind.Frag,Item.ClassFirst,0,(int)set.First);
        Throws(x+half+24,$"And {NightWatch.SecondThrows} of these",Bind.Decoy,Item.ClassSecond,1,(int)set.Second);
        Fill(x,y+355,w,1,Theme.Line);

        int perks=set.PerkCount;
        Caption(x,y+356,half,30,"Perks",19,Theme.Chalk);
        overlay.Right(x+w,y+356,30,perkNote!=""?perkNote:$"{perks} of {NightWatch.BoonLimit} chosen",17,perkNote!=""?Gold:Theme.Haze);
        float third=(w-16)/3,lead=third<230?38:50;
        for(int i=0;i<NightWatch.BoonNames.Length;i++)
        {
            bool on=set.Has((NightWatch.Boon)i),full=!on && perks>=NightWatch.BoonLimit;
            float cx=x+i%3*(third+8),cy=y+388+i/3*61;
            var tint=Cell(Item.ClassPerk,cx,cy,third,55,i,on,out bool hot);
            if(full && !hot) tint=Theme.Fade(tint,.6f);
            overlay.PerkIcon(PerkIcons[i],cx+lead*.5f+1,cy+27,lead<50?22:26,hot?tint:on?Gold:tint);
            Caption(cx+lead,cy+1,third-lead-6,30,NightWatch.BoonNames[i],lead<50?17:18,hot?tint:full?tint:Theme.Chalk);
            Caption(cx+lead,cy+23,third-lead-4,24,NightWatch.BoonNotes[i],14,tint);
        }
    }
    void GunPicker(float x,float y,float w)
    {
        bool main=picking==1;
        var set=classes[kit];
        var now=main?set.Main:set.Side;
        var shown=now;
        Caption(x,y+8,w,34,main?"Choose a primary weapon":"Choose a secondary weapon",23,Theme.Chalk);
        float top=y+52;
        if(main)
        {
            float tab=(w-(Racks.Length-1)*6)/Racks.Length;
            for(int r=0;r<Racks.Length;r++)
            {
                float cx=x+r*(tab+6);
                var tint=Cell(Item.ClassRack,cx,y+48,tab,38,r,r==rack,out _);
                Caption(cx-2,y+45,tab+4,38,Racks[r].title,tab<150?15:17,tint,true);
            }
            top=y+96;
        }
        var choice=new List<int>();
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
        {
            var gun=NightWatch.Catalogue[i];
            if(main?NightWatch.Primary(gun) && System.Array.IndexOf(Racks[rack].kinds,gun.Class)>=0:NightWatch.Secondary(gun)) choice.Add(i);
        }
        int across=choice.Count>12?4:3,rows=(choice.Count+across-1)/across;
        float cell=(w-(across-1)*8)/across,tall=Mathf.Min(116,(y+484-top)/rows-7);
        for(int n=0;n<choice.Count;n++)
        {
            var gun=NightWatch.Catalogue[choice[n]];
            float cx=x+n%across*(cell+8),cy=top+n/across*(tall+7);
            var tint=Cell(Item.ClassTake,cx,cy,cell,tall,choice[n],gun==now,out bool hot,false);
            Portrait(stage.Gun(choice[n],NightWatch.Mod.None,(cell-8)/(tall-32)),cx+4,cy+4,cell-8,tall-32);
            Fitted(cx+10,cy+tall-29,cell-16,26,ShortName(gun),16,hot?tint:Theme.Chalk);
            if(hot) shown=gun;
        }
        // The gun under the pointer, and otherwise the one you have.
        Caption(x,y+484,w,30,ShortName(shown)+":  "+NightWatch.GunNote(shown,NightWatch.Mod.None),17,Gold);
    }

    // ---- what flashes and smoke do to your view

    float dazeShown;
    // Behind the lettering, but also behind the menus, so opening one does not help.
    void Blindness(float w,float h)
    {
        float daze=watch.Dazed;
        if(daze>dazeShown+.12f)
        {
            dazeShown=daze;
            watchView?.Ringing(daze);
        }
        // Guests hear about it twenty times a second, so it counts down by itself in between.
        else dazeShown=dazeShown-daze>.3f?daze:Mathf.Max(0,dazeShown-Time.unscaledDeltaTime);
        float smoke=watchView==null?0:watchView.SmokeCover;
        if(smoke>.01f) overlay.Panel(0,0,w,h,new Color(.66f,.665f,.68f,smoke*.94f));
        if(dazeShown>0) overlay.Panel(0,0,w,h,new Color(.97f,.97f,.93f,Mathf.SmoothStep(0,1,dazeShown/1.6f)));
    }
}
