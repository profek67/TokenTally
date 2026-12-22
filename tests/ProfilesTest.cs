using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class UserError : Exception { public UserError(string message) : base(message) {} }
class Daily { public string startDate; public long tokens; }
class ProfileSnapshot
{
    public string userId, email, workspace = "Personal", plan = "plus";
    public long? lifetimeTokens;
    public Daily[] dailyUsageBuckets = { new Daily { startDate = "2026-10-10", tokens = 4 } };
}

// Compiled instead of the real CLI client. No processes, browser, or account access.
sealed class CodexClient : IDisposable
{
    public static readonly Dictionary<string,ProfileSnapshot> Data = new Dictionary<string,ProfileSnapshot>();
    public static ProfileSnapshot Next;
    public static int LocalLogouts, ManagedLogouts;
    readonly string key;
    public CodexClient(string exe, string home) { key = home == null ? "pc" : Path.GetFileName(home); }
    public static bool FailUsage;
    public Task<ProfileSnapshot> Login(CancellationToken ct)
    {
        Data.Add(key, Next);
        return Task.FromResult(new ProfileSnapshot { userId=Next.userId, email=Next.email });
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
        public string tokens { get; set; }
        public string error { get; set; }
        public long updated { get; set; }
        public bool duplicate { get; set; }
    }
    static string root;
    static Row[] Run(string action, string id = null)
    {
        var data = new Profiles(root).Run(action,id,CancellationToken.None).GetAwaiter().GetResult();
        var json = new JavaScriptSerializer();
        return json.Deserialize<Row[]>(json.Serialize(data));
    }
    static ProfileSnapshot User(string name,long count)
    {
        return new ProfileSnapshot { userId=name, email=name+"@example.invalid", lifetimeTokens=count };
    }
    static long Sum(Row[] rows)
    {
        return rows.Where(r=>!r.duplicate && r.tokens!=null).Sum(r=>Int64.Parse(r.tokens));
    }
    static void Check(bool ok,string eventName)
    {
        if (!ok) throw new Exception("Failed: " + eventName);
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
            CodexClient.Data["pc"] = User("local",pc);
            Check(Sum(Run("refresh")) == pc,"64-bit PC total");
            CodexClient.Next = User("alice",20);
            var alice = Run("add").Single(r=>r.id!="pc").id;
            CodexClient.Next = User("bob",30);
            var added = Run("add");
            Check(added.Length==3 && Sum(added)==pc+50,"two additional accounts");
            try { Run("add"); throw new Exception("Duplicate accepted"); }
            catch (UserError ex) { Check(ex.Message.Contains("already included"),"duplicate error"); }
            Check(CodexClient.ManagedLogouts==1 && Run("list").Length==3,"duplicate rollback");
            CodexClient.Data[alice]=User("alice",42);
            var refreshed=Run("refresh");
            Check(Sum(refreshed)==pc+72,"replacement without accumulation");
            long updated=refreshed.Single(r=>r.id==alice).updated;
            CodexClient.Data[alice]=null;
            Run("refresh");
            var stale=Run("list").Single(r=>r.id==alice);
            Check(stale.error=="Offline" && stale.tokens=="42" && stale.updated==updated,"stale cache after restart");
            CodexClient.Data["pc"]=User("alice",50);
            var switched=Run("refresh");
            Check(switched.Single(r=>r.id==alice).duplicate && Sum(switched)==80,"fresh PC wins over cached duplicate");
            Check(Sum(Run("remove","pc"))==72 && CodexClient.LocalLogouts==0,"remove PC without signing out");
            CodexClient.Next=User("sam",14);
            CodexClient.FailUsage=true;
            var unavailable=Run("add").Single(r=>r.tokens==null);
            Check(unavailable.error=="Offline" && unavailable.updated==0,"keep new sign-in without a count");
            CodexClient.FailUsage=false;
            Check(Sum(Run("refresh"))==86,"new sign-in recovers with refresh");
            Console.WriteLine("PASS two profiles, duplicate guard, 64-bit totals, replacement, cached fallback, PC removal");
        } finally {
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
