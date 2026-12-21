using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Text;
using System.Security.Cryptography;

internal sealed class Update
{
    internal Version Version;
    internal string Location;
    internal long Size;
    string digest;
    internal static string Normalize(string source)
    {
        source = source.Trim().Trim('"');
        Uri uri;
        if (!Uri.TryCreate(source, UriKind.Absolute, out uri) ||
            (!uri.IsFile && (uri.Scheme != "https" || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "")))
            throw new InvalidDataException("Choose a folder, a latest.oploo file or an HTTPS address.");
        if (uri.IsFile)
        {
            string path = uri.LocalPath;
            return Path.GetFileName(path).Equals("latest.oploo", StringComparison.OrdinalIgnoreCase)
                ? path : Path.Combine(path, "latest.oploo");
        }
        return uri.AbsolutePath.EndsWith("/latest.oploo") ? uri.AbsoluteUri : uri.AbsoluteUri.TrimEnd('/') + "/latest.oploo";
    }
    static void Copy(string location, Stream output, long limit, Action<int> progress)
    {
        var uri = new Uri(location);
        WebResponse response = null;
        try
        {
            if (!uri.IsFile)
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "OplooLauncher/1";
                request.Timeout = 15000;
                request.ReadWriteTimeout = 30000;
                response = request.GetResponse();
                if (response.ResponseUri.Scheme != "https") throw new InvalidDataException("HTTPS is required.");
            }
            using (Stream input = response == null ? File.OpenRead(location) : response.GetResponseStream())
            {
                byte[] buffer = new byte[131072];
                int n, last = -1;
                long total = 0;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += n;
                    if (total > limit) throw new InvalidDataException("Unexpected file size.");
                    output.Write(buffer, 0, n);
                    int percent = (int)(100L * total / limit);
                    if (progress != null && percent != last) progress(last = percent);
                }
            }
        }
        finally { if (response != null) response.Dispose(); }
    }
    internal static Update Check(string source)
    {
        source = Normalize(source);
        string[] fields;
        using (var buffer = new MemoryStream())
        {
            Copy(source, buffer, 8192, null);
            fields = Encoding.ASCII.GetString(buffer.ToArray()).Trim().Split('|');
        }
        if (fields.Length != 4) throw new InvalidDataException("Invalid update manifest.");
        byte[] data = Encoding.ASCII.GetBytes(String.Join("|", fields, 0, 3));
        using (var rsa = new RSACryptoServiceProvider())
        {
            rsa.PersistKeyInCsp = false;
            rsa.FromXmlString(Release.PublicKey);
            if (!rsa.VerifyData(data, "SHA256", Convert.FromBase64String(fields[3])))
                throw new InvalidDataException("Update signature rejected.");
        }
        var update = new Update { Version = new Version(fields[0]), Size = long.Parse(fields[1]), digest = fields[2] };
        if (update.Size <= 0 || update.Size > 8589934592L) throw new InvalidDataException("Invalid package size.");
        string name = "Oploo-Setup-" + update.Version + ".exe";
        update.Location = new Uri(source).IsFile ? Path.Combine(Path.GetDirectoryName(source), name)
            : new Uri(new Uri(source), name).AbsoluteUri;
        return update;
    }
    static string Cache
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CallOfOplooZombies", "Updates"); }
    }
    internal static void ClearInstalled(Version installed)
    {
        try
        {
            if(!Directory.Exists(Cache))return;
            foreach(string path in Directory.GetFiles(Cache,"Setup-*.exe"))
            {
                string[] fields=Path.GetFileNameWithoutExtension(path).Split('-');
                Version version; Guid id;
                if(fields.Length==3 && Guid.TryParseExact(fields[2],"N",out id) &&
                    Version.TryParse(fields[1],out version) && version<=installed)
                    try { File.Delete(path); } catch(IOException) {}
            }
        }
        catch(UnauthorizedAccessException) {}
        catch(IOException) {}
    }
    internal string Download(Action<int> progress, string folder = null)
    {
        string cache = folder ?? Cache;
        Directory.CreateDirectory(cache);
        string name = folder == null ? "Setup-" + Version + "-" + Guid.NewGuid().ToString("N") : "Oploo-Setup-" + Version;
        string path = Path.Combine(cache, name + ".exe");
        for (int i = 1; File.Exists(path) || Directory.Exists(path); i++)
            path = Path.Combine(cache, name + " (" + i + ").exe");
        bool created = false;
        try
        {
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                created = true;
                Copy(Location, file, Size, progress);
                file.Position = 0;
                using (var sha = SHA256.Create())
                    if (file.Length != Size || BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != digest)
                        throw new InvalidDataException("The update is incomplete or damaged.");
            }
            return path;
        }
        catch { if (created) File.Delete(path); throw; }
    }
}

