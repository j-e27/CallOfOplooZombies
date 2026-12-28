using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
    internal static string Downloads
    {
        get { return Path.Combine(Path.GetTempPath(), "OplooUpdate"); }
    }
    // Setup files are never reused, so everything left here is an old installer or an
    // unfinished download. Windows refuses to delete one that is still downloading or running.
    internal static void ClearDownloads()
    {
        try
        {
            if(!Directory.Exists(Downloads))return;
            foreach(string path in Directory.GetFiles(Downloads,"Oploo-Setup-*.exe"))
                try { File.Delete(path); }
                catch(UnauthorizedAccessException) {}
                catch(IOException) {}
        }
        catch(UnauthorizedAccessException) {}
        catch(IOException) {}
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

// The launcher shares the game's look: blue Oploo place-name signs over the church at
// night. Sizes are in design units, so the window stays sharp at any display scaling.
internal static class Look
{
    internal static readonly Color Night=Color.FromArgb(6,8,12), Chalk=Color.FromArgb(242,242,235),
        Haze=Color.FromArgb(176,187,201), Sign=Color.FromArgb(19,68,158), SignInk=Color.FromArgb(13,43,107),
        Lamp=Color.FromArgb(255,187,79), Red=Color.FromArgb(242,51,33), Quiet=Color.FromArgb(48,53,62);
    internal static float Unit=1;
    internal static readonly Image Backdrop=LoadImage("backdrop.jpg"), Village=LoadImage("village.png");
    static readonly PrivateFontCollection fonts=new PrivateFontCollection();
    static readonly FontFamily head=LoadFont("head.ttf"), body=LoadFont("body.ttf"), lettering=LoadFont("sign.ttf");
    internal static int Px(float units){return (int)Math.Round(units*Unit);}
    internal static Font Head(float size){return Make(head,size);}
    internal static Font Body(float size){return Make(body,size);}
    static Font Make(FontFamily family,float size)
    {
        if(family==null) return new Font("Segoe UI",size*Unit*.9f,FontStyle.Bold,GraphicsUnit.Pixel);
        return new Font(family,size*Unit,family.IsStyleAvailable(FontStyle.Regular)?FontStyle.Regular:FontStyle.Bold,GraphicsUnit.Pixel);
    }
    // Artwork is optional: a launcher compiled without it still works on plain colours.
    static Stream Open(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    static Image LoadImage(string name)
    {
        Stream data=Open(name);
        return data==null?null:Image.FromStream(data);
    }
    static FontFamily LoadFont(string name)
    {
        using(Stream data=Open(name))
        {
            if(data==null) return null;
            var bytes=new byte[data.Length];
            for(int n=0,read;n<bytes.Length && (read=data.Read(bytes,n,bytes.Length-n))>0;n+=read){}
            // GDI+ reads from this memory for as long as the font is used, so it is never freed.
            IntPtr memory=Marshal.AllocCoTaskMem(bytes.Length);
            Marshal.Copy(bytes,0,memory,bytes.Length);
            int before=fonts.Families.Length;
            fonts.AddMemoryFont(memory,bytes.Length);
            string family=name=="head.ttf"?"Barlow Condensed":name=="body.ttf"?"Barlow SemiBold":"Oploo Sign";
            foreach(FontFamily f in fonts.Families) if(f.Name==family) return f;
            return fonts.Families.Length>before?fonts.Families[fonts.Families.Length-1]:null;
        }
    }
    internal static void Smooth(Graphics g)
    {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    internal static void Round(Graphics g,Color colour,float x,float y,float w,float h,float r)
    {
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(colour))
        {
            float d=Math.Min(r*2,Math.Min(w,h));
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();g.FillPath(brush,path);
        }
    }
    // The place-name sign as it stands at Oploo: 94 by 34 cm, a white border on the very edge
    // and open road lettering with capitals 43% of the plate high, set slightly high.
    internal static void PlaceName(Graphics g,string name,float x,float y,float h)
    {
        // The shot-up sign from the game: 94 by 34 cm in the middle of a 100 by 40 cm picture.
        if(name=="Oploo" && Village!=null){g.DrawImage(Village,x-h*3/34,y-h*3/34,h*100/34,h*40/34);return;}
        float w=h*94/34,edge=h*.05f;
        Round(g,Chalk,x,y,w,h,h*.075f);
        Round(g,Sign,x+edge,y+edge,w-2*edge,h-2*edge,h*.045f);
        using(var brush=new SolidBrush(Chalk))
        using(var letters=new GraphicsPath())
        using(var capital=new GraphicsPath())
        using(var fallback=new FontFamily("Segoe UI"))
        {
            FontFamily face=lettering ?? fallback;
            int style=(int)(face.IsStyleAvailable(FontStyle.Regular)?FontStyle.Regular:FontStyle.Bold);
            letters.AddString(name,face,style,100,PointF.Empty,StringFormat.GenericTypographic);
            capital.AddString("H",face,style,100,PointF.Empty,StringFormat.GenericTypographic);
            RectangleF ink=letters.GetBounds(),cap=capital.GetBounds();
            float scale=Math.Min(h*.43f/cap.Height,w*.8f/ink.Width);
            using(var place=new Matrix(scale,0,0,scale,x+w/2-scale*(ink.X+ink.Width/2),y+h*.455f-scale*(cap.Y+cap.Height/2)))
                letters.Transform(place);
            g.FillPath(brush,letters);
        }
    }
    internal static void Write(Graphics g,string text,Font font,Color colour,RectangleF box,StringAlignment across,StringAlignment down)
    {
        using(var brush=new SolidBrush(colour))
        using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=across,LineAlignment=down,Trimming=StringTrimming.EllipsisWord,FormatFlags=StringFormatFlags.NoClip})
            g.DrawString(text,font,brush,box,format);
    }
}

