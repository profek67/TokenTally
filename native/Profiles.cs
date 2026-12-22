using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class Profiles
{
    const string Local = "pc";
    readonly string root, path;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    public Profiles(string root)
    {
        this.root = root;
        path = Path.Combine(root,"usage.bin");
    }

    sealed class Entry
    {
        public string id, error;
        public ProfileSnapshot data;
        public long updated;
    }

    internal static string DesktopCli()
    {
        try {
            using(var packages=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")) {
                if(packages==null) return null;
                var apps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps");
                foreach(string name in packages.GetSubKeyNames()) {
                    if(!name.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase) ||
                       !name.EndsWith("__2p2nqsd0c76g0",StringComparison.OrdinalIgnoreCase)) continue;
                    var file=Path.Combine(apps,name,@"app\resources\codex.exe");
                    if(File.Exists(file)) return file;
                }
            }
        } catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {} catch(IOException) {}
        return null;
    }

    internal static string InFolder(string folder,bool launcher=false)
    {
        if(String.IsNullOrWhiteSpace(folder)) return null;
        folder=Environment.ExpandEnvironmentVariables(folder.Trim().Trim('"'));
        if(folder.Length<3 || folder[1]!=':' || folder[2]!='\\' || folder.IndexOfAny(Path.GetInvalidPathChars())>=0) return null;
        try {
            var file=Path.Combine(folder,"codex.exe");
            if(!launcher && File.Exists(file)) return file;
            var npm=Path.Combine(folder,@"node_modules\@openai");
            if(folder.EndsWith(@"\node_modules\.bin",StringComparison.OrdinalIgnoreCase))
                npm=Path.Combine(Path.GetDirectoryName(folder),"@openai");
            if(!Directory.Exists(npm)) return null;
            foreach(var arch in new[]{"x64","arm64"}) {
                string pkg="codex-win32-"+arch;
                string target=(arch=="x64"?"x86_64":"aarch64")+"-pc-windows-msvc";
                foreach(var module in new[]{@"codex\node_modules\@openai\"+pkg,pkg,"codex"})
                foreach(var sub in new[]{"bin","codex"}) {
                    file=Path.Combine(npm,module,"vendor",target,sub,"codex.exe");
                    if(File.Exists(file)) return file;
                }
            }
        } catch(PathTooLongException) {} catch(ArgumentException) {}
        return null;
    }

    internal static string PowerShellCli()
    {
        var shell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        const string query="$PSModuleAutoLoadingPreference='None'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); (Get-Command codex -CommandType Application,ExternalScript -All -ErrorAction SilentlyContinue).Source";
        var start=new ProcessStartInfo(shell,"-NoLogo -NoProfile -NonInteractive -Command \""+query+"\"") {
            WorkingDirectory=Environment.SystemDirectory, UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8
        };
        try {
            using(var process=Process.Start(start)) {
                var output=process.StandardOutput.ReadToEndAsync();
                process.BeginErrorReadLine();
                if(!process.WaitForExit(5000)) { process.Kill(); return null; }
                foreach(var path in output.GetAwaiter().GetResult().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
                    if(!File.Exists(path) || !IsLauncher(path)) continue;
                    var file=InFolder(Path.GetDirectoryName(path),!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase));
                    if(file!=null) return file;
                }
            }
        } catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {} catch(IOException) {}
        return null;
    }

    static bool IsLauncher(string path)
    {
        return new[]{"codex.exe","codex.cmd","codex.ps1"}.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase);
    }

    string detected;
    string Choice { get { return Path.Combine(root,"cli-path.txt"); } }
    public void Choose(string selected)
    {
        if(!IsLauncher(selected))
            throw new UserError("Select the official codex.exe or its npm launcher.");
        string file=InFolder(Path.GetDirectoryName(selected),!selected.EndsWith(".exe",StringComparison.OrdinalIgnoreCase));
        if(file==null) throw new UserError("No Codex binary found beside that launcher. Select the CLI’s codex.exe directly.");
        File.WriteAllText(Choice,file);
        detected=file;
    }

    string FindCli()
    {
        if(File.Exists(Choice)) {
            var chosen=File.ReadAllText(Choice);
            if(String.Equals(Path.GetFileName(chosen),"codex.exe",StringComparison.OrdinalIgnoreCase) && File.Exists(chosen)) return chosen;
        }
        var resolved=PowerShellCli();
        if(resolved!=null) return resolved;
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var dirs=new[]{Path.Combine(local,@"Programs\OpenAI\Codex\bin"),Path.Combine(roaming,"npm"),
            Path.Combine(home,@".local\bin"),Path.Combine(local,@"Microsoft\WinGet\Links"),
            Environment.GetEnvironmentVariable("NPM_CONFIG_PREFIX")};
        foreach(var dir in dirs) {
            var file=InFolder(dir);
            if(file!=null) return file;
        }
        foreach(var target in new[]{EnvironmentVariableTarget.Process,EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine}) {
            foreach(var dir in (Environment.GetEnvironmentVariable("PATH",target)??"").Split(';')) {
                var file=InFolder(dir);
                if(file!=null) return file;
            }
        }
        var desktop=DesktopCli();
        if(desktop!=null) return desktop;
        return null;
    }

    string Executable()
    {
        if(detected==null) throw new UserError("Couldn’t locate the Codex CLI. Choose Locate Codex and select codex.exe or its npm launcher.");
        return detected;
    }

    List<Entry> Load()
    {
        if(!File.Exists(path)) return new List<Entry> { new Entry { id=Local } };
        try {
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            return json.Deserialize<List<Entry>>(Encoding.UTF8.GetString(bytes));
        } catch { throw new UserError("Couldn’t read saved profiles. Use the original Windows account."); }
    }

    void Save(List<Entry> entries)
    {
        var bytes=Encoding.UTF8.GetBytes(json.Serialize(entries));
        string temp=path+".tmp";
        File.WriteAllBytes(temp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
        if(File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }

    string Home(string id)
    {
        if(id==Local) return null;
        Guid.ParseExact(id,"N");
        return Path.Combine(root,"Profiles",id);
    }

    static bool Same(ProfileSnapshot a,ProfileSnapshot b)
    {
        if(a==null || b==null) return false;
        bool bothIds=!String.IsNullOrWhiteSpace(a.userId) && !String.IsNullOrWhiteSpace(b.userId);
        bool sameUser=bothIds ? a.userId==b.userId :
            !String.IsNullOrWhiteSpace(a.email) && String.Equals(a.email,b.email,StringComparison.OrdinalIgnoreCase);
        if(!sameUser) return false;
        if(!String.IsNullOrWhiteSpace(a.workspaceId) && !String.IsNullOrWhiteSpace(b.workspaceId))
            return a.workspaceId==b.workspaceId;
        // Older snapshots lack IDs. Keep an unnamed personal plan separate from an organization.
        if(Personal(a.plan) && Organization(b.plan) || Personal(b.plan) && Organization(a.plan)) return false;
        return String.IsNullOrWhiteSpace(a.workspace) || String.IsNullOrWhiteSpace(b.workspace) ||
            String.Equals(a.workspace,b.workspace,StringComparison.OrdinalIgnoreCase);
    }

    static bool Personal(string plan)
    {
        return new[]{"free","go","plus","pro","prolite","promax"}.Contains(plan);
    }

    static bool Organization(string plan)
    {
        return new[]{"team","business","enterprise","edu","edu_plus","edu_pro","ent26","enterprise_cbp_automation",
            "enterprise_cbp_usage_based","self_serve_business_prolite","self_serve_business_usage_based"}.Contains(plan);
    }

    static object View(List<Entry> entries)
    {
        // Prefer a fresh read over a cached duplicate when the active PC account changes.
        var used=new List<ProfileSnapshot>();
        var rows=new List<object>();
        foreach(var item in entries.OrderBy(e=>e.error!=null)){
            var s=item.data;
            bool duplicate=used.Any(v=>Same(v,s));
            if(s!=null && !duplicate && s.lifetimeTokens.HasValue) used.Add(s);
            rows.Add(new {
                item.id,item.error,item.updated,duplicate,
                email=s==null?null:s.email, workspace=s==null?null:
                    String.IsNullOrWhiteSpace(s.workspace) && Personal(s.plan)?"Personal":s.workspace,plan=s==null?null:s.plan,
                tokens=s==null || !s.lifetimeTokens.HasValue?null:s.lifetimeTokens.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                days=s==null?null:s.dailyUsageBuckets
            });
        }
        return rows;
    }

    static async Task Update(Entry entry,CodexClient client,CancellationToken ct)
    {
        var s=await client.Read(ct);
        if(entry.id!=Local && entry.data!=null && !Same(entry.data,s))
            throw new UserError("The signed-in profile changed. Remove this entry and add the profile again.");
        if(s.lifetimeTokens==null || s.lifetimeTokens<0) {
            if(!Same(entry.data,s)) { entry.data=s; entry.updated=0; }
            entry.error="OpenAI hasn’t provided a lifetime count for this profile.";
            return;
        }
        entry.data=s;
        entry.updated=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        entry.error=null;
    }

    async Task Refresh(Entry entry, CancellationToken ct)
    {
        try {
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                limit.CancelAfter(30000);
                using(var client=new CodexClient(Executable(),Home(entry.id)))
                    await Update(entry,client,limit.Token);
            }
        } catch(UserError ex) { entry.error=ex.Message; }
        catch(OperationCanceledException) { ct.ThrowIfCancellationRequested(); entry.error="Refresh timed out. Try again."; }
        catch(Exception) { entry.error="Unable to read this profile. Check Codex and refresh."; }
    }

    public Func<string[],CancellationToken,Task<int>> PickWorkspace { get; set; }

    public async Task<object> Run(string action,string id,CancellationToken ct)
    {
        var entries=Load();
        if(action=="list") return View(entries);
        if(!File.Exists(detected) && !(action=="remove" && id==Local)) {
            detected=await Task.Run(()=>FindCli(),ct);
            ct.ThrowIfCancellationRequested();
        }
        if(action=="refresh") {
            foreach(var entry in entries) await Refresh(entry,ct);
        } else if(action=="local") {
            if(entries.Any(e=>e.id==Local)) throw new UserError("This PC is already connected.");
            var entry=new Entry {id=Local};
            await Refresh(entry,ct);
            entries.Insert(0,entry);
        } else if(action=="add") {
            var entry=new Entry {id=Guid.NewGuid().ToString("N")};
            string home=Home(entry.id);
            var exe=Executable();
            Directory.CreateDirectory(home);
            Exception failure=null;
            try {
                using(var client=new CodexClient(exe,home)){
                    entry.data=await client.Login(ct);
                    if(PickWorkspace!=null && entries.Any(e=>Same(e.data,entry.data))) {
                        var names=await client.OtherWorkspaces(entry.data,ct);
                        if(names.Length>0) {
                            int choice=await PickWorkspace(names,ct);
                            entry.data=await client.SelectWorkspace(choice,ct);
                        }
                    }
                    if(entries.Any(e=>Same(e.data,entry.data)))
                        throw new UserError("This workspace is already included. Choose a different workspace in the browser when you sign in.");
                    // Keep the confirmed sign-in if the usage service is temporarily unavailable.
                    try { await Update(entry,client,ct); }
                    catch(UserError ex) { entry.error=ex.Message; }
                    ct.ThrowIfCancellationRequested();
                    entries.Add(entry);
                    Save(entries);
                }
            } catch(Exception ex) { failure=ex; }
            if(failure!=null) {
                try {
                    using(var cleanup=new CancellationTokenSource(5000))
                    using(var client=new CodexClient(exe,home)) await client.Logout(cleanup.Token);
                } catch { throw new UserError("Couldn’t confirm sign-out after an unsuccessful connection. Review connected sessions in ChatGPT settings."); }
                throw failure;
            }
            return View(entries);
        } else if(action=="remove") {
            var item=entries.SingleOrDefault(e=>e.id==id);
            if(item==null) throw new UserError("This profile is no longer linked.");
            if(id!=Local) {
                using(var client=new CodexClient(Executable(),Home(id)))
                    await client.Logout(ct);
            }
            entries.Remove(item);
        } else throw new UserError("Unknown action.");
        ct.ThrowIfCancellationRequested();
        Save(entries);
        return View(entries);
    }
}
