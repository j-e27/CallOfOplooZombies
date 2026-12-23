using System;
using System.IO;
using UnityEngine;

public partial class VillageWalk
{
    const string ResumeKey="Oploo.UpdateRoom";
    void VersionPanel(float x,float y,float pw)
    {
        bool behind=party.required!=null && party.required>party.build;
        overlay.Round(x,y,pw,340,12,Theme.Panel);
        Caption(x+32,y+22,pw-64,54,party.versionUnknown?"Couldn't check the host's version":behind?"Update to join this room":"The host needs to update",38,Theme.Chalk);
        Caption(x+32,y+80,pw-64,34,party.versionUnknown?"The host did not answer. Check your connection and ask the host to update their game.":
            behind?"The game closes, updates itself and opens again with your room code filled in.":"Ask the host to update their game and create a new room.",20,Theme.Haze);
        Fill(x+32,y+134,pw-64,1,Theme.Line);
        Caption(x+32,y+152,220,28,"Your version",18,Theme.Haze);
        Caption(x+32,y+180,220,50,party.build.ToString(),36,behind?Gold:Theme.Chalk);
        Caption(x+282,y+152,220,28,"Host's version",18,Theme.Haze);
        Caption(x+282,y+180,220,50,party.required==null?"Unknown":party.required.ToString(),36,!behind && party.required!=null?Gold:Theme.Chalk);
        if(party.busy){Caption(x+32,y+262,400,54,"Leaving room...",19,Theme.Haze);return;}
        if(behind) Choice(Item.UpdateGame,x+32,y+262,280,54,"Update now",true);
        if(party.status.StartsWith("Update:")) Caption(x+332,y+262,pw-364,54,party.status.Substring(7).Trim(),18,Theme.Danger);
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
        party.status="Room code restored. Select Join room when you are ready.";
    }
}