internal sealed class SignButton : Button
{
    internal enum Kind { Primary, Quiet, Link }
    internal Kind Style;
    bool over;
    internal SignButton()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseMnemonic=false;
        Cursor=Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        Look.Smooth(g);
        Launcher.PaintBackdrop(g,Parent.ClientSize,Left,Top);
        bool hot=over && Enabled, link=Style==Kind.Link;
        float r=6*Look.Unit;
        Color ink=!Enabled?Color.FromArgb(120,Look.Haze):link?(hot?Color.White:Look.Haze):hot?Look.SignInk:Look.Chalk;
        if(!link) Look.Round(g,!Enabled?Color.FromArgb(120,Look.Quiet):hot?Look.Chalk:Style==Kind.Primary?Look.Sign:Look.Quiet,0,0,Width,Height,r);
        if(Focused && ShowFocusCues)
            using(var pen=new Pen(hot&&!link?Look.SignInk:Look.Chalk,2*Look.Unit)) g.DrawRectangle(pen,4*Look.Unit,4*Look.Unit,Width-8*Look.Unit,Height-8*Look.Unit);
        Look.Write(g,Text,Font,ink,new RectangleF(0,0,Width,Height),link?StringAlignment.Far:StringAlignment.Center,StringAlignment.Center);
        if(link && hot) using(var brush=new SolidBrush(Look.Lamp))
        {
            float w=g.MeasureString(Text,Font,Width,StringFormat.GenericTypographic).Width;
            g.FillRectangle(brush,Width-w,Height-4*Look.Unit,w,2*Look.Unit);
        }
    }
}

