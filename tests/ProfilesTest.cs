using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class UserError : Exception { public UserError(string message) : base(message) {} }
class Daily { public string startDate; public long tokens,observed; }
class ProfileSnapshot
{
    public string userId, email, workspaceId, workspace = "Personal", plan = "plus";
    public long? lifetimeTokens;
    public RateWindow[] limits;
    public Daily[] dailyUsageBuckets = { new Daily { startDate = "2026-10-10", tokens = 4 } };
}

// Compiled instead of the real CLI client. No browser or account access.
sealed class CodexClient : IDisposable
{
    public static readonly Dictionary<string,ProfileSnapshot> Data = new Dictionary<string,ProfileSnapshot>();
    public static ProfileSnapshot Next;
    public static ProfileSnapshot Other;
    public Task<string[]> OtherWorkspaces(ProfileSnapshot current,CancellationToken ct) {
        return Task.FromResult(new[]{Other.workspace});
    }
    public Task<ProfileSnapshot> SelectWorkspace(int index,CancellationToken ct) {
        if(index!=0) throw new Exception("Invalid choice");
        Data[key]=Other;
        return Task.FromResult(Other);
    }
    public static int LocalLogouts, ManagedLogouts;
    readonly string key;
    public CodexClient(string exe, string home) { key = home == null ? "pc" : Path.GetFileName(home); }
    public static bool FailUsage;
    public static int Switches;
    public static string LaunchHome,LaunchFolder;
    public Task<ProfileSnapshot> CheckLogin(CancellationToken ct) { return Read(ct); }
    public static string DesktopHome;
    public static void LaunchDesktop(string home) { DesktopHome=home; }
    public static void LaunchCli(string exe,string home,string folder)
    {
        LaunchHome=home;
        LaunchFolder=folder;
    }
    public Task<CliSession[]> Sessions(bool add,CancellationToken ct) {
        if(key!="pc") throw new Exception("Wrong Codex session");
        return Task.FromResult(new[]{
            new CliSession {session="private-login",user="private-user",label="Old",account="old",active=true,canAdd=true,workspaceKind="personal"},
            new CliSession {session="other-login",label="New",account="new",workspaceKind="workspace"},
            new CliSession {session="blocked-login",label="Blocked",account="blocked",disabled=true,workspaceKind="private-user"}
        });
    }
    public Task<ProfileSnapshot> Activate(CliSession choice,CancellationToken ct) {
        if(key!="pc" || choice.session!="other-login" || choice.account!="new")
            throw new Exception("Wrong selection");
        Switches++;
        Data[key]=Next;
        return Task.FromResult(Next);
    }
    public Task<ProfileSnapshot> Login(CancellationToken ct)
    {
        Data.Add(key, Next);
        return Task.FromResult(new ProfileSnapshot { userId=Next.userId, email=Next.email,
            workspaceId=Next.workspaceId, workspace=Next.workspace, plan=Next.plan });
    }
    public Task Logout(CancellationToken ct)
    {
        if (key == "pc") LocalLogouts++; else ManagedLogouts++;
        return Task.CompletedTask;
    }
    public Task<ProfileSnapshot> Read(CancellationToken ct)
    {
        if (FailUsage || Data[key] == null) throw new UserError("Offline");
        return Task.FromResult(Data[key]);
    }
    public void Dispose() {}
}

