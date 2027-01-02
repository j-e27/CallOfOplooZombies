using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class NightWatch
{
    [Serializable]
    internal sealed class SoloRun
    {
        public int format;
        public MatchCopy match;
        public Difficulty level;
        public float seconds,pitch,spawn,offerTime,pressTime,recovery,drink;
        public int farmerRound,remainingFarmers,waveSize,sparrowCount,sparrowTotal,revivePurchases,total;
        public int rolls,uses,roundDrops,increment,offer,press;
        public bool pistol,first,farmerWave,pressWas,dropReady;
        public Mod before,after;
        public Site box;
        public Vector3 gate,grave;
        public GunCopy main,second,third;
        public bool[] perks;
        public int extra,max,charges;
        public bool meal;
        public List<Pickup> items;
        public List<Entry> entrances=new();
        [Serializable] public struct Entry {public int index;public float time,rise;public bool breach;}

        public bool Valid()
        {
            if(format!=1 || match==null || match.round<1 || match.phase is not (Phase.Wave or Phase.Break) ||
                level is not (Difficulty.Easier or Difficulty.Normal) || match.seats?.Count!=1 ||
                match.enemies==null || entrances?.Count!=match.enemies.Count || items==null) return false;
            var a=match.seats[0];
            bool Gun(GunCopy g)=>g!=null && g.gun>=-1 && g.gun<Catalogue.Length;
            return a!=null && a.hp>0 && a.at.sqrMagnitude<1000000 && Gun(a.held) && a.held.gun>=0 &&
                Gun(a.second) && Gun(a.third) && Gun(a.before) && a.weapons?.Length==Catalogue.Length &&
                a.weaponHeads?.Length==Catalogue.Length && a.perks?.Length==Brands.Length &&
                match.boards?.Length==2 && match.fitted?.Length==Windows.Length && match.teams!=null &&
                offer>=-1 && offer<Catalogue.Length && press>=-1 && press<Catalogue.Length &&
                Gun(main) && Gun(second) && Gun(third) && (recovery<=0 || perks?.Length==Brands.Length);
        }
    }

    internal SoloRun CaptureSolo(Vector3 position,float yaw,float pitch,float seconds)
    {
        var seat=new OplooParty.Member{id=1,survivor=this,position=RespawnPending?lastPlayer:position,yaw=yaw};
        var c=new SoloRun{
            format=1,match=CopyMatch("solo",solo:seat),level=Level,seconds=seconds,pitch=pitch,spawn=spawnTime,
            farmerRound=NextFarmerRound,remainingFarmers=partyLeft,farmerWave=partyOut,gate=partyGate,
            waveSize=waveSize,sparrowCount=SparrowCount,sparrowTotal=sparrowTotal,revivePurchases=RevivePurchases,
            total=Total,pistol=pistolOnly,first=firstBox,rolls=rolls,uses=boxUse,roundDrops=roundDrops,
            increment=dropIncrement,dropReady=dropReady,items=pickups,drink=drinkLeft,
            offer=Array.IndexOf(Catalogue,Offer),offerTime=OfferTime,box=Box,
            press=Array.IndexOf(Catalogue,InPress),pressTime=PressTime,pressWas=PressWas,before=PressBefore,after=PressAfter,
            recovery=RecoveryTime,grave=Grave,main=new(savedMain),second=new(savedSecond),third=new(savedThird),
            extra=savedExtra,max=savedMax,perks=savedPerks,meal=savedMeal,charges=savedRevive
        };
        foreach(var w in active)
            if(w.nestOwner==null) c.entrances.Add(new SoloRun.Entry{index=w.entry,time=w.entryTime,rise=w.rise,breach=w.breaching});
        return c;
    }

    internal void RestoreSolo(SoloRun c)
    {
        ResumeMatch(c.match,new OplooParty.Member{id=1,survivor=this});
        for(int i=0;i<active.Count;i++)
        {
            var w=active[i];var e=c.entrances[i];
            w.entry=e.index;w.entryTime=e.time;w.rise=e.rise;w.breaching=e.breach;
        }
        NextFarmerRound=c.farmerRound;partyLeft=c.remainingFarmers;pending-=partyLeft;partyOut=c.farmerWave;
        partyGate=partyAt=c.gate;waveSize=c.waveSize;spawnTime=c.spawn;
        SparrowCount=c.sparrowCount;sparrowTotal=c.sparrowTotal;
        RevivePurchases=c.revivePurchases;Total=c.total;pistolOnly=c.pistol;
        rolls=c.rolls;firstBox=c.first;boxUse=c.uses;roundDrops=c.roundDrops;dropIncrement=c.increment;dropReady=c.dropReady;
        pickups.Clear();pickups.AddRange(c.items);
        Offer=c.offer<0?null:Catalogue[c.offer];OfferTime=c.offerTime;Box=c.box;
        InPress=c.press<0?null:Catalogue[c.press];PressTime=c.pressTime;PressWas=c.pressWas;PressBefore=c.before;PressAfter=c.after;
        RecoveryTime=c.recovery;Grave=c.grave;
        savedMain=c.main.Get();savedSecond=c.second.Get();savedThird=c.third.Get();
        savedExtra=c.extra;savedMax=c.max;savedPerks=c.perks;savedMeal=c.meal;savedRevive=c.charges;
        drinkLeft=c.drink;
        if(drinkLeft>0) LowerWeapon(drinkLeft);
        if(Ammo==0 && Reserve>0 && !HandsEmpty && !Drinking) BeginReload();
    }
}

public partial class VillageWalk
{
    NightWatch.SoloRun checkpoint,resuming;
    int savedBreak=-1;
    static string SoloPath=>OplooSave.SavePath+".survival";
    bool StandardSolo=>!party.playing && !CustomMatch && watch!=null && !watch.InSquad && !watch.Versus;
    bool SavingSolo=>mode==Mode.Survive && StandardSolo && !watch.Finished && !runRecorded;

    void ReadSolo()
    {
        checkpoint=null;
        if(!File.Exists(SoloPath)) return;
        try
        {
            var c=JsonUtility.FromJson<NightWatch.SoloRun>(File.ReadAllText(SoloPath));
            if(c!=null && c.Valid()) checkpoint=c;
            else notice="Saved run is incompatible";
        }
        catch(Exception e){Debug.LogWarning(e.Message);notice="Could not read the saved run";}
    }

    bool SaveSolo()
    {
        if(!SavingSolo) return false;
        try
        {
            string path=SoloPath,temp=path+".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var json=JsonUtility.ToJson(watch.CaptureSolo(transform.position,yaw,pitch,runSeconds));
            if(!JsonUtility.FromJson<NightWatch.SoloRun>(json).Valid()) throw new InvalidDataException("Invalid Survival checkpoint");
            File.WriteAllText(temp,json);
            if(File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
            return true;
        }
        catch(Exception e){Debug.LogWarning(e.Message);notice="Could not save your run";return false;}
    }

    bool ForgetSolo()
    {
        try {File.Delete(SoloPath);checkpoint=null;return true;}
        catch(Exception e){Debug.LogWarning(e.Message);notice="Could not remove the saved run";return false;}
    }
    void OnApplicationQuit()
    {
        if(!OplooSave.Scripted && SavingSolo) SaveSolo();
    }
}