internal sealed class Launcher : Form
{
    const string Key = @"HKEY_CURRENT_USER\Software\CallOfOplooZombies";
    const int DesignWidth=760, DesignHeight=430, Edge=36, Column=330;
    static readonly Version Installed = new Version(Release.Number);
    readonly SignButton play, check, sourceButton, settings, update;
    readonly Font title=Look.Head(58), small=Look.Head(24), headline=Look.Head(24), detail=Look.Body(14);
    bool settingsOpen, failed, trouble;
    string says="Ready to play", explains="Choose an update source to get new versions.";
    int percent=-1;
    string source = Registry.GetValue(Key, "UpdateSource", Release.Source) as string ?? Release.Source;
    Update pending;
    volatile bool cancelDownload;
    bool downloading;
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    SignButton Make(string text,SignButton.Kind style)
    {
        var b=new SignButton {Text=text,Style=style,Font=style==SignButton.Kind.Link?Look.Body(14):Look.Head(21)};
        Controls.Add(b);return b;
    }
    static void Place(Control c,float x,float y,float w,float h)
    {
        c.SetBounds(Look.Px(x),Look.Px(y),Look.Px(w),Look.Px(h));c.Visible=true;
    }
    Launcher(Version requested)
    {
        Text="Call of Oploo Zombies"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
        ClientSize=new Size(Look.Px(DesignWidth),Look.Px(DesignHeight));
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Look.Night;
        update=Make("Update",SignButton.Kind.Primary);
        play=Make("Play",SignButton.Kind.Primary);
        check=Make("Check for updates",SignButton.Kind.Primary);
        sourceButton=Make("Change source",SignButton.Kind.Quiet);
        settings=Make("Update settings",SignButton.Kind.Link);
        update.Click+=delegate {if(pending!=null) Install();};
        settings.Click+=delegate
        {
            settingsOpen=!settingsOpen;
            if(settingsOpen) ShowSource();
            else if(pending!=null) ShowPending();
            else if(failed) Say("Update check failed","You can still play. Try again when you are online.",true);
            else Say("Ready to play",source==""?"Update checks are off.":"");
        };
        play.Click+=delegate
        {
            try
            {
                string folder=AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(new ProcessStartInfo(Path.Combine(folder,Text+".exe")){WorkingDirectory=folder});
                Close();
            }
            catch(Exception e){Say("The game did not start",e.Message,true);}
        };
        check.Click+=delegate {if(pending!=null) Install();else if(source=="") Choose();else RefreshUpdate();};
        sourceButton.Click+=delegate {Choose();};
        Arrange();
        Shown+=delegate
        {
            if(requested!=null)
            {
                if(source=="") source=Release.Source;
                if(source=="") Say("This room needs version "+requested,"Choose an update source to continue.");
                else RefreshUpdate(requested);
            }
            else if(source!="") RefreshUpdate();
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(downloading) cancelDownload=true;};
    }
    void Say(string headline,string detail="",bool trouble=false)
    {
        says=headline;explains=detail;this.trouble=trouble;
        if(!IsDisposed) Arrange();
    }
    void ShowPending()
    {
        Say("Version "+pending.Version+" is ready",String.Format("{0:N0} MB. The game opens when it is done.",pending.Size/1000000.0));
    }
    void ShowSource()
    {
        if(source=="") Say("Update checks are off","Choose a source to turn them on.");
        else Say("Updates come from",source);
    }
    // One place decides which actions fit the moment; the update leads when there is one.
    void Arrange()
    {
        foreach(Control c in Controls) if(c!=settings) c.Visible=false;
        settings.Text=settingsOpen?"Back":"Update settings";
        play.Text="Play";play.Style=SignButton.Kind.Primary;
        check.Text=pending!=null?"Update to "+pending.Version:settingsOpen?"Check for updates":"Try again";
        check.Style=settingsOpen?SignButton.Kind.Primary:SignButton.Kind.Quiet;
        if(!downloading)
        {
            if(settingsOpen){Place(check,Edge,326,180,50);Place(sourceButton,Edge+190,326,140,50);}
            else if(pending!=null)
            {
                update.Text="Update to "+pending.Version;
                play.Style=SignButton.Kind.Quiet;
                Place(update,Edge,326,220,50);Place(play,Edge+230,326,100,50);
            }
            else if(failed){Place(play,Edge,326,220,50);Place(check,Edge+230,326,100,50);}
            else Place(play,Edge,326,Column,50);
        }
        Place(settings,Edge+Column-150,DesignHeight-36,150,24);
        settings.Visible=!downloading;
        Invalidate(true);
    }
    internal static void PaintBackdrop(Graphics g,Size size,int left,int top)
    {
        g.Clear(Look.Night);
        if(Look.Backdrop!=null) g.DrawImage(Look.Backdrop,-left,-top,size.Width,size.Height);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        Look.Smooth(g);
        PaintBackdrop(g,ClientSize,0,0);
        // The place-name sign you pass when you enter the village.
        const float x=Edge,y=56,h=66;
        float u=Look.Unit;
        Look.PlaceName(g,"Oploo",x*u,y*u,h*u);
        Look.Write(g,"Call of",small,Look.Chalk,new RectangleF(x*u,24*u,200*u,30*u),StringAlignment.Near,StringAlignment.Center);
        Look.Write(g,"Zombies",title,Look.Red,new RectangleF((x-1)*u,116*u,300*u,84*u),StringAlignment.Near,StringAlignment.Center);
        if(trouble) Look.Round(g,Look.Red,(x-14)*u,219*u,4*u,24*u,2*u);
        Look.Write(g,says,headline,Look.Chalk,new RectangleF(x*u,214*u,(Column+30)*u,34*u),StringAlignment.Near,StringAlignment.Center);
        Look.Write(g,explains,detail,Look.Haze,new RectangleF(x*u,252*u,Column*u,62*u),StringAlignment.Near,StringAlignment.Near);
        if(downloading && percent>=0)
        {
            float bar=Column*u;
            Look.Round(g,Color.FromArgb(52,58,70),x*u,340*u,bar,10*u,5*u);
            if(percent>0) Look.Round(g,Look.Lamp,x*u,340*u,Math.Max(10*u,bar*percent/100),10*u,5*u);
            Look.Write(g,percent+"%",headline,Look.Lamp,new RectangleF(x*u,356*u,100*u,32*u),StringAlignment.Near,StringAlignment.Center);
            Look.Write(g,String.Format("{0:N0} of {1:N0} MB",pending.Size/100000000.0*percent,pending.Size/1000000.0),detail,Look.Haze,
                new RectangleF((x+100)*u,356*u,(Column-100)*u,32*u),StringAlignment.Far,StringAlignment.Center);
        }
        Look.Write(g,"Version "+Installed,detail,Look.Haze,new RectangleF(x*u,(DesignHeight-36)*u,200*u,24*u),StringAlignment.Near,StringAlignment.Center);
    }
    void Choose()
    {
        using(Font words=Look.Body(14)) using (var dialog=new Form {Text="Update source",StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.None,
            ClientSize=new Size(Look.Px(540),Look.Px(176)),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            ShowInTaskbar=false,BackColor=Color.FromArgb(18,22,31),ForeColor=Look.Chalk})
        {
            var box=new TextBox {Text=source,Font=new Font("Segoe UI",15*Look.Unit,GraphicsUnit.Pixel),BackColor=Look.Chalk,ForeColor=Look.SignInk,BorderStyle=BorderStyle.FixedSingle};
            var save=new Button {Text="Save",DialogResult=DialogResult.OK,BackColor=Look.Sign};
            var cancel=new Button {Text="Cancel",DialogResult=DialogResult.Cancel,BackColor=Look.Quiet};
            var browse=new Button {Text="Browse...",BackColor=Look.Quiet};
            foreach(Button b in new[]{browse,cancel,save})
            {
                b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.ForeColor=Look.Chalk;
                b.Font=words;b.UseCompatibleTextRendering=true;
            }
            var help=new Label {Text="Web address (https) or shared folder with the game's updates. Leave this empty to turn update checks off.",
                Font=words,ForeColor=Look.Haze,UseCompatibleTextRendering=true};
            browse.Click+=delegate
            {
                using(var file=new OpenFileDialog{Filter="Signed release|latest.oploo"})
                    if(file.ShowDialog(dialog)==DialogResult.OK) box.Text=file.FileName;
            };
            dialog.Controls.AddRange(new Control[]{help,box,browse,cancel,save});
            Place(help,20,16,500,42);Place(box,20,66,500,28);
            Place(browse,20,120,110,36);Place(cancel,290,120,110,36);Place(save,410,120,110,36);
            dialog.AcceptButton=save;dialog.CancelButton=cancel;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try
            {
                source=box.Text.Trim()==""?"":global::Update.Normalize(box.Text);
                Registry.SetValue(Key,"UpdateSource",source);
                pending=null;failed=false;
                if(source!="") RefreshUpdate();else ShowSource();
            }
            catch(Exception e){Say("That source can't be used",e.Message,true);}
        }
    }
    static string Explain(Exception e)
    {
        return e is WebException?"Can't reach the update server. Check your internet connection.":e.Message;
    }
    async void RefreshUpdate(Version requested=null)
    {
        check.Enabled=sourceButton.Enabled=false;
        if(requested!=null) play.Enabled=false;
        failed=false;
        Say("Checking for updates",requested!=null?"This room needs version "+requested+".":"You can already play.");
        try
        {
            var update=await Task.Run(()=>global::Update.Check(source));
            if(IsDisposed || cancelDownload)return;
            if(requested!=null && update.Version==requested && update.Version>Installed)
            {
                pending=update;
                await InstallUpdate(true);
                return;
            }
            if(requested!=null && update.Version<requested)
            {
                Say("This room needs version "+requested,"Your update source only offers "+update.Version+" for now.",true);
                return;
            }
            if(update.Version>Installed)
            {
                pending=update;
                ShowPending();
            }
            else
            {
                pending=null;
                Say("You have the latest version");
            }
            if(requested!=null && update.Version>requested)
                Say("The latest version is "+update.Version,"This room still uses "+requested+". Ask the host to update too.",true);
        }
        catch(Exception e){failed=true;Say("Update check failed","You can still play. "+Explain(e),true);}
        finally {if(!IsDisposed) play.Enabled=check.Enabled=sourceButton.Enabled=true;}
    }
    async void Install(){await InstallUpdate(false);}
    async Task InstallUpdate(bool resume)
    {
        if(resume)
        {
            Say("Waiting for the game to close","The update starts by itself.");
            for(int i=0;i<100 && Process.GetProcessesByName(Text).Length!=0;i++)
                await Task.Delay(150);
            if(IsDisposed || cancelDownload)return;
        }
        if(Process.GetProcessesByName(Text).Length!=0){Say("Close the game first","Then press Update again.",true);return;}
        try
        {
            // Updates download to a fixed local folder; no folder prompt for the player.
            string folder=null;
            if(resume)
            {
                folder=Registry.GetValue(Key,"DownloadFolder",null) as string;
                if(String.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) folder=null;
            }
            if(folder==null)
            {
                folder=global::Update.Downloads;
                Directory.CreateDirectory(folder);
            }
            downloading=true;settingsOpen=false;percent=0;
            play.Enabled=check.Enabled=sourceButton.Enabled=false;
            Say("Downloading version "+pending.Version,"The game opens by itself when the update is done. Closing this window cancels it.");
            IProgress<int> progress=new Progress<int>(p=>{percent=p;Invalidate();});
            string path=await Task.Run(()=>pending.Download(p=>{if(cancelDownload)throw new OperationCanceledException();progress.Report(p);},folder));
            if(cancelDownload){File.Delete(path);return;}
            // Only a locally verified release can reach this point. The setup runs without
            // questions into the existing folder and shows just its progress, so an update never
            // looks like a fresh install, and the game opens by itself when it is done.
            Say("Installing version "+pending.Version);
            string installDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string flags="/SILENT /NOCANCEL /SUPPRESSMSGBOXES /NORESTART /SP- /OPLOORESUME=1 /DIR=\""+installDir+"\"";
            Process.Start(new ProcessStartInfo(path,flags){UseShellExecute=false});
            downloading=false;Close();
        }
        catch(Exception e){downloading=false;Say("Update failed","Your game is unchanged. "+Explain(e),true);}
        finally {downloading=false;percent=-1;if(!IsDisposed) play.Enabled=check.Enabled=sourceButton.Enabled=true;}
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
        global::Update.ClearDownloads();
        Version requested=null;
        if(args.Length==2 && args[0]=="--room-update") Version.TryParse(args[1],out requested);
        SetProcessDPIAware();
        using(var screen=Graphics.FromHwnd(IntPtr.Zero)) Look.Unit=screen.DpiX/96f;
        Application.EnableVisualStyles();Application.Run(new Launcher(requested));return 0;
    }
}
