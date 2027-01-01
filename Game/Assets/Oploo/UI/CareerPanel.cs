using UnityEngine;

public partial class VillageWalk
{
    int careerTab,weaponPage;
    const int RowsPerPage=6;
    static int WeaponPages=>(NightWatch.Catalogue.Length+RowsPerPage-1)/RowsPerPage;

    int camoPage,camoGun;
    static readonly string[] Collections={"Zombies","Headshots","Best run","Dedication","Multiplayer"};
    void CamoPanel(float x,float y,float width,SaveData d)
    {
        var progress=d.progress[camoGun];
        int total=0;
        foreach(var camo in SaveData.Camos) if(camo.Unlocked(progress)) total++;
        string active=d.FinishName(camoGun);
        overlay.Board(x,y,width,58,Theme.Coal);
        Choice(Item.Career,x+7,y+6,150,46,"Change gun",index:2);
        Caption(x+174,y,width-370,58,$"{NightWatch.Catalogue[camoGun].Name}   /   {active}",22,Gold);
        overlay.Right(x+width-18,y,58,$"{total} / {SaveData.Camos.Length} unlocked",20,Theme.Chalk);
        Fill(x,y+55,width*total/SaveData.Camos.Length,3,Gold);
        float tabWidth=(width+8)/Collections.Length;
        for(int i=0;i<Collections.Length;i++)
            Choice(Item.CamoPage,x+i*tabWidth,y+68,tabWidth-8,43,Collections[i],i==camoPage,index:i);

        float cell=(width-24)/3;
        for(int i=0;i<6;i++)
        {
            int id=camoPage*6+i;
            var camo=SaveData.Camos[id];
            long count=System.Math.Min(camo.Target,camo.Count(progress));
            bool ready=count>=camo.Target,equipped=progress.paint==id+4;
            float left=x+i%3*(cell+12),top=y+123+i/3*167;
            bool hover=ready && Hot(Item.Paint,left,top,cell,155,id+4);
            var accent=equipped?Gold:ready?Theme.Good:Theme.Red;
            if(hover || equipped) Fill(left-3,top-3,cell+6,161,hover?Theme.Chalk:Gold);
            overlay.Board(left,top,cell,155,hover?Theme.Slate:Theme.Coal);
            overlay.Photo(camo.Pattern,left+5,top+5,cell-10,74);
            Caption(left+13,top+80,cell-115,38,camo.Name,22,Theme.Chalk);
            overlay.Right(left+cell-13,top+81,36,equipped?"Equipped":ready?"Equip":"Locked",17,ready?accent:Theme.Haze);
            Caption(left+13,top+115,cell-26,32,$"{count:N0} / {camo.Target:N0}   {camo.Goal}",17,Theme.Haze);
            Fill(left,top+151,cell,4,Theme.Line);
            Fill(left,top+151,cell*count/camo.Target,4,accent);
        }
        float part=(width+8)/4;
        for(int i=0;i<4;i++)
        {
            float left=x+i*part;
            if(d.CanEquip(camoGun,i)) Choice(Item.Paint,left,y+461,part-8,43,SaveData.Finishes[i],progress.paint==i,index:i);
            else Unavailable(left,y+461,part-8,43,SaveData.Finishes[i]+"   /   "+(i==1?100:i==2?500:1000)+" kills");
        }
    }