class ProfilesTest
{
    class Row
    {
        public string id { get; set; }
        public string key { get; set; }
        public string chatKey { get; set; }
        public string label { get; set; }
        public string kind { get; set; }
        public Daily[] days { get; set; }
        public RateWindow[] limits { get; set; }
        public string tokens { get; set; }
        public string error { get; set; }
        public long updated { get; set; }
        public bool duplicate { get; set; }
    }
    static string root;
    static Row[] Run(string action, string id = null, Profiles store=null)
    {
        var data = (store??new Profiles(root)).Run(action,id,CancellationToken.None).GetAwaiter().GetResult();
        var json = new JavaScriptSerializer();
        var response=json.Serialize(data);
        Check(!response.Contains("private-login") && !response.Contains("private-user"),"no session IDs in bridge");
        return json.Deserialize<Row[]>(response);
    }
    static ProfileSnapshot User(string name,long count,string workspace="Personal",string plan="plus",string workspaceId=null)
    {
        return new ProfileSnapshot { userId=name, email=name+"@example.invalid", lifetimeTokens=count,
            workspace=workspace, plan=plan, workspaceId=workspaceId };
    }
    static long Sum(Row[] rows)
    {
        return rows.Where(r=>!r.duplicate && r.tokens!=null).Sum(r=>Int64.Parse(r.tokens));
    }
    static void Check(bool ok,string eventName)
    {
        if (!ok) throw new Exception("Failed: " + eventName);
    }
    static void CheckChatDesktop(string folder)
    {
        var alias=Path.Combine(root,"Test Desktop","chatgpt-desktop.exe");
        var legacy=Directory.CreateDirectory(Path.Combine(folder,"msedge")).FullName;
        File.WriteAllText(Path.Combine(legacy,"marker"),"unchanged");
        try { ChatWindows.StartInfo(folder,alias); throw new Exception("Missing desktop app accepted"); }
        catch(UserError e) { Check(e.Message.Contains("Microsoft Store"),"desktop installation help"); }
        Directory.CreateDirectory(Path.GetDirectoryName(alias));
        File.WriteAllBytes(alias,new byte[0]);
        var first=ChatWindows.StartInfo(folder,alias);
        var home=Path.Combine(folder,"Native");
        var data=Path.Combine(home,"Desktop");
        Check(!first.UseShellExecute && first.FileName==alias && first.Arguments=="--user-data-dir=\""+data+"\"" &&
            first.EnvironmentVariables["CODEX_HOME"]==home && first.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]==data &&
            Directory.Exists(data),"ChatGPT uses the Windows app and dedicated profile folders");
        var config=Path.Combine(home,"config.toml");
        File.WriteAllText(config,"# existing settings");
        Check(ChatWindows.StartInfo(folder,alias).Arguments==first.Arguments &&
            File.ReadAllText(config)=="# existing settings" && File.ReadAllText(Path.Combine(legacy,"marker"))=="unchanged",
            "reopen preserves desktop settings and leaves browser data untouched");
        Console.WriteLine("PASS ChatGPT desktop launch, persistent profile and missing app guard");
    }
    static void Main()
    {
        root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        // Satisfy executable discovery even on machines without the CLI.
        string marker = Path.Combine(root,"codex.exe");
        File.WriteAllBytes(marker,new byte[0]);
        Environment.SetEnvironmentVariable("PATH",root);
        try {
            Check(Profiles.PowerShellCli()==marker,"PowerShell finds direct CLI");
            var prefix=Path.Combine(root,"npm test é");
            foreach(var folder in new[]{@"codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\bin",
                @"codex-win32-x64\vendor\x86_64-pc-windows-msvc\codex"}) {
                var bin=Directory.CreateDirectory(Path.Combine(prefix,@"node_modules\@openai",folder));
                var cli=Path.Combine(bin.FullName,"codex.exe");
                File.WriteAllBytes(cli,new byte[0]);
                Check(Profiles.InFolder(prefix)==cli,"npm CLI detection");
                var shims=Directory.CreateDirectory(Path.Combine(prefix,"node_modules",".bin"));
                var launcher=Path.Combine(shims.FullName,"codex.ps1");
                var sentinel=Path.Combine(root,"should-not-run");
                File.WriteAllText(launcher,"[IO.File]::WriteAllText('"+sentinel.Replace("'","''")+"','ran')");
                Environment.SetEnvironmentVariable("PATH",shims.FullName);
                Check(Profiles.PowerShellCli()==cli,"PowerShell resolves local npm launcher");
                Check(!File.Exists(sentinel),"no script execution");
                Environment.SetEnvironmentVariable("PATH",root);
                File.Delete(launcher);
                shims.Delete();
                var sibling=Path.Combine(prefix,"codex.exe");
                File.WriteAllBytes(sibling,new byte[0]);
                new Profiles(root).Choose(Path.Combine(prefix,"codex.ps1"));
                File.Delete(sibling);
                var choice=Path.Combine(root,"cli-path.txt");
                Check(File.ReadAllText(choice)==cli,"launcher maps to native binary");
                File.Delete(choice);
                File.Delete(cli);
                while(bin.FullName!=root) { var parent=bin.Parent; bin.Delete(); bin=parent; }
            }
            Console.WriteLine("PASS automatic PowerShell detection, npm launchers and path selection");
            const long pc = 9007199254740993L;
            string localHome=Path.Combine(root,"pc");
            Environment.SetEnvironmentVariable("CODEX_HOME",localHome);
            CodexClient.Data["pc"] = User("local",pc);
            Check(Sum(Run("refresh")) == pc,"64-bit PC total");
            CodexClient.Next = User("alice",20);
            var alice = Run("add").Single(r=>r.id!="pc").id;
            CodexClient.Next = User("bob",30);
            var added = Run("add");
            Check(added.Length==3 && Sum(added)==pc+50,"two additional accounts");
            var store=new Profiles(root);
            var folders=added.Select(r=>store.ChatFolder(r.chatKey)).ToArray();
            Check(folders.Distinct().Count()==3 && folders.All(f=>Path.GetDirectoryName(f)==Path.Combine(root,"Chat")),
                "PC and linked profiles get distinct ChatGPT folders");
            CheckChatDesktop(folders[1]);
            try { Run("add"); throw new Exception("Duplicate accepted"); }
            catch (UserError ex) { Check(ex.Message.Contains("already included"),"duplicate error"); }
            Check(CodexClient.ManagedLogouts==1 && Run("list").Length==3,"duplicate rollback");
            CodexClient.Data[alice]=User("alice",42,workspaceId:"first");
            CodexClient.Data[alice].limits=new[]{new RateWindow{usedPercent=32,windowDurationMins=300,resetsAt=2100000000}};
            var refreshed=Run("refresh");
            Check(Sum(refreshed)==pc+72,"replacement without accumulation");
            Check(refreshed.Single(r=>r.id==alice).limits.Single().usedPercent==32,"quota window exposed for fresh reading");
            long updated=refreshed.Single(r=>r.id==alice).updated;
            CodexClient.Data[alice]=null;
            Run("refresh");
            var stale=Run("list").Single(r=>r.id==alice);
            Check(stale.error=="Offline" && stale.tokens=="42" && stale.updated==updated,"stale cache after restart");
            Check(stale.limits==null,"failed refresh hides old quota");
            CodexClient.Data["pc"]=User("alice",50,workspaceId:"first");
            CodexClient.Data["pc"].dailyUsageBuckets=new[]{new Daily{startDate="2026-10-11",tokens=6}};
            var switched=Run("refresh");
            Check(switched.Single(r=>r.id==alice).duplicate && Sum(switched)==80,"fresh PC wins over cached duplicate");
            Check(switched.Single(r=>r.id=="pc").days.Sum(d=>d.tokens)==10,"linked workspace keeps earlier daily usage");
            Dictionary<Tuple<string,string>,string> owners;
            var homesForScan=new Profiles(root).UsageHomes(out owners);
            Check(homesForScan.Length==3 && homesForScan.Last()==localHome && homesForScan.Contains(Path.Combine(root,"Profiles",alice)),
                "scan all registered homes including duplicates");
            Check(owners.Count==1 && owners[Tuple.Create("alice","first")]=="pc","only counted workspace with verified identity");
            Check(Sum(Run("remove","pc"))==72 && CodexClient.LocalLogouts==0,"remove PC without signing out");
            Check(Run("list").Single(r=>r.id==alice).days.Sum(d=>d.tokens)==10,"PC dates survive returning to linked workspace");
            homesForScan=new Profiles(root).UsageHomes(out owners);
            Check(homesForScan.Length==2 && !homesForScan.Contains(localHome) && owners[Tuple.Create("alice","first")]==alice,
                "exclude disconnected PC and reassign to saved duplicate");
            CodexClient.Next=User("sam",14);
            CodexClient.FailUsage=true;
            var unavailable=Run("add").Single(r=>r.tokens==null);
            Check(unavailable.error=="Offline" && unavailable.updated==0,"keep new sign-in without a count");
            CodexClient.FailUsage=false;
            Check(Sum(Run("refresh"))==86,"new sign-in recovers with refresh");
            Console.WriteLine("PASS two profiles, duplicate guard, 64-bit totals, replacement, cached fallback, PC removal");
            CodexClient.Next=User("lee",100,null);
            Run("add");
            CodexClient.Next=User("lee",200,"Alpha","team");
            var alpha=Run("add").Single(r=>r.tokens=="200").id;
            CodexClient.Next=User("lee",300,"Beta","team","b");
            Check(Sum(Run("add"))==686,"unnamed personal and two named workspaces without all IDs");
            CodexClient.Data[alpha]=User("lee",210,"Alpha","team","a");
            Check(Sum(Run("refresh"))==696,"legacy workspace acquires ID");
            CodexClient.Data[alpha]=User("lee",220,"Renamed","team","a");
            Check(Sum(Run("refresh"))==706,"saved workspace ID survives rename");
            CodexClient.Next=User("lee",220,"Alpha","team","a");
            try { Run("add"); throw new Exception("Duplicate workspace ID accepted"); }
            catch (UserError ex) { Check(ex.Message.Contains("already included"),"duplicate despite old name"); }
            CodexClient.Next=User("lee",400,"Renamed","team","c");
            Check(Sum(Run("add"))==1106,"distinct workspace IDs sharing one name");
            CodexClient.Next=User("pat",500,"Renamed","team","c");
            Check(Sum(Run("add"))==1606,"distinct users in the same workspace");
            new Profiles(root).UsageHomes(out owners);
            Check(owners[Tuple.Create("lee","a")]==alpha && owners[Tuple.Create("lee","c")]!=owners[Tuple.Create("pat","c")],
                "costs distinguish workspace and user");
            CodexClient.Other=User("pat",100,"Studio","team","studio");
            foreach(var invalid in new[]{null,"pc","..",Guid.NewGuid().ToString("N"),added.Single(r=>r.id=="pc").chatKey}) {
                try { store.ChatFolder(invalid); throw new Exception("Invalid or removed chat profile accepted"); }
                catch(UserError) {}
            }
            foreach(var invalid in new[]{"pc","..",Guid.NewGuid().ToString("N")}) {
                try { store.Run("launchDesktop",invalid,CancellationToken.None).GetAwaiter().GetResult(); throw new Exception("Invalid desktop profile accepted"); }
                catch(UserError) {}
                try { store.Run("launchCli",invalid,CancellationToken.None,root).GetAwaiter().GetResult(); throw new Exception("Invalid launch accepted"); }
                catch(UserError) {}
            }
            Check(CodexClient.LaunchHome==null,"no CLI launch on unrecognized IDs");
            var original=CodexClient.Data[alpha];
            CodexClient.Data[alpha]=User("lee",220,"Renamed","team","wrong");
            try { store.Run("launchDesktop",alpha,CancellationToken.None).GetAwaiter().GetResult(); throw new Exception("Mismatched workspace opened"); }
            catch(UserError) {}
            Check(CodexClient.DesktopHome==null,"desktop rejects mismatched identities");
            CodexClient.Data[alpha]=original;
            store.Run("launchDesktop",alpha,CancellationToken.None).GetAwaiter().GetResult();
            Check(CodexClient.DesktopHome==Path.Combine(root,"Profiles",alpha),"desktop gets the selected home");
            Console.WriteLine("PASS desktop profile selection and mismatch guards");
            var launched=store.Run("launchCli",alice,CancellationToken.None,root).GetAwaiter().GetResult();
            Check((bool)launched && CodexClient.LaunchHome==Path.Combine(root,"Profiles",alice) &&
                CodexClient.LaunchFolder==root,"isolated Codex launch receives selected home and working folder");
            store.PickWorkspace=(names,ct)=>Task.FromResult(Array.IndexOf(names,"Studio"));
            store.Run("add",null,CancellationToken.None).GetAwaiter().GetResult();
            Check(Sum(Run("list"))==1706,"duplicate sign-in offers a different workspace");
            Console.WriteLine("PASS personal and work profiles, legacy ID migration, rename, workspace and user deduplication");
            CodexClient.Data["pc"]=User("desktop",100);
            var prior=Run("local").Single(x=>x.id=="pc");
            var priorChat=store.ChatFolder(prior.chatKey);
            var latest=User("desktop",110);
            latest.dailyUsageBuckets=new[]{new Daily{startDate="2026-10-11",tokens=6}};
            CodexClient.Data["pc"]=latest;
            var second=Run("refresh").Single(x=>x.id=="pc");
            Check(second.days.Length==2 && second.days[0].tokens==4 && second.tokens=="110","retain history without inflating lifetime total");
            try { Run("sessionAdd",null,store); throw new Exception("Add login accepted without server support"); }
            catch(UserError) {}
            Run("sessions",null,store);
            var choices=Run("sessionAdd",null,store);
            Check(choices.Select(c=>c.kind).SequenceEqual(new[]{"Personal","Work","Workspace"}),"workspace labels are privacy-safe");
            Check(new CliSession().kind=="Workspace","unknown workspace has a generic label");
            Check(CodexClient.Switches==0,"listing never switches");
            foreach(var invalid in new[]{"other-login",choices[0].id,choices[2].id}) {
                try { Run("activate",invalid,store); throw new Exception("Invalid switch accepted"); }
                catch(UserError) {}
            }
            CodexClient.Next=User("added",15);
            var fresh=Run("activate",choices[1].id,store).Single(x=>x.id=="pc");
            Check(store.ChatFolder(fresh.chatKey)!=priorChat,"switched PC account has another ChatGPT folder");
            try { store.ChatFolder(prior.chatKey); throw new Exception("Inactive PC chat key accepted"); }
            catch(UserError) {}
            Check(fresh.key!=prior.key && fresh.days.Length==1 && fresh.tokens=="15","new PC identity has separate history");
            try { Run("activate",choices[1].id,store); throw new Exception("Switch handle replayed"); }
            catch(UserError) {}
            Check(CodexClient.Switches==1,"only validated explicit switch reaches CLI");
            CodexClient.Data["pc"]=User("desktop",119);
            var back=Run("refresh").Single(x=>x.id=="pc");
            Check(new Profiles(root).ChatFolder(back.chatKey)==priorChat,"returning PC account restores its ChatGPT folder");
            Check(back.key==prior.key && back.days.Length==2 && back.tokens=="119","restore prior history after switch and restart");
            Check(Sum(Run("list"))==1825,"inactive PC history excluded");
            Console.WriteLine("PASS isolated daily history, opaque CLI choices, switch guards and restored PC history");
            var work=User("lee",220,"Renamed","team","a");
            work.dailyUsageBuckets=new[]{new Daily{startDate="2026-10-10",tokens=8},new Daily{startDate="2026-10-11",tokens=14}};
            CodexClient.Data["pc"]=work;
            CodexClient.Data[alpha]=User("lee",220,"Renamed","team","a");
            CodexClient.Data[alpha].dailyUsageBuckets=new Daily[0];
            var merged=Run("refresh",null,store).Single(r=>r.id=="pc");
            Check(merged.days.Sum(d=>d.tokens)==22 && merged.days.Length==2,"newest daily correction wins over a newer fetch with no dates");
            CodexClient.Data["pc"]=User("lee",999,null,"team");
            var unknown=Run("refresh",null,store).Single(r=>r.id=="pc");
            Check(unknown.error!=null && unknown.tokens=="220" && unknown.days.Length==2,"ambiguous organization cannot replace known history");
            CodexClient.Data["pc"]=User("desktop",119);
            var linked=Run("refresh",null,store);
            Check(linked.Single(r=>r.id==alpha).days.Sum(d=>d.tokens)==22,"switch away retains dates");
            Check(linked.Single(r=>r.tokens=="400").days.Length==1,"identical name with different ID stays isolated");
            Console.WriteLine("PASS merged duplicate history, ambiguous workspace guards and quota visibility");
        } finally {
            foreach(var name in new[]{"Test Desktop","Chat"}) {
                var path=Path.Combine(root,name);
                if(Directory.Exists(path)) Directory.Delete(path,true);
            }
            File.Delete(marker);
            File.Delete(Path.Combine(root,"usage.bin"));
            string homes=Path.Combine(root,"Profiles");
            if (Directory.Exists(homes)) {
                foreach(string folder in Directory.GetDirectories(homes)) Directory.Delete(folder);
                Directory.Delete(homes);
            }
            Directory.Delete(root);
        }
    }
}
