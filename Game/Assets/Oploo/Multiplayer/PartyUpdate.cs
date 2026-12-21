using System;
using System.IO;
using UnityEngine;

public partial class VillageWalk
{
    const string ResumeKey="Oploo.UpdateRoom";
    void VersionPanel(float x,float y)
    {
        bool behind=party.required!=null && party.required>party.build;
        string title=party.versionUnknown?"VERSION UNCONFIRMED":behind?"UPDATE REQUIRED":"HOST UPDATE REQUIRED";
        Caption(x+18,y,914,56,title,38,Gold);
        Fill(x,y+72,932,1,Mist);
        Caption(x,y+102,925,52,party.versionUnknown?"The host did not answer the version check.":"You and the host need the same game version.",24,Mist);
        Caption(x,y+186,450,42,"YOUR VERSION",17,Mist);
        Caption(x+478,y+186,440,42,"HOST VERSION",17,Mist);
        Caption(x,y+228,450,58,"v"+party.build,34,Gold);
        Caption(x+478,y+228,440,58,party.required==null?"Unknown":"v"+party.required,34,Gold);
        Caption(x,y+326,925,50,party.versionUnknown?"Check the connection and ask the host to update their game.":
            behind?"The game will close, update and reopen with your room code.":"Ask the host to update their game and create a new room.",20,Mist);
        if(behind) Caption(x,y+382,925,42,"The host should wait for you before starting the match.",17,Mist);
        if(party.busy){Caption(x,y+494,900,46,"Leaving room...",18,Mist);return;}
        Caption(x,y+454,925,45,party.status.StartsWith("Update:")?party.status:"",17,Ember);
        Choice(Item.Back,x,y+545,210,55,"Back",19,Gold);
        if(behind) Choice(Item.UpdateGame,x+478,y+548,444,55,"UPDATE NOW",21,Gold,true);
    }
    void StartRoomUpdate()
    {
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        string launcher=Path.Combine(folder,"Oploo Launcher.exe");
        if(Application.isEditor || !File.Exists(launcher))
        {
            party.status="Update: Install the latest Windows release to use the launcher.";
            return;
        }
        try
        {
            // Keep the private invite off the command line and out of the installer log.
            PlayerPrefs.SetString(ResumeKey,DateTimeOffset.UtcNow.ToUnixTimeSeconds()+"|"+
                (party.attemptedOnline?"online":"lan")+"|"+party.attemptedCode);
            PlayerPrefs.Save();
            var info=new System.Diagnostics.ProcessStartInfo(launcher,"--room-update "+party.required)
                {UseShellExecute=false,WorkingDirectory=folder};
            using var child=System.Diagnostics.Process.Start(info);
            if(child==null) throw new InvalidOperationException();
            Application.Quit();
        }
        catch(Exception)
        {
            PlayerPrefs.DeleteKey(ResumeKey);PlayerPrefs.Save();
            party.status="Update: Could not start the launcher. Please reopen it manually.";
        }
    }
    internal static bool ReadRoom(string data,long now,out bool internet,out string code)
    {
        var fields=data.Split('|');internet=false;code="";
        if(fields.Length!=3 || !long.TryParse(fields[0],out long time) || time>now || time<now-900 ||
            (fields[1]!="online" && fields[1]!="lan") || fields[2].Length==0 || fields[2].Length>40) return false;
        foreach(char c in fields[2]) if(!char.IsLetterOrDigit(c) && c!='.' && c!='-') return false;
        internet=fields[1]=="online";code=fields[2];
        return true;
    }
    void RestoreRoom()
    {
        if(!PlayerPrefs.HasKey(ResumeKey)) return;
        string saved=PlayerPrefs.GetString(ResumeKey);
        PlayerPrefs.DeleteKey(ResumeKey);PlayerPrefs.Save();
        if(!ReadRoom(saved,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),out bool internet,out string code)) return;
        joinCode=code;online=internet;page=Page.Party;
        party.status="Room code restored. Select Join With Code when ready.";
    }
}