    void CareerPanel(float x,float y,float width)
    {
        var d=OplooSave.Current;
        if(careerTab==4){CamoPanel(x,y,width,d);return;}
        d.Rotate(System.DateTime.UtcNow);
        overlay.Board(x,y,width,103,Theme.Coal);
        var accent=SaveData.Colours[Mathf.Min(3,(int)(d.Rank/5))];
        Fill(x+16,y+12,7,78,accent);
        overlay.Village(x+36,y+25,48,false);
        float start=x+NightOverlay.VillageWidth(48)+56;
        Caption(start,y+8,width*.48f,48,$"Level {d.Rank}   /   {d.Title}",29,accent);
        Caption(start,y+53,width*.5f,33,$"{d.XP:N0} XP    /    {1000-d.XP%1000} to next level",19,Theme.Haze);
        float right=x+width-24;
        overlay.Right(right,y+18,36,$"{d.Kills:N0} kills   /   {d.coopRevives:N0} revives",21,Gold);
        Fill(right-width*.28f,y+65,width*.28f,9,Theme.Line);
        Fill(right-width*.28f,y+65,width*.28f*(d.XP%1000)/1000f,9,accent);
        if(careerTab==2)
        {
            for(int i=0;i<RowsPerPage;i++)
            {
                int n=weaponPage*RowsPerPage+i;
                if(n>=NightWatch.Catalogue.Length) break;
                var gun=NightWatch.Catalogue[n];
                long k=d.WeaponKills(n);
                int finish=d.FinishFor(n);
                float top=y+114+i*45;
                bool over=!gun.Wonder && Hot(Item.CamoGun,x,top,width,42,n);
                overlay.Board(x,top,width,42,over?Theme.Red:Theme.Coal);
                if(n==camoGun) Fill(x,top,5,42,Gold);
                Caption(x+18,top,width*.42f,42,gun.Name,19,Theme.Chalk);
                Caption(x+width*.43f,top,160,42,$"Level {1+k/25}",19,Theme.Haze);
                Caption(x+width*.60f,top,150,42,$"{k:N0} kills",19,Gold);
                overlay.Right(right,top,42,gun.Wonder?"Special":d.FinishName(n)+"   \u00bb",19,finish<4?SaveData.Colours[finish]:Gold);
            }
            Choice(Item.WeaponPage,x,y+390,92,42,"Prev",index:-1);
            Choice(Item.WeaponPage,right-68,y+390,92,42,"Next",index:1);
            Caption(x+95,y+390,width-190,42,$"{weaponPage+1} / {WeaponPages}    Select a weapon to view its camos",19,Theme.Chalk,true);
            Caption(x,y+445,width,40,"Each gun earns its own patterns. Custom matches give no progress.",18,Theme.Haze,true);
            return;
        }
        float cell=(width-12)/2;
        void Goal(int n,string label,string detail,long value,long goal)
        {
            float left=x+n%2*(cell+12),top=y+113+n/2*75;
            bool met=value>=goal;
            overlay.Board(left,top,cell,69,Theme.Coal);
            Caption(left+16,top+3,cell-140,31,label,20,met?Gold:Theme.Chalk);
            overlay.Right(left+cell-15,top+3,31,met?"Earned":$"{value}/{goal}",17,met?Theme.Good:Theme.Haze);
            Caption(left+16,top+32,cell-28,28,detail,16,Theme.Haze);
            Fill(left,top+66,cell*Mathf.Clamp01((float)value/goal),3,met?Gold:Theme.Red);
        }
        if(careerTab==1)
        {
            Goal(0,"Daily   +250 XP","50 kills today (UTC)",d.daily,50);
            Goal(1,"Weekly   +750 XP","100 headshots since Monday (UTC)",d.weekly,100);
            Goal(2,"The Mayor of Oploo","Survive 30 rounds solo",Mathf.Max(0,d.highestRound-1),30);
            Goal(3,"Pigeon Problem","Take down 250 mussen",d.birds,250);
            Goal(4,"Village Doctor","Revive 25 teammates",d.coopRevives,25);
            Goal(5,"One Man Army","Finish round 20 solo",Mathf.Max(0,d.highestRound-1),20);
            Goal(6,"Tontje's Nightmare","Beat Tontje without taking damage",d.perfectGiant,1);
            Goal(7,"Sunday Service","Stay inside church for 5 full solo rounds",d.churchBest,5);
            Goal(8,"Public Transport","50 bus kills",d.busKills,50);
            Goal(9,"Old School","Reach solo round 15 with the starter pistol",d.pistolBest,15);
            return;
        }
        for(int i=0;i<4;i++)
        {
            float left=x+i%2*(cell+12),top=y+115+i/2*185;
            overlay.Board(left,top,cell,175,Theme.Coal);
            Caption(left+18,top+8,cell-36,35,i==0?"Zombies   /   best round":NightWatch.ContestNames[i]+"   /   most kills",22,Gold);
            for(int j=0;j<4;j++)
            {
                string name=i==0?(j<2?"Solo":"Co-op")+(j%2==0?"   Normal":"   Easier"):NightWatch.ArenaOf((NightWatch.Battleground)(j+1)).Name;
                Caption(left+18,top+44+j*30,cell-70,28,name,18,Theme.Chalk);
                overlay.Right(left+cell-16,top+44+j*30,28,d.records[i*4+j].ToString("N0"),18,Gold);
            }
        }
    }
}
