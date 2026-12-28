using UnityEngine;

public partial class VillageWalk
{
    int careerTab,weaponPage;
    const int RowsPerPage=6;
    static int WeaponPages=>(NightWatch.Catalogue.Length+RowsPerPage-1)/RowsPerPage;

    void CareerPanel(float x,float y,float width)
    {
        var d=OplooSave.Current;
        d.Rotate(System.DateTime.UtcNow);
        overlay.Board(x,y,width,103,Theme.Panel);
        var accent=SaveData.Colours[Mathf.Min(3,(int)(d.Rank/5))];
        Fill(x+16,y+12,7,78,accent);
        overlay.Village(x+36,y+25,48,false);
        float start=x+NightOverlay.VillageWidth(48)+56;
        Caption(start,y+8,width*.48f,48,$"Level {d.Rank}   /   {d.Title}",29,accent);
        Caption(start,y+53,width*.5f,33,$"{d.XP:N0} XP    ·    {1000-d.XP%1000} to next level",19,Theme.Haze);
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
                int tier=SaveData.Tier(k);
                float top=y+114+i*45;
                overlay.Board(x,top,width,42,Theme.Panel);
                Caption(x+18,top,width*.42f,42,gun.Name,19,Theme.Chalk);
                Caption(x+width*.43f,top,160,42,$"Level {1+k/25}",19,Theme.Haze);
                Caption(x+width*.60f,top,150,42,$"{k:N0} kills",19,Gold);
                overlay.Right(right,top,42,SaveData.Finishes[tier],19,SaveData.Colours[tier]);
            }
            Choice(Item.WeaponPage,x,y+390,92,42,"Prev",index:-1);
            Choice(Item.WeaponPage,right-68,y+390,92,42,"Next",index:1);
            Caption(x+95,y+390,width-190,42,$"{weaponPage+1}/{WeaponPages}    Finish limit   /   Copper 25  ·  Cobalt 100  ·  Gold 250 kills per gun",17,Theme.Haze,true);
            for(int i=0;i<4;i++) Choice(Item.Paint,x+i*width/4,y+442,width/4-5,43,SaveData.Finishes[i],i==d.paint,index:i);
            return;
        }
        float cell=(width-12)/2;
        void Goal(int n,string label,string detail,long value,long goal)
        {
            float left=x+n%2*(cell+12),top=y+113+n/2*75;
            bool met=value>=goal;
            overlay.Board(left,top,cell,69,Theme.Panel);
            Caption(left+16,top+3,cell-140,31,label,20,met?Gold:Theme.Chalk);
            overlay.Right(left+cell-15,top+3,31,met?"Earned":$"{value}/{goal}",17,met?Theme.Good:Theme.Haze);
            Caption(left+16,top+32,cell-28,28,detail,16,Theme.Haze);
            Fill(left,top+66,cell*Mathf.Clamp01((float)value/goal),3,met?Gold:Theme.Sign);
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
            overlay.Board(left,top,cell,175,Theme.Panel);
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
