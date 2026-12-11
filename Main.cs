using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
[assembly: System.Reflection.AssemblyTitle("ShenduCat Codex MultiOpen")]
[assembly: System.Reflection.AssemblyProduct("ShenduCat Codex Multi-Open")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

public class Route {
    public string Id {get;set;}
    public string Name {get;set;}
    public string Url {get;set;}
    public string Model {get;set;}
    public int Context {get;set;}
    public int Compact {get;set;}
    public string Effort {get;set;}
    public override string ToString(){return Name;}
}
public class Settings {
    public string Storage {get;set;}
    public string Selected {get;set;}
    public List<Route> Routes {get;set;}
}
static class Profiles {
    public static readonly string AppData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShenduCat","CodexMultiOpen");
    public const string Folder="ShenduCatCodexProfiles";
    public const string Marker=".shenducat-codex-v1";
    public static readonly string DefaultRoot=Path.Combine(AppData,Folder);
    public static readonly string SettingsPath=Path.Combine(AppData,"routes.json");
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
    public static string NewId(){return Guid.NewGuid().ToString("N");}
    public static string ValidateRoot(string path){
        if(String.IsNullOrWhiteSpace(path))throw new InvalidOperationException(Language.T("请选择本机数据目录。","Choose a local data folder."));
        string full=Path.GetFullPath(path.Trim());
        if(!Regex.IsMatch(full,@"^[A-Za-z]:\\") || !String.Equals(Path.GetFileName(full),Folder,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Language.T("数据只能放在本机专用目录，不能使用网络路径。","Use a dedicated local folder, not a network path."));
        var d=new DirectoryInfo(full);
        var drive=new DriveInfo(Path.GetPathRoot(full));
        if(drive.DriveType!=DriveType.Fixed)throw new InvalidOperationException(Language.T("请选择本机固定磁盘。","Choose an internal fixed drive."));
        for(var a=d;a!=null;a=a.Parent){
            if(a.Name.Equals(".codex",StringComparison.OrdinalIgnoreCase) || a.Name.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)
                || a.Name.StartsWith("Codex-Original-API-Isolation-Trial",StringComparison.OrdinalIgnoreCase)
                || a.Name.IndexOf("OneDrive",StringComparison.OrdinalIgnoreCase)>=0)
                throw new InvalidOperationException(Language.T("不能把路由数据存入主 Codex、旧预览或同步目录。","Do not place route data in the primary profile, an old preview, or a synced folder."));
            if(a.Exists && (a.Attributes & FileAttributes.ReparsePoint)!=0)
                throw new InvalidOperationException(Language.T("不能选择含快捷链接或重定向的数据目录。","Choose a folder without a shortcut or reparse point."));
        }
        return full;
    }
    public static void NoLink(string p) {
        if((File.Exists(p)||Directory.Exists(p)) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidOperationException(Language.T("拒绝使用重定向路径。","Redirected paths are not supported."));
    }
    public static string OpenRoot(string dir){
        dir=ValidateRoot(dir);
        if(!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string mark=Path.Combine(dir,Marker);
        NoLink(mark);
        if(!File.Exists(mark)){
            if(Directory.EnumerateFileSystemEntries(dir).Any())throw new InvalidOperationException(Language.T("目标不是空目录，也不是神都猫已有的数据目录。","Choose an empty folder or an existing ShenduCat data folder."));
            File.WriteAllText(mark,"shenducat-codex-profile-root-v1",Utf8);
        }
        if(File.ReadAllText(mark)!="shenducat-codex-profile-root-v1")throw new InvalidOperationException(Language.T("数据目录标识无效。","Invalid data folder marker."));
        return dir;
    }
    public static string RouteDir(string root,Route route){
        Guid id;
        if(!Guid.TryParseExact(route.Id,"N",out id))throw new InvalidOperationException(Language.T("路由 ID 无效。","Invalid route ID."));
        return Path.Combine(ValidateRoot(root),id.ToString("N"));
    }
    public static Uri Address(string value){
        Uri u;
        if(String.IsNullOrWhiteSpace(value) || !Regex.IsMatch(value,@"^https://[A-Za-z0-9.-]+(?::[0-9]+)?(?:/[A-Za-z0-9._~/-]*)?$",RegexOptions.CultureInvariant) ||
            !Uri.TryCreate(value,UriKind.Absolute,out u) || u.Scheme!="https" || u.HostNameType==UriHostNameType.Unknown)
            throw new InvalidOperationException(Language.T("API 地址必须是有效的 HTTPS 地址（不含账号、查询参数或片段）。","Enter a valid HTTPS URL without user info, a query, or a fragment."));
        return u;
    }
    public static string Origin(Route r){return Address(r.Url).GetLeftPart(UriPartial.Authority);}
    public static void Check(Route r){
        if(String.IsNullOrWhiteSpace(r.Name) || r.Name.Length>35) throw new InvalidOperationException(Language.T("给路由起个名字（最多 35 个字符）。","Enter a route name (up to 35 characters)."));
        Address(r.Url);
        if(r.Model==null || !Regex.IsMatch(r.Model,@"^[a-zA-Z0-9._:/-]{1,100}$")) throw new InvalidOperationException(Language.T("请填有效的模型 ID。","Enter a valid model ID."));
        if(r.Context<0 || r.Compact<0 || (r.Context>0 && r.Compact>r.Context))
            throw new InvalidOperationException(Language.T("压缩阈值不能大于上下文窗口。留空使用模型默认。","Auto-compaction cannot exceed the context window. Leave blank for model defaults."));
        if(!new[]{"","minimal","low","medium","high","xhigh"}.Contains(r.Effort??""))
            throw new InvalidOperationException(Language.T("推理强度无效。","Invalid reasoning effort."));
    }
    public static Route EditRoute(Route previous,Route draft) {
        Check(draft);
        draft.Id=previous!=null && String.Equals(Origin(previous),Origin(draft),StringComparison.OrdinalIgnoreCase)?previous.Id:NewId();
        return draft;
    }
    static string RootFields(Route r){
        var s=new StringBuilder();
        s.AppendLine("model_provider = \"shenducat_route\"");
        s.AppendLine("model = \""+r.Model+"\"");
        if(r.Context>0)s.AppendLine("model_context_window = "+r.Context);
        if(r.Compact>0)s.AppendLine("model_auto_compact_token_limit = "+r.Compact);
        if(!String.IsNullOrEmpty(r.Effort))s.AppendLine("model_reasoning_effort = \""+r.Effort+"\"");
        return s.ToString();
    }
    static string Provider(Route r){
        return "[model_providers.shenducat_route]\r\nname = \"ShenduCat route\"\r\nbase_url = \""+r.Url.TrimEnd('/')+"\"\r\n"+
            "env_key = \"SHENDUCAT_ROUTE_KEY\"\r\nwire_api = \"responses\"\r\nrequires_openai_auth = false\r\nsupports_websockets = false\r\n";
    }
    const string A="# shenducat: settings begin", B="# shenducat: settings end", C="# shenducat: provider begin", D="# shenducat: provider end";
    public static string Merge(string previous,Route r){
        Check(r);
        if(previous==null) return A+"\r\n"+RootFields(r)+B+"\r\ncli_auth_credentials_store = \"file\"\r\nmcp_oauth_credentials_store = \"file\"\r\n"+
            "\r\n[shell_environment_policy]\r\nexclude = [\"SHENDUCAT_ROUTE_KEY\"]\r\n\r\n[analytics]\r\nenabled = false\r\n\r\n"+C+"\r\n"+Provider(r)+D+"\r\n";
        string x="(?ms)^"+Regex.Escape(A)+"\\r?\\n.*?^"+Regex.Escape(B)+"(?=\\r?$)";
        string y="(?ms)^"+Regex.Escape(C)+"\\r?\\n.*?^"+Regex.Escape(D)+"(?=\\r?$)";
        if(Regex.Matches(previous,x).Count!=1 || Regex.Matches(previous,y).Count!=1)
            throw new InvalidOperationException(Language.T("这个路由的原生配置缺少工具标记，未覆盖。请备份后再处理。","This Codex config is missing ShenduCat markers. It was not overwritten."));
        return Regex.Replace(Regex.Replace(previous,x,m=>A+"\r\n"+RootFields(r)+B),y,m=>C+"\r\n"+Provider(r)+D);
    }
    public static void Atomic(string p,string s){
        NoLink(p);
        string t=p+"."+NewId()+".tmp";
        File.WriteAllText(t,s,Utf8);
        try { if(File.Exists(p))File.Replace(t,p,null); else File.Move(t,p); }
        finally { if(File.Exists(t))File.Delete(t); }
    }
    public static string Prepare(string root,Route r,bool write){
        string dir=RouteDir(OpenRoot(root),r);
        NoLink(dir);
        string home=Path.Combine(dir,"codex-home");
        string ui=Path.Combine(dir,"desktop-data");
        NoLink(home);NoLink(ui);
        Directory.CreateDirectory(home);Directory.CreateDirectory(ui);
        if(write){
            string path=Path.Combine(home,"config.toml"); NoLink(path);
            string old=File.Exists(path)?File.ReadAllText(path):null;
            string updated=Merge(old,r);
            if(updated!=old)Atomic(path,updated);
        }
        return dir;
    }
    public static Settings Load(){
        NoLink(SettingsPath);
        if(File.Exists(SettingsPath)){
            var s=new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(SettingsPath));
            if(s==null || s.Routes==null || String.IsNullOrWhiteSpace(s.Storage))throw new InvalidOperationException(Language.T("启动器配置不完整；未覆盖原文件。","Launcher settings are incomplete. The original file was not overwritten."));
            ValidateRoot(s.Storage);
            return s;
        }
        return new Settings{Storage=DefaultRoot,Routes=new List<Route>()};
    }
    public static void Save(Settings s){
        Directory.CreateDirectory(AppData);
        Atomic(SettingsPath,new JavaScriptSerializer().Serialize(s));
    }
}
static class Credentials {
    static readonly string DefaultDirectory=Path.Combine(Profiles.AppData,"credentials");
    static string FilePath(string root,Route r){
        Guid id;
        if(r==null||!Guid.TryParseExact(r.Id,"N",out id))throw new InvalidOperationException(Language.T("先保存这条路由。","Save this route first."));
        Profiles.NoLink(root);
        string f=Path.Combine(root,id.ToString("N")+".bin");
        Profiles.NoLink(f);return f;
    }
    static byte[] Binding(Route r){return Encoding.UTF8.GetBytes(r.Id.ToLowerInvariant()+"\n"+Profiles.Address(r.Url).Authority.ToLowerInvariant());}
    public static bool Has(Route r){return r!=null&&File.Exists(FilePath(DefaultDirectory,r));}
    public static string Read(Route r){return ReadAt(DefaultDirectory,r);}
    public static void Save(Route r,string key){SaveAt(DefaultDirectory,r,key);}
    public static void Forget(Route r){ForgetAt(DefaultDirectory,r);}
    public static string ReadAt(string root,Route r){
        if(r==null)return null;
        string f=FilePath(root,r);
        if(!File.Exists(f))return null;
        try{
            byte[] blob=File.ReadAllBytes(f);
            if(blob.Length>16000)throw new CryptographicException();
            byte[] clear=ProtectedData.Unprotect(blob,Binding(r),DataProtectionScope.CurrentUser);
            try{string key=Encoding.UTF8.GetString(clear);if(!Valid(key))throw new CryptographicException();return key;}
            finally{Array.Clear(clear,0,clear.Length);}
        }catch(CryptographicException){throw new InvalidOperationException(Language.T("这条路由的密钥无法解密。请在设置里重新保存。","Could not decrypt this route key. Save it again in Routes."));}
    }
    public static bool Valid(string key){return key!=null&&Regex.IsMatch(key,@"^[!-~]{1,4096}$");}
    public static void SaveAt(string root,Route r,string key){
        if(!Valid(key))throw new InvalidOperationException(Language.T("密钥不能为空，也不能包含空格或换行。","A key is required and cannot contain spaces or line breaks."));
        Directory.CreateDirectory(root);
        string f=FilePath(root,r), tmp=f+"."+Guid.NewGuid().ToString("N")+".tmp";
        byte[] clear=Encoding.UTF8.GetBytes(key);
        try{
            byte[] encrypted=ProtectedData.Protect(clear,Binding(r),DataProtectionScope.CurrentUser);
            File.WriteAllBytes(tmp,encrypted);
            if(File.Exists(f))File.Replace(tmp,f,null);else File.Move(tmp,f);
        }finally{Array.Clear(clear,0,clear.Length);if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static void ForgetAt(string root,Route r){string f=FilePath(root,r);if(File.Exists(f))File.Delete(f);}
}
static class Language {
    public static bool English;
    public static bool Demo;
    public static bool DemoDark;
    public static bool Reload;
    static string FileName {get{return Path.Combine(Profiles.AppData,"language.txt");}}
    public static string T(string zh,string en){return English?en:zh;}
    public static bool LoadEnglish(){try{Profiles.NoLink(FileName);return File.Exists(FileName)&&File.ReadAllText(FileName).Trim()=="en";}catch{return false;}}
    public static void Toggle(){
        English=!English;
        if(!Demo){try{Directory.CreateDirectory(Profiles.AppData);Profiles.Atomic(FileName,English?"en":"zh-CN");}catch{English=!English;throw;}}
        Reload=true;
    }
    public static Settings Sample(){
        var a=new Route{Id="597d92000b484eefb58fa1606945d1b1",Name=T("工作路由","Work route"),Url="https://api.example.com/v1",Model="model-a",Context=512000,Compact=460800,Effort=""};
        var b=new Route{Id="ea4fe56d69d941c79351d69bea779d4e",Name=T("备用路由","Backup route"),Url="https://backup.example.com/v1",Model="model-b",Effort=""};
        return new Settings{Storage=Profiles.DefaultRoot,Selected=a.Id,Routes=new List<Route>{a,b}};
    }
}
class MainWindow : Form {
    static Color RGB(int r,int g,int b){return Color.FromArgb(r,g,b);}
    static Color Ink=RGB(22,33,48), Muted=RGB(76,91,115), Soft=RGB(236,241,249), Canvas=RGB(245,248,252),
        Green=RGB(23,82,177), White=Color.White, Pale=RGB(223,234,252), Border=RGB(212,220,232), OnAccent=Color.White;
    static bool dark;
    static string ThemePath {get{return Path.Combine(Profiles.AppData,"appearance.txt");}}
    readonly List<Action> style=new List<Action>();
    Button themeToggle, advancedToggle;
    Panel advanced;
    bool expanded;
    Label routeHeading;
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    static void Palette(bool c){
        dark=c;
        if(c){
            Ink=RGB(229,237,242);Muted=RGB(176,190,203);Soft=RGB(40,51,62);Canvas=RGB(22,29,36);
            Green=RGB(83,207,190);White=RGB(30,39,48);Pale=RGB(37,65,70);Border=RGB(63,78,92);OnAccent=RGB(10,34,33);
        }else{
            Ink=RGB(22,33,48);Muted=RGB(76,91,115);Soft=RGB(236,241,249);Canvas=RGB(245,248,252);
            Green=RGB(23,82,177);White=Color.White;Pale=RGB(223,234,252);Border=RGB(212,220,232);OnAccent=Color.White;
        }
    }
    static bool LoadDark(){
        if(Language.Demo)return Language.DemoDark;
        try{Profiles.NoLink(ThemePath);return File.Exists(ThemePath)&&File.ReadAllText(ThemePath).Trim()=="dark";}
        catch{return false;}
    }
    void Bind(Action set){style.Add(set);set();}
    void ApplyTheme(bool c,bool save){
        if(save&&!Language.Demo){
            Directory.CreateDirectory(Profiles.AppData);
            Profiles.Atomic(ThemePath,c?"dark":"light");
        }
        if(Language.Demo)Language.DemoDark=c;
        Palette(c);
        BackColor=Canvas;ForeColor=Ink;
        foreach(Action set in style)set();
        themeToggle.Text=c?Language.T("外观：深色","Theme: Dark"):Language.T("外观：浅色","Theme: Light");
        UpdateNav();
        if(IsHandleCreated){int value=c?1:0;try{DwmSetWindowAttribute(Handle,20,ref value,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
        list.Invalidate();
    }
    static Color Bg(string tone){return tone=="surface"?White:tone=="rail"?Soft:Canvas;}
    static Button Look(Button b,string role){
        bool primary=role=="primary",quiet=role=="quiet",nav=role=="nav";
        b.BackColor=primary?Green:(nav?Soft:(quiet?Color.Transparent:White));
        b.ForeColor=primary?OnAccent:(quiet?Green:Ink);
        b.FlatAppearance.BorderSize=primary||quiet||nav?0:1;
        b.FlatAppearance.BorderColor=Border;
        b.FlatAppearance.MouseOverBackColor=primary?ControlPaint.Dark(Green,.09f):Pale;
        b.FlatAppearance.MouseDownBackColor=primary?ControlPaint.Dark(Green,.18f):ControlPaint.Dark(Pale,.10f);
        return b;
    }
    static void StyleDialog(Control parent,bool outer){
        parent.BackColor=White;parent.ForeColor=Ink;
        foreach(Control c in parent.Controls){
            c.BackColor=c is TextBox?Canvas:White;c.ForeColor=c is Label?Ink:Ink;
            var b=c as Button;
            if(b!=null){b.FlatStyle=FlatStyle.Flat;Look(b,b.DialogResult==DialogResult.OK?"primary":"secondary");}
            var l=c as ListBox;
            if(l!=null)l.BackColor=Canvas;
        }
        var f=parent as Form;
        if(f!=null)f.Shown+=(o,e)=>{int value=dark?1:0;try{DwmSetWindowAttribute(f.Handle,20,ref value,4);}catch{}};
    }
    static readonly string Package="OpenAI.Codex_2p2nqsd0c76g0!App";
    static readonly string GroupNo="340983417";
    readonly string[] tabNames={Language.T("首页","Home"),Language.T("路由设置","Routes"),Language.T("数据位置","Storage"),Language.T("关于","About")};
    Panel[] pages=new Panel[4];
    Button[] tabs=new Button[4];
    Settings data;
    ListBox list=new ListBox();
    TextBox name=new TextBox(), url=new TextBox(), model=new TextBox(), context=new TextBox(), compact=new TextBox(), loc=new TextBox();
    ComboBox effort=new ComboBox(), homeRoutes=new ComboBox();
    Label status=new Label(), routePath=new Label(), homeModel=new Label(), compactHint=new Label(), keyStatus=new Label();
    Button probe, verify, launch, fetch, manageKey;
    bool loading,busy,catalogBusy,compactManual,autoWrite;
    int routeRevision, currentTab;
    Route selected;
    [STAThread] static void Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        if(args.Contains("--selftest")){
            try{ SelfTest(); Environment.Exit(0); }catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"ShenduCatCodex-selftest.log"),e.ToString()); Environment.Exit(11);}
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Language.Demo=args.Contains("--demo-en")||args.Contains("--demo-zh");
        Language.DemoDark=Language.Demo&&args.Contains("--demo-dark");
        Language.English=Language.Demo?args.Contains("--demo-en"):Language.LoadEnglish();
        bool first;
        using(var m=new System.Threading.Mutex(true,Language.Demo?@"Local\ShenduCat.CodexMultiOpen.demo":@"Local\ShenduCat.CodexMultiOpen.v1",out first)){
            if(!first){MessageBox.Show(Language.T("启动器已经打开。","The launcher is already open."),Language.T("神都猫","ShenduCat"));return;}
            try{do{Language.Reload=false;using(var f=new MainWindow())Application.Run(f);}while(Language.Reload);}catch(Exception e){MessageBox.Show(e.Message,Language.T("神都猫 Codex 多开工具","ShenduCat Codex Multi-Open"));}
        }
    }
    static void Require(bool condition,string name){if(!condition)throw new Exception("Check failed: "+name);}
    static void SelfTest(){
        string baseDir=Path.Combine(Path.GetTempPath(),"sc-test-"+Guid.NewGuid().ToString("N"));
        string a=Path.Combine(baseDir,"a",Profiles.Folder), b=Path.Combine(baseDir,"b",Profiles.Folder);
        Route first=Profiles.EditRoute(null,new Route{Name="One",Url="https://example.com/v1",Model="model-a",Context=100000,Compact=80000,Effort="high"});
        Route second=Profiles.EditRoute(null,new Route{Name="Two",Url="https://example.org/v1",Model="model-b",Effort=""});
        try{
            var json=new JavaScriptSerializer();
            var restored=json.Deserialize<Settings>(json.Serialize(new Settings{Storage=a,Selected=second.Id,Routes=new List<Route>{first,second}}));
            Require(restored.Routes.Count==2 && restored.Selected==second.Id,"route list / selection roundtrip");
            string src=Profiles.Prepare(a,first,true), other=Profiles.Prepare(a,second,true);
            Require(src!=other,"each route has own profile");
            string config=Path.Combine(src,"codex-home","config.toml");
            string orig=File.ReadAllText(config);
            Require(orig.Contains("model_context_window = 100000") && orig.Contains("model_auto_compact_token_limit = 80000"),"limits set");
            File.AppendAllText(config,"\r\n[mcp_servers.fixture]\r\ncommand = \"example\"\r\n");
            first.Model="model-a2";first.Context=0;first.Compact=0;
            Profiles.Prepare(a,first,true);
            string changed=File.ReadAllText(config);
            Require(changed.Contains("[mcp_servers.fixture]") && changed.Contains("\"model-a2\"") && !changed.Contains("model_context_window"),"merge and remove optional limits");
            string sentinel=Path.Combine(src,"codex-home","history-fixture");
            File.WriteAllText(sentinel,"keep me");
            string atNew=Profiles.Prepare(b,first,true);
            Require(src!=atNew && !File.Exists(Path.Combine(atNew,"codex-home","history-fixture")) && File.ReadAllText(sentinel)=="keep me","switch root without moving old files");
            Route changedOrigin=Profiles.EditRoute(first,new Route{Name="Other host",Url="https://example.net/v1",Model="model-c",Effort=""});
            Require(changedOrigin.Id!=first.Id,"cross-origin edits cannot reuse history");
            bool insecure=false,comp=false,official=false;
            try{Profiles.Address("http://example.com/v1");}catch(InvalidOperationException){insecure=true;}
            try{Profiles.Check(new Route{Name="X",Url="https://example.com",Model="m",Context=100,Compact=101});}catch(InvalidOperationException){comp=true;}
            try{Profiles.ValidateRoot(Path.Combine(baseDir,".codex",Profiles.Folder));}catch(InvalidOperationException){official=true;}
            Require(insecure&&comp&&official,"guard rails");
            string fixtureRoot=Path.Combine(baseDir,"credential-fixture");
            const string fake="DEMO-TEST-KEY-NOT-REAL_81";
            Credentials.SaveAt(fixtureRoot,first,fake);
            Require(Credentials.ReadAt(fixtureRoot,first)==fake,"DPAPI round trip");
            string encryptedFile=Directory.GetFiles(fixtureRoot,"*.bin").Single();
            Require(!Encoding.UTF8.GetString(File.ReadAllBytes(encryptedFile)).Contains(fake),"encrypted only");
            Require(Credentials.ReadAt(fixtureRoot,second)==null,"unrelated route has no key");
            var wrong=new Route{Id=first.Id,Url="https://changed.invalid/v1"};
            bool tokenGuard=false;
            try{Credentials.ReadAt(fixtureRoot,wrong);}catch(InvalidOperationException){tokenGuard=true;}
            Require(tokenGuard,"different origin cannot decrypt");
            Credentials.SaveAt(fixtureRoot,first,"DEMO-REPLACEMENT-KEY");
            Require(Credentials.ReadAt(fixtureRoot,first)=="DEMO-REPLACEMENT-KEY","replace existing encrypted key");
            Credentials.ForgetAt(fixtureRoot,first);
            Require(Credentials.ReadAt(fixtureRoot,first)==null,"forget key");
            Require(SuggestedCompact(64000)==57600 && SuggestedCompact(128000)==115200 && SuggestedCompact(256000)==230400 &&
                SuggestedCompact(512000)==460800 && SuggestedCompact(1000000)==900000 && SuggestedCompact(0)==0 &&
                SuggestedCompact(Int32.MaxValue)<Int32.MaxValue,"all context presets and automation bounds");
            using(var fixture=new CatalogFixture())
            using(var http=new HttpClient(fixture)){
                var anonymous=RequestModels(http,"https://example.com/v1",null).GetAwaiter().GetResult();
                Require(anonymous.Http==401 && fixture.LastAuth==null && fixture.LastUrl.AbsoluteUri=="https://example.com/v1/models","list path and anonymous probe");
                var received=RequestModels(http,"https://example.com/v1/","fixture-only").GetAwaiter().GetResult();
                Require(received.Http==200 && received.Models.SequenceEqual(new[]{"a-model","b-model"}) && fixture.LastAuth=="fixture-only" &&
                    fixture.Calls==2,"auth retry, ordered deduplicated catalog, invalid IDs filtered");
            }
        } finally {
            if(Directory.Exists(baseDir) && Path.GetDirectoryName(baseDir).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')
                && Path.GetFileName(baseDir).StartsWith("sc-test-",StringComparison.Ordinal))Directory.Delete(baseDir,true);
        }
    }
    MainWindow(){
        data=Language.Demo?Language.Sample():Profiles.Load();
        Text=Language.T("神都猫 Codex 多开工具 v1.2","ShenduCat Codex Multi-Open v1.2");
        Icon=Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
        Font=new Font("Microsoft YaHei UI",10);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(1000,611);
        Palette(LoadDark());
        var shell=Surface(this,0,0,1000,57,"surface");
        var icon=new PictureBox{Left=15,Top=10,Width=38,Height=37,Image=new Icon(Icon,32,32).ToBitmap(),SizeMode=PictureBoxSizeMode.CenterImage};
        shell.Controls.Add(icon);
        Mark(shell,Language.T("神都猫","ShenduCat"),62,12,Language.English?150:90,32,17,true,"ink");
        Mark(shell,Language.T("Codex 多开工具","Codex Multi-Open"),Language.English?217:153,15,239,29,10,false,"muted");
        ActionButton(shell,Language.T("语言：简体中文","Language: English"),704,12,145,32,()=>{
            if(!CanSwitch())return;
            Language.Toggle();Close();
        },"secondary");
        themeToggle=ActionButton(shell,Language.T("外观：浅色","Theme: Light"),862,12,119,32,()=>ApplyTheme(!dark,true),"secondary");
        Rule(this,0,57,1000,1);
        var rail=Surface(this,0,58,140,553,"rail");
        for(int i=0;i<4;i++){
            int j=i;
            tabs[i]=ActionButton(rail,tabNames[i],10,21+i*49,119,40,()=>ShowTab(j),"nav");
            tabs[i].TextAlign=ContentAlignment.MiddleLeft;tabs[i].Padding=new Padding(12,0,0,0);
        }
        Rule(this,140,58,1,553);
        Mark(rail,"v1.2",19,507,94,23,9,false,"muted");
        for(int i=0;i<4;i++) pages[i]=Surface(this,141,58,859,509,"canvas");
        BuildHome();BuildRoutes();BuildStorage();BuildAbout();
        Rule(this,141,567,859,1);
        status.SetBounds(159,574,816,29);
        status.TextAlign=ContentAlignment.MiddleLeft;Controls.Add(status);
        Bind(()=>{status.ForeColor=Muted;status.BackColor=Canvas;});
        context.TextChanged+=(o,e)=>{if(!loading && !compactManual)ApplySuggestion();};
        compact.TextChanged+=(o,e)=>{if(!loading && !autoWrite){compactManual=compact.Text.Trim().Length!=0;UpdateCompactHint();}};
        RefreshList(data.Routes.FirstOrDefault(r=>r.Id==data.Selected)??data.Routes.FirstOrDefault());
        ShowTab(0);
        ApplyTheme(dark,false);
        Shown+=(o,e)=>ApplyTheme(dark,false);
    }
    Panel Surface(Control owner,int x,int y,int w,int h,string tone){
        var p=new Panel{Left=x,Top=y,Width=w,Height=h};
        owner.Controls.Add(p);Bind(()=>{p.BackColor=Bg(tone);p.ForeColor=Ink;});
        return p;
    }
    void Rule(Control p,int x,int y,int w,int h){var line=new Panel{Left=x,Top=y,Width=w,Height=h};p.Controls.Add(line);Bind(()=>line.BackColor=Border);}
    Label Mark(Control p,string t,int x,int y,int w,int h,float size,bool bold,string tone){
        var l=new Label{Text=t,Left=x,Top=y,Width=w,Height=h,Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft};
        p.Controls.Add(l);Bind(()=>l.ForeColor=tone=="muted"?Muted:tone=="accent"?Green:Ink);return l;
    }
    Button ActionButton(Control p,string t,int x,int y,int w,int h,Action handler,string role){
        var b=new Button{Text=t,Left=x,Top=y,Width=w,Height=h,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.Click+=(s,e)=>{try{handler();}catch(Exception ex){status.Text=ex.Message;}};
        p.Controls.Add(b);Bind(()=>Look(b,role));return b;
    }
    void UpdateNav(){
        for(int i=0;i<tabs.Length;i++){
            if(tabs[i]==null)continue;
            bool active=i==currentTab;
            tabs[i].BackColor=active?Pale:Soft;tabs[i].ForeColor=active?Green:Ink;
        }
    }
    void ShowTab(int n){
        currentTab=n;
        for(int i=0;i<4;i++)pages[i].Visible=i==n;
        UpdateNav();
        status.Text=n==0?Language.T("两个窗口互不改动配置和对话。","The two clients keep settings and conversations separate."):n==1?"":n==2?Language.T("切换位置会保留原目录，不会自动搬移旧数据。","The previous folder stays in place. Data is not moved automatically."):"";
    }
    void BuildHome(){
        var pg=pages[0];
        Mark(pg,Language.T("启动 Codex","Launch Codex"),30,28,760,48,24,true,"ink");
        Mark(pg,Language.T("同一份安装，使用不同账号配置。","One installation. Separate profiles."),32,82,760,34,11,false,"muted");
        var a=Surface(pg,31,150,380,244,"surface");
        var b=Surface(pg,434,150,392,244,"surface");
        Mark(a,Language.T("CHATGPT 订阅","CHATGPT SUBSCRIPTION"),20,18,332,27,9,true,"accent");
        Mark(a,Language.T("主 Codex","Primary Codex"),20,59,336,43,20,true,"ink");
        Mark(a,Language.T("继续使用原先的账号和对话。","Keep your original account and conversations."),20,110,336,29,10,false,"muted");
        ActionButton(a,Language.T("启动主 Codex","Launch primary"),20,177,338,42,()=>OpenOfficial(),"secondary");
        Mark(b,Language.T("API 路由","API ROUTE"),20,18,347,27,9,true,"accent");
        Mark(b,Language.T("路由 Codex","Routed Codex"),20,58,348,43,20,true,"ink");
        homeRoutes.SetBounds(20,109,350,29);homeRoutes.DropDownStyle=ComboBoxStyle.DropDownList;
        homeRoutes.FlatStyle=FlatStyle.Flat;homeRoutes.AccessibleName=Language.T("选择启动路由","Choose a route to launch");b.Controls.Add(homeRoutes);
        Bind(()=>{homeRoutes.BackColor=Canvas;homeRoutes.ForeColor=Ink;});
        homeRoutes.SelectedIndexChanged+=(o,e)=>{if(!loading && homeRoutes.SelectedItem is Route)ChooseSaved((Route)homeRoutes.SelectedItem);};
        homeModel.SetBounds(20,140,350,25);homeModel.AutoEllipsis=true;b.Controls.Add(homeModel);Bind(()=>homeModel.ForeColor=Muted);
        launch=ActionButton(b,Language.T("启动路由 Codex","Launch routed Codex"),20,177,350,42,()=>{if(selected==null)ShowTab(1);else StartRoute(false);},"primary");
    }
    void Entry(Control p,TextBox control,string label,int x,int y,int w,int h,bool mono=false){
        var border=Surface(p,x,y,w,h,"surface");
        Bind(()=>border.BackColor=Border);
        var inside=Surface(border,1,1,w-2,h-2,"canvas");
        control.BorderStyle=BorderStyle.None;control.AccessibleName=label;
        control.SetBounds(10,7,w-22,h-14);
        if(mono)control.Font=new Font("Consolas",11);
        inside.Controls.Add(control);
        Bind(()=>{control.BackColor=Canvas;control.ForeColor=Ink;});
    }
    void BuildRoutes(){
        var pg=pages[1];
        var routes=Surface(pg,0,0,160,509,"canvas");
        Rule(pg,160,0,1,509);
        Mark(routes,Language.T("我的路由","My routes"),14,19,133,32,12,true,"ink");
        list.SetBounds(9,61,142,339);list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;
        list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=38;list.AccessibleName=Language.T("路由列表","Route list");
        routes.Controls.Add(list);
        Bind(()=>{list.BackColor=Canvas;list.ForeColor=Ink;});
        list.DrawItem+=(o,e)=>{
            if(e.Index<0||e.Index>=list.Items.Count)return;
            bool active=(e.State&DrawItemState.Selected)!=0;
            using(var bg=new SolidBrush(active?Pale:Canvas))e.Graphics.FillRectangle(bg,e.Bounds);
            if(active)using(var brush=new SolidBrush(Green))e.Graphics.FillRectangle(brush,e.Bounds.X,e.Bounds.Y+7,3,e.Bounds.Height-14);
            Rectangle t=new Rectangle(e.Bounds.X+10,e.Bounds.Y,e.Bounds.Width-16,e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,t,active?Green:Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
        };
        list.SelectedIndexChanged+=(o,e)=>{if(!loading && list.SelectedItem is Route)ChooseSaved((Route)list.SelectedItem);};
        ActionButton(routes,Language.T("＋ 新建路由","+ New route"),13,424,132,36,()=>NewRoute(),"secondary");
        var body=Surface(pg,161,0,698,453,"canvas");
        routeHeading=Mark(body,Language.T("路由设置","Routes"),23,16,647,39,22,true,"ink");routeHeading.AutoEllipsis=true;
        var form=Surface(body,23,73,650,205,"surface");
        Mark(form,Language.T("连接信息","Connection"),16,7,620,30,12,true,"ink");Rule(form,0,41,650,1);
        Mark(form,Language.T("路由名称","Route name"),17,49,103,32,10,false,"ink");
        Entry(form,name,Language.T("路由名称","Route name"),122,50,510,30);
        Mark(form,Language.T("API 地址","API URL"),17,86,103,32,10,false,"ink");
        Entry(form,url,Language.T("API 地址","API URL"),122,87,510,30,true);
        Mark(form,Language.T("模型","Model"),17,123,103,32,10,false,"ink");
        Entry(form,model,Language.T("模型 ID","Model ID"),122,124,398,30,true);
        fetch=ActionButton(form,Language.T("拉取模型","Get models"),535,123,98,32,()=>FetchModels(),"quiet");
        Rule(form,17,161,617,1);
        Mark(form,Language.T("API 密钥","API key"),17,167,103,30,10,true,"ink");
        keyStatus=Mark(form,Language.T("未设置密钥","No key saved"),122,168,350,29,10,false,"muted");
        manageKey=ActionButton(form,Language.T("设置密钥","Set key"),536,166,96,31,()=>ManageKey(),"secondary");
        var expander=Surface(body,23,290,650,43,"surface");
        advancedToggle=ActionButton(expander,Language.T("▸  高级设置","▸  Advanced"),12,6,625,31,()=>SetAdvanced(!expanded),"secondary");
        advancedToggle.AccessibleName=Language.T("高级设置","Advanced");
        advancedToggle.FlatStyle=FlatStyle.Flat;advancedToggle.TextAlign=ContentAlignment.MiddleLeft;advancedToggle.Padding=new Padding(4,0,0,0);
        Bind(()=>{advancedToggle.FlatAppearance.BorderSize=0;advancedToggle.BackColor=White;});
        advanced=Surface(body,23,334,650,114,"surface");
        Rule(advanced,0,0,650,1);
        Mark(advanced,Language.T("上下文窗口","Context window"),16,5,172,21,9,false,"muted");
        Mark(advanced,Language.T("自动压缩阈值","Auto-compaction"),210,5,178,21,9,false,"muted");
        Mark(advanced,Language.T("推理强度","Reasoning effort"),419,5,199,21,9,false,"muted");
        Entry(advanced,context,Language.T("上下文窗口","Context window"),16,28,175,29);
        Entry(advanced,compact,Language.T("自动压缩阈值","Auto-compaction"),210,28,175,29);
        effort.SetBounds(419,28,212,29);effort.DropDownStyle=ComboBoxStyle.DropDownList;effort.FlatStyle=FlatStyle.Flat;effort.AccessibleName=Language.T("推理强度","Reasoning effort");
        effort.Items.AddRange(new object[]{Language.T("跟随模型","Model default"),"minimal","low","medium","high","xhigh"});advanced.Controls.Add(effort);
        Bind(()=>{effort.BackColor=Canvas;effort.ForeColor=Ink;});
        string[] presetNames={Language.T("默认","Default"),"64K","128K","256K","512K","1M"};
        int[] values={0,64000,128000,256000,512000,1000000};
        for(int i=0;i<values.Length;i++){int k=values[i];ActionButton(advanced,presetNames[i],16+i*65,65,61,27,()=>Preset(k),"secondary");}
        compactHint.SetBounds(418,61,213,42);compactHint.Font=new Font(Font.FontFamily,8.5f);advanced.Controls.Add(compactHint);Bind(()=>compactHint.ForeColor=Muted);
        SetAdvanced(false);
        var foot=Surface(pg,161,455,698,54,"canvas");
        Rule(foot,0,0,698,1);
        probe=ActionButton(foot,Language.T("测连接","Check URL"),318,10,96,35,()=>Test(false),"secondary");
        verify=ActionButton(foot,Language.T("验证模型","Test model"),425,10,104,35,()=>Test(true),"secondary");
        ActionButton(foot,Language.T("保存路由","Save route"),541,10,132,35,()=>SaveRoute(),"primary");
    }
    void SetAdvanced(bool show){
        expanded=show;
        advanced.Visible=show;
        advancedToggle.Text=show?Language.T("▾  高级设置","▾  Advanced"):Language.T("▸  高级设置","▸  Advanced");
    }
    void BuildStorage(){
        var pg=pages[2];
        Mark(pg,Language.T("本地数据","Local data"),32,27,760,48,24,true,"ink");
        var box=Surface(pg,32,109,794,229,"surface");
        Mark(box,Language.T("当前路由目录","Current route folder"),18,15,742,27,12,true,"ink");
        loc.ReadOnly=true;Entry(box,loc,Language.T("当前路由目录","Current route folder"),19,58,752,36);
        routePath.SetBounds(19,102,752,26);box.Controls.Add(routePath);Bind(()=>routePath.ForeColor=Muted);
        ActionButton(box,Language.T("打开目录","Open folder"),19,146,105,36,()=>OpenStorage(),"primary");
        ActionButton(box,Language.T("更改位置","Change location"),136,146,105,36,()=>ChangeStorage(),"secondary");
        Mark(box,Language.T("更改位置不移动旧资料；切回原目录即可找回旧对话。","Changing location leaves old files in place. Switch back to find previous chats."),19,191,751,25,10,false,"muted");
    }
    void BuildAbout(){
        var pg=pages[3];
        Mark(pg,Language.T("关于神都猫","About ShenduCat"),32,28,792,48,22,true,"ink");
        Mark(pg,Language.T("Codex 多开工具  v1.2","Codex Multi-Open v1.2"),33,81,789,27,11,false,"muted");
        var box=Surface(pg,32,135,794,150,"surface");
        Mark(box,Language.T("QQ 讨论群","QQ discussion group"),20,17,741,27,11,true,"ink");
        Mark(box,GroupNo,20,49,340,44,19,true,"ink");
        ActionButton(box,Language.T("复制群号","Copy group ID"),650,52,120,33,()=>{Clipboard.SetText(GroupNo);status.Text=Language.T("已复制 QQ 群号 ","Copied QQ group ID ")+GroupNo+"。";},"secondary");
        Mark(box,Language.T("本工具不替代原版 Codex，也不会同步不同路由的对话。","This launcher does not replace Codex or sync chats between routes."),20,103,749,29,10,false,"muted");
    }
    static int SuggestedCompact(int n){return n<2?0:Math.Min(n-1,Math.Max(1,(int)((long)n*9/10)));}
    void Preset(int n){compactManual=false;context.Text=n>0?n.ToString():"";ApplySuggestion();}
    void ApplySuggestion(){
        int n;
        bool good=Int32.TryParse(context.Text.Trim(),out n)&&n>0;
        int v=good?SuggestedCompact(n):0;
        autoWrite=true;
        try{compact.Text=v>0?v.ToString():"";}finally{autoWrite=false;}
        UpdateCompactHint();
    }
    void UpdateCompactHint(){
        compactHint.Text=compactManual?Language.T("已用手填阈值；选档位恢复建议。","Custom threshold. Pick a preset to reset."):Language.T("建议为窗口的 90%，可手动修改。","Suggested: 90% of context, editable.");
    }
    bool Dirty(){
        string x=selected==null?"":selected.Name,y=selected==null?"":selected.Url,z=selected==null?"":selected.Model;
        int c=selected==null?0:selected.Context,k=selected==null?0:selected.Compact;
        string e=selected==null?"":selected.Effort??"";
        return name.Text.Trim()!=x||url.Text.Trim().TrimEnd('/')!=y||model.Text.Trim()!=z||
            context.Text.Trim()!=(c>0?c.ToString():"")||compact.Text.Trim()!=(k>0?k.ToString():"")||
            (effort.SelectedIndex>0?(string)effort.SelectedItem:"")!=e;
    }
    bool CanSwitch(){return !Dirty()||MessageBox.Show(this,Language.T("当前路由有没保存的改动。放弃改动并切换？","Discard unsaved changes and switch routes?"),Language.T("切换路由","Switch route"),MessageBoxButtons.OKCancel)==DialogResult.OK;}
    void ChooseSaved(Route r){
        if(r==selected)return;
        if(!CanSwitch()){loading=true;list.SelectedItem=selected;homeRoutes.SelectedItem=selected;loading=false;return;}
        SelectRoute(r,true);
    }
    void RefreshList(Route item){
        loading=true;
        list.Items.Clear();homeRoutes.Items.Clear();
        foreach(Route r in data.Routes){list.Items.Add(r);homeRoutes.Items.Add(r);}
        loading=false;
        SelectRoute(item,false);
    }
    void SelectRoute(Route r,bool persist){
        loading=true;
        try{
            routeRevision++;
            selected=r;data.Selected=r==null?null:r.Id; routeHeading.Text=r==null?Language.T("新建路由","New route"):r.Name;
            list.SelectedItem=r;homeRoutes.SelectedItem=r;
            name.Text=r==null?"":r.Name;
            url.Text=r==null?"":r.Url;
            model.Text=r==null?"":r.Model;
            context.Text=r!=null&&r.Context>0?r.Context.ToString():"";
            compact.Text=r!=null&&r.Compact>0?r.Compact.ToString():"";
            compactManual=r!=null&&r.Compact>0&&r.Compact!=SuggestedCompact(r.Context);
            int i=r!=null?effort.Items.IndexOf(r.Effort??""):-1;effort.SelectedIndex=i>0?i:0;
            loc.Text=Language.Demo?@"%LOCALAPPDATA%\ShenduCat\CodexMultiOpen\ShenduCatCodexProfiles\work-route":r==null?data.Storage:Profiles.RouteDir(data.Storage,r);
            routePath.Text=r==null?Language.T("数据根目录","Data root"):Language.T("含 codex-home（配置和对话）与 desktop-data（窗口数据）","Includes codex-home (config and chats) and desktop-data (window data)");
            UpdateKeyState();
            launch.Text=r==null?Language.T("去新建路由","Add a route"):Language.T("启动路由 Codex","Launch routed Codex");
            UpdateCompactHint();
            if(persist&&!Language.Demo)Profiles.Save(data);
        }finally{loading=false;}
    }
    void NewRoute(){if(!CanSwitch())return;RefreshList(null);status.Text=Language.T("填好后点保存；新路由不会借用已有对话。","Save the new route when ready. Existing chats are not carried over.");name.Focus();}
    static int Count(string value){
        if(String.IsNullOrWhiteSpace(value))return 0;
        int n;
        if(!Int32.TryParse(value.Trim(),out n)||n<=0)throw new InvalidOperationException(Language.T("令牌数请填正整数，或留空。","Enter a positive token count or leave it blank."));
        return n;
    }
    Route Draft(){
        var r=new Route{Name=name.Text.Trim(),Url=url.Text.Trim().TrimEnd('/'),Model=model.Text.Trim(),Context=Count(context.Text),Compact=Count(compact.Text),Effort=effort.SelectedIndex>0?(string)effort.SelectedItem:""};
        Profiles.Check(r);
        return r;
    }
    bool PreviewOnly(){
        if(!Language.Demo)return false;
        status.Text=Language.T("截图演示，不会调用服务或改动本机数据。","Screenshot preview: no service is called and no local data is changed.");
        return true;
    }
    Route SaveRoute(){if(PreviewOnly())return null;
        Route r=Profiles.EditRoute(selected,Draft());
        if(selected!=null && r.Id!=selected.Id){
            if(MessageBox.Show(this,Language.T("供应商地址变了。为保护旧对话，会保留原路由并新建一个路由。继续？","This changes the gateway origin. Create a new route and keep the old chats separate?"),Language.T("新供应商","New gateway"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return null;
            if(r.Name==selected.Name)r.Name=(r.Name.Length>32?r.Name.Substring(0,32):r.Name)+Language.T(" 新"," (new)");
        }
        if(selected!=null && r.Id==selected.Id)data.Routes[data.Routes.IndexOf(selected)]=r;
        else data.Routes.Add(r);
        data.Selected=r.Id;
        Profiles.Save(data);RefreshList(r);status.Text=Language.T("已保存。不会改动主 Codex。","Route saved. Primary Codex was not changed.");
        return r;
    }
    void OpenOfficial(){if(PreviewOnly())return;
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        Process.Start(new ProcessStartInfo(exe,@"shell:AppsFolder\"+Package){UseShellExecute=true});
    }
    void OpenStorage(){if(PreviewOnly())return;
        string path=selected==null?Profiles.OpenRoot(data.Storage):Profiles.Prepare(data.Storage,selected,false);
        Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true});
    }
    void ChangeStorage(){if(PreviewOnly())return;
        using(var picker=new FolderBrowserDialog{Description=Language.T("选择本机父目录，将使用它下面的 ShenduCatCodexProfiles 子目录。旧数据不会移动。","Choose a local parent folder. ShenduCatCodexProfiles will be created inside it. Existing data is not moved."),ShowNewFolderButton=true}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string target=Path.GetFileName(picker.SelectedPath).Equals(Profiles.Folder,StringComparison.OrdinalIgnoreCase)?picker.SelectedPath:Path.Combine(picker.SelectedPath,Profiles.Folder);
            if(String.Equals(data.Storage,target,StringComparison.OrdinalIgnoreCase))return;
            string newRoot=Profiles.OpenRoot(target);
            data.Storage=newRoot;Profiles.Save(data);SelectRoute(selected,false);
            status.Text=Language.T("数据位置已切换。原目录不动；切回原目录可继续使用旧对话。","Storage switched. Previous data stays in its original folder.");
        }
    }
    static string Args(string s){return "\""+s+"\"";}
    void StartRoute(bool smoke){if(PreviewOnly())return;
        if(selected==null)throw new InvalidOperationException(Language.T("请先保存一条路由。","Save a route first."));
        Route r=Draft();
        if(r.Name!=selected.Name || r.Url!=selected.Url || r.Model!=selected.Model || r.Context!=selected.Context || r.Compact!=selected.Compact || r.Effort!=selected.Effort)
            throw new InvalidOperationException(Language.T("先保存改动，再启动该路由。","Save your changes before launching this route."));
        string dir=Profiles.Prepare(data.Storage,selected,false);
        string ps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"System32\WindowsPowerShell\v1.0\powershell.exe");
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Launch-Route.ps1");
        if(!File.Exists(path))throw new InvalidOperationException(Language.T("找不到启动脚本，请保留软件目录内的全部文件。","Launcher script missing. Keep all release files in the same folder."));
        Profiles.Prepare(data.Storage,selected,true);
        string arg="-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "+Args(path)+" -ProfileDir "+Args(dir)+(smoke?" -Probe":"")+(Language.English?" -English":"");
        Process.Start(new ProcessStartInfo(ps,arg){UseShellExecute=false,CreateNoWindow=true});
        status.Text=Credentials.Has(selected)?Language.T("正在用已保存的密钥启动这条路由。","Launching this route with its saved key."):Language.T("未设密钥。可临时输入，也可以在路由设置里保存。","No key saved. Enter it for this session, or save it under Routes.");
    }
    void UpdateKeyState(){
        bool has=Language.Demo?selected!=null:Credentials.Has(selected);
        keyStatus.Text=selected==null?Language.T("保存路由后可设置","Save the route first"):has?Language.T("已加密保存","Encrypted on this PC"):Language.T("未设置密钥","No key saved");
        manageKey.Text=has?Language.T("更换密钥","Replace key"):Language.T("设置密钥","Set key");
        manageKey.Enabled=selected!=null;
        homeModel.Text=selected==null?Language.T("还没有选中的路由","No route selected"):Language.T("模型  ·  ","Model: ")+selected.Model+(has?Language.T("  /  已存密钥","  /  Key saved"):"");
    }
    string SavedFor(string address){
        return selected!=null && String.Equals(Profiles.Address(address).Authority,Profiles.Address(selected.Url).Authority,StringComparison.OrdinalIgnoreCase)?Credentials.Read(selected):null;
    }
    void ManageKey(){if(PreviewOnly())return;
        Route r=selected;
        if(r==null)throw new InvalidOperationException(Language.T("先保存这条路由，再保存密钥。","Save this route before adding a key."));
        if(Dirty())throw new InvalidOperationException(Language.T("请先保存当前路由设置，再设定密钥。","Save the route settings before changing its key."));
        bool has=Credentials.Has(r);
        using(var form=new Form{Text=Language.T("API 密钥","API key"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            Font=Font,ClientSize=new Size(489,171),BackColor=White,MaximizeBox=false,MinimizeBox=false}){
            var note=new Label{Text=r.Name+"  ·  "+Profiles.Address(r.Url).Authority,Left=15,Top=13,Width=459,Height=27,ForeColor=Ink};
            var info=new Label{Text=has?Language.T("已加密保存。输入新密钥可替换；不会显示旧值。","Key encrypted. Enter a new one to replace it; the old key is not shown."):Language.T("用当前 Windows 账号加密保存，不写入配置或源码。","Encrypted for your Windows user. Never written to config or source."),Left=15,Top=44,Width=459,Height=23,ForeColor=Muted};
            var key=new TextBox{Left=15,Top=75,Width=458,UseSystemPasswordChar=true,AccessibleName=Language.T("API 密钥输入框","API key input"),MaxLength=4096};
            var save=new Button{Text=has?Language.T("替换密钥","Replace key"):Language.T("保存密钥","Save key"),Left=259,Top=119,Width=102,Height=35,DialogResult=DialogResult.OK};
            var cancel=new Button{Text=Language.T("取消","Cancel"),Left=373,Top=119,Width=100,Height=35,DialogResult=DialogResult.Cancel};
            var forget=new Button{Text=Language.T("移除密钥","Remove key"),Left=15,Top=119,Width=101,Height=35,Visible=has};
            forget.Click+=(s,e)=>{
                if(MessageBox.Show(form,Language.T("只移除这个路由保存的密钥，不删除配置或对话。继续？","Remove only this saved key? Route settings and chats will remain."),Language.T("移除密钥","Remove key"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                try{Credentials.Forget(r);UpdateKeyState();status.Text=Language.T("已移除这条路由的密钥。","The saved key was removed.");form.DialogResult=DialogResult.Cancel;}
                catch(Exception ex){MessageBox.Show(form,ex.Message,Language.T("未能移除密钥","Could not remove key"));}
            };
            form.Controls.AddRange(new Control[]{note,info,key,save,cancel,forget});
            form.AcceptButton=save;form.CancelButton=cancel;form.ActiveControl=key;StyleDialog(form,true);
            if(form.ShowDialog(this)==DialogResult.OK){
                string value=key.Text.Trim();
                key.Clear();
                Credentials.Save(r,value);
                UpdateKeyState();
                status.Text=Language.T("密钥已保存。以后启动这条路由不用再输入。","Key saved. This route will reuse it on launch.");
            }
        }
    }
    class Catalog {
        public int Http;
        public string[] Models;
    }
    static async Task<Catalog> RequestModels(HttpClient client, string raw, string key){
        Profiles.Address(raw);
        using(var req=new HttpRequestMessage(HttpMethod.Get,raw.TrimEnd('/')+"/models")){
            if(!String.IsNullOrWhiteSpace(key))req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
            req.Headers.Accept.ParseAdd("application/json");
            using(var resp=await client.SendAsync(req).ConfigureAwait(false)){
                int code=(int)resp.StatusCode;
                if(!resp.IsSuccessStatusCode)return new Catalog{Http=code,Models=new string[0]};
                var payload=new JavaScriptSerializer().DeserializeObject(await resp.Content.ReadAsStringAsync().ConfigureAwait(false)) as Dictionary<string,object>;
                object rawRows;
                var rows=payload!=null && payload.TryGetValue("data",out rawRows)?rawRows as object[]:null;
                if(rows==null)throw new InvalidOperationException(Language.T("网关未返回标准模型列表。可以手填模型 ID。","The gateway did not return a standard catalog. Enter a model ID manually."));
                var ids=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(object o in rows){
                    var row=o as Dictionary<string,object>;
                    object idValue;
                    string id=row!=null && row.TryGetValue("id",out idValue)?idValue as string:null;
                    if(id!=null && Regex.IsMatch(id,@"^[a-zA-Z0-9._:/-]{1,100}$"))ids.Add(id);
                    if(ids.Count>=5000)break;
                }
                return new Catalog{Http=code,Models=ids.ToArray()};
            }
        }
    }
    sealed class CatalogFixture : HttpMessageHandler {
        public int Calls;
        public Uri LastUrl;
        public string LastAuth;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,System.Threading.CancellationToken ct){
            if(req.Method!=HttpMethod.Get)throw new InvalidOperationException("Fixture requires GET");
            Calls++; LastUrl=req.RequestUri; LastAuth=req.Headers.Authorization==null?null:req.Headers.Authorization.Parameter;
            if(LastAuth==null)return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"data\":[{\"id\":\"b-model\"},{\"id\":\"a-model\"},{\"id\":\"a-model\"},{\"id\":\"bad id\"},{\"not_id\":\"ignore\"}]}")});
        }
    }
    async void FetchModels(){if(PreviewOnly())return;
        if(catalogBusy)return;
        string address=url.Text.Trim().TrimEnd('/');
        int rev=routeRevision;
        Action EnsureCurrent=()=>{if(IsDisposed || rev!=routeRevision || url.Text.Trim().TrimEnd('/')!=address || currentTab!=1)throw new OperationCanceledException();};
        try{
            Uri origin=Profiles.Address(address);
            catalogBusy=true;
            fetch.Enabled=false;
            status.Text=Language.T("正在从 ","Reading models from ")+origin.Authority+Language.T(" 读取模型列表…","…");
            using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
            using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024}){
                Catalog r=await RequestModels(client,address,null);
                EnsureCurrent();
                if(r.Http==401||r.Http==403){
                    string key=SavedFor(address);
                    if(String.IsNullOrWhiteSpace(key))key=AskKey(this,origin.Authority,true);
                    if(String.IsNullOrWhiteSpace(key)){status.Text=Language.T("已取消。仍可手填模型 ID。","Canceled. You can still enter a model ID.");return;}
                    r=await RequestModels(client,address,key);
                    EnsureCurrent();
                }
                if(r.Http<200||r.Http>=300){
                    status.Text=(r.Http>=300&&r.Http<400)?Language.T("网关要求跳转，未转发密钥。请用最终 HTTPS 地址。","Redirect blocked. Use the final HTTPS URL. No key was forwarded."):
                        Language.T("模型列表不可用（HTTP ","Model list unavailable (HTTP ")+r.Http+Language.T("）。可直接手填模型 ID。","). Enter a model ID manually.");return;
                }
                if(r.Models.Length==0){status.Text=Language.T("网关没有返回可选模型；可直接手填。","No selectable models returned. You can enter one manually.");return;}
                string chosen=PickModel(r.Models,origin.Authority);
                if(chosen!=null){model.Text=chosen;status.Text=Language.T("已选 ","Selected ")+chosen+Language.T("。点「保存路由」应用。",". Click Save route to apply.");}
                else status.Text=Language.T("未更改模型。","The model was not changed.");
            }
        }catch(TaskCanceledException){if(!IsDisposed)status.Text=Language.T("读取模型列表超时。仍可手填。","Model catalog timed out. You can enter an ID manually.");}
        catch(OperationCanceledException){}
        catch(HttpRequestException){if(!IsDisposed)status.Text=Language.T("未能连接模型目录。仍可手填。","Could not connect to the model catalog. You can enter an ID manually.");}
        catch(InvalidOperationException e){if(!IsDisposed)status.Text=e.Message;}
        catch{if(!IsDisposed)status.Text=Language.T("未能读取模型列表，可继续手填。","Could not read the catalog. Enter a model ID manually.");}
        finally{catalogBusy=false;if(!IsDisposed)fetch.Enabled=true;}
    }
    string PickModel(string[] items,string host){
       using(var f=new Form{Text=Language.T("选择模型","Select a model"),StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(550,406),Font=Font,BackColor=Canvas,MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}){
           var hint=new Label{Text=host+"  ·  "+items.Length+Language.T(" 个模型"," models"),Left=15,Top=13,Width=510,Height=25,ForeColor=Muted};
           var search=new TextBox{Left=15,Top=46,Width=518,AccessibleName=Language.T("搜索模型","Search models")};
           var lb=new ListBox{Left=15,Top=82,Width=518,Height=252,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
           var choose=new Button{Text=Language.T("选择","Select"),DialogResult=DialogResult.OK,Left=344,Top=350,Width=89,Height=38};
           var cancel=new Button{Text=Language.T("取消","Cancel"),DialogResult=DialogResult.Cancel,Left=445,Top=350,Width=89,Height=38};
           string original=model.Text.Trim();
           Action fill=()=>{lb.BeginUpdate();lb.Items.Clear();foreach(string id in items.Where(id=>id.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0))lb.Items.Add(id);
               if(lb.Items.Contains(original))lb.SelectedItem=original;else if(lb.Items.Count>0)lb.SelectedIndex=0;lb.EndUpdate();choose.Enabled=lb.SelectedIndex>=0;};
           search.TextChanged+=(s,e)=>fill();
           lb.SelectedIndexChanged+=(s,e)=>choose.Enabled=lb.SelectedIndex>=0;
           lb.DoubleClick+=(s,e)=>{if(lb.SelectedIndex>=0)f.DialogResult=DialogResult.OK;};
           f.Controls.AddRange(new Control[]{hint,search,lb,choose,cancel});f.AcceptButton=choose;f.CancelButton=cancel;f.ActiveControl=search;StyleDialog(f,true);fill();
           return f.ShowDialog(this)==DialogResult.OK?lb.SelectedItem as string:null;
       }
    }
    static string AskKey(IWin32Window owner,string host,bool listOnly=false){
        using(var f=new Form{Text=listOnly?Language.T("拉取模型列表","Get model list"):Language.T("验证模型","Test model"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(459,123),MaximizeBox=false,MinimizeBox=false}){
            var note=new Label{Left=12,Top=10,Width=435,Height=38,Text=listOnly?Language.T("只向 ","Query ")+host+Language.T(" 查询模型列表。密钥不保存。"," for its model list only. This key is not saved."):Language.T("仅发送一条测试消息到 ","Send one test prompt to ")+host+Language.T("，可能计费。密钥不保存。",". Charges may apply. This key is not saved.")};
            var key=new TextBox{Left=12,Top=46,Width=435,UseSystemPasswordChar=true};
            var ok=new Button{Text=listOnly?Language.T("拉取","Fetch"):Language.T("验证","Test"),Left=269,Top=80,Width=86,DialogResult=DialogResult.OK};
            var cancel=new Button{Text=Language.T("取消","Cancel"),Left=362,Top=80,Width=86,DialogResult=DialogResult.Cancel};
            f.Controls.AddRange(new Control[]{note,key,ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;f.ActiveControl=key;StyleDialog(f,true);
            return f.ShowDialog(owner)==DialogResult.OK?key.Text.Trim():null;
        }
    }
    static async Task<string> Check(Route r,string key){
        using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
        using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=1024*1024})
        using(var req=new HttpRequestMessage(HttpMethod.Post,r.Url.TrimEnd('/')+"/responses")){
            bool auth=!String.IsNullOrEmpty(key);
            string body="{}";
            if(auth){
                req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
                body=new JavaScriptSerializer().Serialize(new {model=r.Model,input="Reply with OK only. Connectivity check.",max_output_tokens=64,store=false});
            }
            req.Content=new StringContent(body,Encoding.UTF8,"application/json");
            using(var resp=await client.SendAsync(req)){
                int code=(int)resp.StatusCode;
                if(code>=300 && code<400)return Language.T("接口重定向；未转发密钥。请填最终 HTTPS 地址。","Redirect blocked. Use the final HTTPS URL. No key was forwarded.");
                if(!auth && (code==401 || code==403))return Language.T("HTTPS 已通（HTTP ","HTTPS reachable (HTTP ")+code+Language.T("），接口要求鉴权。尚未验证模型。","). Authentication required; model not tested.");
                if(!resp.IsSuccessStatusCode)return Language.T("接口返回 HTTP ","The endpoint returned HTTP ")+code+Language.T("；未验证模型。","; model not tested.");
                if(!auth)return Language.T("接口可访问（HTTP ","Endpoint reachable (HTTP ")+code+Language.T("）。尚未验证模型。","). Model not tested.");
                var obj=new JavaScriptSerializer().DeserializeObject(await resp.Content.ReadAsStringAsync()) as Dictionary<string,object>;
                return obj!=null && obj.ContainsKey("status") && Convert.ToString(obj["status"])=="completed" && obj.ContainsKey("output")
                     ?Language.T("测试模型返回完成。原版 Codex 内的对话需另测。","Test response completed. Verify an actual turn in the Codex app separately."):Language.T("API 已响应，但未确认模型完成。","The API replied, but model completion was not verified.");
            }
        }
    }
    async void Test(bool auth){if(PreviewOnly())return;
        if(busy)return;
        try{
            Route r=Draft();
            string key=null;
            if(auth){
                key=SavedFor(r.Url);
                if(key!=null){
                    if(MessageBox.Show(this,Language.T("使用已保存的密钥，仅向 ","Use the saved key to send one test prompt to ")+Profiles.Address(r.Url).Authority+Language.T(" 发送一条测试消息，可能计费。继续？",". Charges may apply. Continue?"),
                       Language.T("验证模型","Test model"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                }else key=AskKey(this,Profiles.Address(r.Url).Authority);
            }
            if(auth && String.IsNullOrEmpty(key))return;
            probe.Enabled=verify.Enabled=false;busy=true;
            status.Text=Language.T("正在测试这条路由…","Testing this route…");
            status.Text=r.Name+" · "+await Check(r,key);
        }catch(TaskCanceledException){status.Text=Language.T("连接超时。","Connection timed out.");}catch(HttpRequestException){status.Text=Language.T("请求失败，请检查地址、证书和网络。","The request failed. Check the URL, certificate, and network.");}
        catch(InvalidOperationException e){status.Text=e.Message;}catch{status.Text=Language.T("未能确认 API 响应。","Could not verify the API response.");}
        finally{busy=false;probe.Enabled=verify.Enabled=true;}
    }
}