internal sealed class Launcher : Form
{
    const string Key = @"HKEY_CURRENT_USER\Software\CallOfOplooZombies";
    static readonly Version Installed = new Version(Release.Number);
    static readonly Color Gold = Color.FromArgb(245,182,89);
    readonly Label status;
    readonly Button play, check, sourceButton, settings, update;
    bool settingsOpen;
    string source = Registry.GetValue(Key, "UpdateSource", Release.Source) as string ?? Release.Source;
    Update pending;
    volatile bool cancelDownload;
    bool downloading;
    Label Line(string value,int y,int size,Color colour)
    {
        var label = new Label {Text=value, Left=32, Top=y, Width=566, Height=62, ForeColor=colour,
            Font=new Font("Segoe UI",size,FontStyle.Bold),UseMnemonic=false};
        Controls.Add(label);return label;
    }
    Button ActionButton(string text,int x,int width,Color background)
    {
        var b = new Button {Text=text,Left=x,Top=238,Width=width,Height=50,FlatStyle=FlatStyle.Flat,
            BackColor=background, ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold)};
        b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
    }
    Launcher(Version requested)
    {
        Text="Call of Oploo Zombies"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(630,312);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(23,26,30);
        Line("OPLOO    /    SURVIVAL",24,11,Gold).Width=390;
        var version=Line("v"+Installed,24,11,Gold);
        version.Left=428;version.Width=126;version.Height=30;
        version.TextAlign=ContentAlignment.TopRight;version.BringToFront();
        Line("CALL OF OPLOO",56,26,Color.White);
        Line("ZOMBIES",110,26,Color.FromArgb(237,78,59));
        status=Line("Ready to play. Choose a source to enable update checks.",180,10,Color.Gainsboro);
        status.Height=44;
        play=ActionButton("PLAY",32,566,Color.FromArgb(175,46,34));
        check=ActionButton("Check for updates",32,276,Color.FromArgb(58,66,74));
        sourceButton=ActionButton("Change source location",318,280,Color.FromArgb(58,66,74));
        // Update tools live behind the gear so the main window is just PLAY.
        update=ActionButton("UPDATE",318,238,Color.FromArgb(58,66,74));
        update.Width=280;update.ForeColor=Gold;update.Visible=false;
        update.Click+=delegate {if(pending!=null) Install();};
        settings=ActionButton("⚙",566,22,BackColor);
        settings.Width=32;settings.Height=32;settings.TabStop=false;
        settings.ForeColor=Color.Gainsboro;settings.Font=new Font("Segoe UI Symbol",13,FontStyle.Regular);
        settings.FlatAppearance.MouseOverBackColor=Color.FromArgb(40,44,50);
        settings.Click+=delegate
        {
            settingsOpen=!settingsOpen;
            play.Visible=!settingsOpen;check.Visible=sourceButton.Visible=settingsOpen;
            update.Visible=!settingsOpen && pending!=null;
            settings.ForeColor=settingsOpen?Gold:Color.Gainsboro;
            if(settingsOpen) status.Text=source==""?"Automatic update checks are off.":"Update source: "+source;
        };
        new ToolTip().SetToolTip(settings,"Settings");
        check.Visible=sourceButton.Visible=false;
        play.Click+=delegate
        {
            try
            {
                string folder=AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(new ProcessStartInfo(Path.Combine(folder,Text+".exe")){WorkingDirectory=folder});
                Close();
            }
            catch(Exception e){status.Text=e.Message;}
        };
        check.Click+=delegate {if(pending!=null) Install();else if(source=="") Choose();else RefreshUpdate();};
        sourceButton.Click+=delegate {Choose();};
        Shown+=delegate
        {
            if(requested!=null)
            {
                if(source=="") source=Release.Source;
                if(source=="") status.Text="Choose an update source to continue.";
                else RefreshUpdate(requested);
            }
            else if(source!="") RefreshUpdate();
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(downloading) cancelDownload=true;};
    }
    void Choose()
    {
        using (var dialog=new Form {Text="Change source location",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(540,154),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false})
        {
            var box=new TextBox {Left=18,Top=52,Width=500,Text=source};
            var save=new Button {Left=391,Top=96,Width=128,Height=35,Text="Save",DialogResult=DialogResult.OK};
            var browse=new Button {Left=18,Top=96,Width=115,Height=35,Text="Browse..."};
            browse.Click+=delegate
            {
                using(var file=new OpenFileDialog{Filter="Signed release|latest.oploo"})
                    if(file.ShowDialog(dialog)==DialogResult.OK) box.Text=file.FileName;
            };
            dialog.Controls.Add(new Label {Left=16,Top=17,Width=510,Height=32,Text="HTTPS address or shared folder. Clear this field to disable automatic checks."});
            dialog.Controls.AddRange(new Control[]{box,save,browse});dialog.AcceptButton=save;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try
            {
                source=box.Text.Trim()==""?"":global::Update.Normalize(box.Text);
                Registry.SetValue(Key,"UpdateSource",source);
                pending=null;check.Text="Check for updates";
                if(source!="") RefreshUpdate();else status.Text="Automatic checks are off. Ready to play.";
            }
            catch(Exception e){status.Text=e.Message;}
        }
    }
    async void RefreshUpdate(Version requested=null)
    {
        check.Enabled=sourceButton.Enabled=false;
        if(requested!=null) play.Enabled=false;
        status.Text="Checking for updates...";
        try
        {
            var update=await Task.Run(()=>global::Update.Check(source));
            if(IsDisposed || cancelDownload)return;
            if(requested!=null && update.Version==requested && update.Version>Installed)
            {
                pending=update;
                check.Text="Install "+update.Version;
                await InstallUpdate(true);
                return;
            }
            if(requested!=null && update.Version<requested)
            {
                status.Text="The host requires v"+requested+". This update source only offers v"+update.Version+".";
                return;
            }
            if(update.Version>Installed)
            {
                pending=update;
                check.Text="Install "+update.Version;
                this.update.Text="UPDATE TO v"+update.Version;
                this.update.Visible=!settingsOpen;play.Width=300;
                status.Text=String.Format("Version {0} available   /   {1:N0} MB. Close the game before installing.",update.Version,update.Size/1000000.0);
            }
            else
            {
                pending=null;this.update.Visible=false;play.Width=566;check.Text="Check for updates";
                status.Text="You have the latest version.";
            }
            if(requested!=null && update.Version>requested)
                status.Text="The latest release is v"+update.Version+". Ask the host to update too.";
        }
        catch(Exception e){status.Text="Update check failed. You can still play.\n"+e.Message;}
        finally {if(!IsDisposed) play.Enabled=check.Enabled=sourceButton.Enabled=true;}
    }
    async void Install(){await InstallUpdate(false);}
    async Task InstallUpdate(bool resume)
    {
        if(resume)
        {
            status.Text="Waiting for the game to close...";
            for(int i=0;i<100 && Process.GetProcessesByName(Text).Length!=0;i++)
                await Task.Delay(150);
            if(IsDisposed || cancelDownload)return;
        }
        if(Process.GetProcessesByName(Text).Length!=0){status.Text="Close the game first.";return;}
        try
        {
            string folder;
            if(resume)
            {
                folder=Registry.GetValue(Key,"DownloadFolder",null) as string;
                if(String.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) folder=null;
            }
            else using(var picker=new FolderBrowserDialog())
            {
                picker.Description="Choose where to download the update installer. Setup will ask separately where to install the game.";
                picker.SelectedPath=Registry.GetValue(Key,"DownloadFolder",null) as string ??
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                folder=picker.SelectedPath;
                Registry.SetValue(Key,"DownloadFolder",folder);
            }
            downloading=true;play.Enabled=check.Enabled=sourceButton.Enabled=false;
            IProgress<int> progress=new Progress<int>(p=>status.Text="Downloading and verifying   /   "+p+"%");
            string path=await Task.Run(()=>pending.Download(p=>{if(cancelDownload)throw new OperationCanceledException();progress.Report(p);},folder));
            if(cancelDownload){File.Delete(path);return;}
            // Only a locally verified release can reach this point. Room data stays in Unity.
            string flags="/SP-";
            if(resume)
            {
                string installDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
                flags+=" /SILENT /NORESTART /OPLOORESUME=1 /DIR=\""+installDir+"\"";
            }
            Process.Start(new ProcessStartInfo(path,flags){UseShellExecute=false});
            downloading=false;Close();
        }
        catch(Exception e){status.Text="Update failed. Your game is unchanged.\n"+e.Message;}
        finally {downloading=false;play.Enabled=check.Enabled=sourceButton.Enabled=true;}
    }
    [STAThread] static int Main(string[] args)
    {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        if((args.Length==2 || args.Length==3) && args[0]=="--verify")
        {
            try {var u=global::Update.Check(args[1]); File.Delete(u.Download(null,args.Length==3?args[2]:null));return u.Version>Installed?10:0;}
            catch{return 1;}
        }
        global::Update.ClearInstalled(Installed);
        Version requested=null;
        if(args.Length==2 && args[0]=="--room-update") Version.TryParse(args[1],out requested);
        Application.EnableVisualStyles();Application.Run(new Launcher(requested));return 0;
    }
}
