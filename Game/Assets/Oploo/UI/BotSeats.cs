using UnityEngine;

// The bots in the room. Only the host adds them, and only before the match starts.
public partial class VillageWalk
{
    bool ArrangesBots=>party.host && !party.playing && !party.busy;
    static string Latency(OplooParty.Member p)=>p.Bot?"Bot":p.id==0?"Host":p.ping==0?"...":p.ping+" ms";

    bool BotAction(Item item,int index)
    {
        if(item==Item.AddBot){party.AddBot();return true;}
        if(item is not (Item.DropBot or Item.BotSkill or Item.BotTeam)) return false;
        if(index<0 || index>=party.people.Count) return true;
        var p=party.people[index];
        if(item==Item.DropBot) party.RemoveBot(p);
        else if(item==Item.BotSkill) party.StepSkill(p);
        else party.SwitchBot(p);
        return true;
    }
    void OpenSeat(float x,float y,float w,float h,int place)
    {
        overlay.Board(x,y,w,h,Theme.Fade(Theme.Panel,.55f));
        Caption(x+14,y,w-(ArrangesBots?146:28),h,$"{8-place} open",18,Theme.Haze);
        if(ArrangesBots) Choice(Item.AddBot,x+w-132,y+20,118,h-40,"Add bot",false,false,place);
    }
    // The switches at the right end of a bot's place. Returns the width they take.
    float BotSeat(OplooParty.Member p,int place,float x,float y,float w,float h)
    {
        if(!p.Bot || !ArrangesBots) return 0;
        Choice(Item.BotSkill,x+w-154,y+20,90,h-40,NightWatch.BotSkillNames[(int)p.Skill],false,false,place);
        float bx=x+w-58,by=y+20,size=h-40;
        bool over=Hot(Item.DropBot,bx,by,size,size,place);
        if(over) Selected(bx,by,size,size);
        else overlay.Board(bx,by,size,size,Theme.Track);
        Caption(bx,by-1,size,size,"X",20,over?Theme.SignInk:Theme.Chalk,true);
        return 146;
    }
    // A click on the sign of its team sends a bot to the other side.
    bool BotSign(OplooParty.Member p,int place,float x,float y,float w,float h)
        =>p.Bot && ArrangesBots && Hot(Item.BotTeam,x,y,w,h,place);
    string SeatNote(OplooParty.Member p)=>p.Bot?ArrangesBots?"Bot":"Bot, "+NightWatch.BotSkillNames[(int)p.Skill].ToLowerInvariant():p.id==0?"Host":p.ready?"Ready":"Not ready yet";
}
