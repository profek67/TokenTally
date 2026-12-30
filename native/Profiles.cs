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

sealed class RateWindow
{
    public int usedPercent,windowDurationMins;
    public long resetsAt;
}

sealed class CliSession
{
    public string session,account,user,label,workspaceKind;
    public string kind { get { return workspaceKind=="personal"?"Personal":workspaceKind=="workspace"?"Work":"Workspace"; } }
    public bool active,disabled,canAdd;
}

sealed class Profiles
{
    const string Local = "pc";
    readonly string root, path;
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength=32*1024*1024 };
    readonly Dictionary<string,CliSession> sessions=new Dictionary<string,CliSession>();
    public Profiles(string root)
    {
        this.root = root;
        path = Path.Combine(root,"usage.bin");
    }

    sealed class Entry
    {
        public string id, error, key;
        internal bool duplicate;
        public ProfileSnapshot data;
        public long updated;
        public List<Entry> previous;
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
            var entries=json.Deserialize<List<Entry>>(Encoding.UTF8.GetString(bytes));
            MergeHistory(entries);
            return entries;
        } catch { throw new UserError("Couldn’t read saved profiles. Use the original Windows account."); }
    }

    void Save(List<Entry> entries)
    {
        MergeHistory(entries);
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
        // Older snapshots lack IDs. An unnamed organization is never a wildcard.
        if(Personal(a.plan) || Personal(b.plan)) return Personal(a.plan) && Personal(b.plan);
        return !String.IsNullOrWhiteSpace(a.workspace) && String.Equals(a.workspace,b.workspace,StringComparison.OrdinalIgnoreCase);
    }

    static bool Personal(string plan)
    {
        return new[]{"free","go","plus","pro","prolite","promax"}.Contains(plan);
    }

    static void RequireWorkspace(ProfileSnapshot profile)
    {
        if(!Personal(profile.plan) && String.IsNullOrWhiteSpace(profile.workspaceId) && String.IsNullOrWhiteSpace(profile.workspace))
            throw new UserError("Codex could not identify this workspace. Check your sign-in and refresh.");
    }

    static void MergeHistory(List<Entry> entries)
    {
        // The PC login can move between linked workspaces. Preserve dates on both sides of a switch.
        var known=entries.Concat(entries.Where(e=>e.previous!=null).SelectMany(e=>e.previous))
            .Where(e=>e.data!=null && e.data.lifetimeTokens.HasValue);
        foreach(var e in known)
            foreach(var d in e.data.dailyUsageBuckets??new Daily[0])
                if(d!=null && d.observed==0) d.observed=e.updated;
        foreach(var group in known.Where(e=>!String.IsNullOrWhiteSpace(e.data.userId) &&
                !String.IsNullOrWhiteSpace(e.data.workspaceId)).GroupBy(e=>Tuple.Create(e.data.userId,e.data.workspaceId))){
            if(group.Count()<2) continue;
            var days=group.SelectMany(e=>e.data.dailyUsageBuckets??new Daily[0]).Where(d=>d!=null)
                .GroupBy(d=>d.startDate).Select(g=>g.OrderByDescending(d=>d.observed).First())
                .OrderBy(d=>d.startDate,StringComparer.Ordinal).ToArray();
            foreach(var e in group) e.data.dailyUsageBuckets=days;
        }
    }

    static IEnumerable<Entry> Ranked(List<Entry> entries)
    {
        // Prefer a fresh read over a cached duplicate when the active PC account changes.
        var used=new List<ProfileSnapshot>();
        foreach(var item in entries.OrderBy(e=>e.error!=null)){
            var s=item.data;
            item.duplicate=used.Any(v=>Same(v,s));
            if(s!=null && !item.duplicate && s.lifetimeTokens.HasValue) used.Add(s);
            yield return item;
        }
    }

    internal string[] UsageHomes(out Dictionary<Tuple<string,string>,string> owners)
    {
        var entries=Load();
        owners=Ranked(entries).Where(e=>!e.duplicate && e.data!=null && e.data.lifetimeTokens.HasValue &&
            !String.IsNullOrWhiteSpace(e.data.userId) && !String.IsNullOrWhiteSpace(e.data.workspaceId))
            .ToDictionary(e=>Tuple.Create(e.data.userId,e.data.workspaceId),e=>e.id);
        var local=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrEmpty(local) || !Path.IsPathRooted(local))
            local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        var managed=new DirectoryInfo(Path.Combine(root,"Profiles"));
        bool redirected=managed.Exists && (managed.Attributes & FileAttributes.ReparsePoint)!=0;
        // Managed homes win ties when the same rollout also exists in the shared PC folder.
        return entries.Where(e=>e.id==Local || !redirected).OrderBy(e=>e.id==Local)
            .Select(e=>Home(e.id)??local).ToArray();
    }

    static string ChatKey(Entry entry)
    {
        Guid value;
        var key=entry.key??entry.id;
        return entry.data!=null && Guid.TryParseExact(key,"N",out value) ? key : null;
    }

    internal string ChatFolder(string key)
    {
        // The "pc" row can change identity between rendering and clicking.
        if(String.IsNullOrEmpty(key) || !Load().Any(e=>ChatKey(e)==key))
            throw new UserError("This profile changed or was removed. Refresh and choose it again.");
        return Path.Combine(root,"Chat",key);
    }

    static object View(List<Entry> entries)
    {
        var rows=new List<object>();
        foreach(var item in Ranked(entries)){
            var s=item.data;
            rows.Add(new {
                item.id,key=item.key??item.id,chatKey=ChatKey(item),item.error,item.updated,item.duplicate,
                email=s==null?null:s.email, workspace=s==null?null:
                    String.IsNullOrWhiteSpace(s.workspace) && Personal(s.plan)?"Personal":s.workspace,plan=s==null?null:s.plan,
                tokens=s==null || !s.lifetimeTokens.HasValue?null:s.lifetimeTokens.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                days=s==null || s.dailyUsageBuckets==null?null:s.dailyUsageBuckets.Select(d=>new {d.startDate,d.tokens}).ToArray(),
                limits=s==null || item.error!=null || item.updated<DateTimeOffset.UtcNow.AddMinutes(-15).ToUnixTimeMilliseconds()?null:s.limits
            });
        }
        return rows;
    }

    static void SetIdentity(Entry entry,ProfileSnapshot profile)
    {
        RequireWorkspace(profile);
        if(Same(entry.data,profile)) {
            if(entry.id==Local && ChatKey(entry)==null) entry.key=Guid.NewGuid().ToString("N");
            return;
        }
        if(entry.id!=Local && entry.data!=null)
            throw new UserError("The signed-in profile changed. Remove this entry and add the profile again.");
        // The PC row follows the CLI. Only its current identity contributes to the total.
        if(entry.previous==null) entry.previous=new List<Entry>();
        if(entry.data!=null)
            entry.previous.Add(new Entry {data=entry.data,updated=entry.updated,key=entry.key??entry.id});
        var known=entry.previous.FirstOrDefault(e=>Same(e.data,profile));
        if(known!=null) entry.previous.Remove(known);
        entry.data=known==null?profile:known.data;
        entry.updated=known==null?0:known.updated;
        entry.key=(known==null?null:ChatKey(known))??Guid.NewGuid().ToString("N");
    }

    static async Task Update(Entry entry,CodexClient client,CancellationToken ct)
    {
        var s=await client.Read(ct);
        SetIdentity(entry,s);
        if(s.lifetimeTokens==null || s.lifetimeTokens<0) {
            entry.error="OpenAI hasn’t provided a lifetime count for this profile.";
            return;
        }
        long updated=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach(var d in s.dailyUsageBuckets??new Daily[0]) if(d!=null) d.observed=updated;
        var days=new SortedDictionary<string,Daily>(StringComparer.Ordinal);
        foreach(var day in (entry.data.dailyUsageBuckets??new Daily[0]).Concat(s.dailyUsageBuckets??new Daily[0])) {
            DateTime date;
            if(day!=null && day.tokens>=0 && DateTime.TryParseExact(day.startDate,"yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date))
                days[day.startDate]=day;
        }
        s.dailyUsageBuckets=days.Values.ToArray();
        entry.data=s;
        entry.updated=updated;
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

    public async Task<object> Run(string action,string id,CancellationToken ct,string folder=null)
    {
        var entries=Load();
        if(action=="list") return View(entries);
        if(!File.Exists(detected) && !(action=="remove" && id==Local)) {
            detected=await Task.Run(()=>FindCli(),ct);
            ct.ThrowIfCancellationRequested();
        }
        if(action=="launchCli" || action=="launchDesktop") {
            var selected=entries.SingleOrDefault(e=>e.id==id);
            if(id==Local || selected==null || selected.data==null)
                throw new UserError("Choose a connected profile added through TokenTally.");
            ct.ThrowIfCancellationRequested();
            if(action=="launchDesktop") {
                var home=Home(id);
                using(var client=new CodexClient(Executable(),home)) {
                    if(!Same(selected.data,await client.CheckLogin(ct)))
                        throw new UserError("This login no longer matches the linked profile. Refresh and check the account before opening it.");
                }
                ct.ThrowIfCancellationRequested();
                CodexClient.LaunchDesktop(home);
            } else CodexClient.LaunchCli(Executable(),Home(id),folder);
            return true;
        }
        if(action=="sessions" || action=="sessionAdd") {
            if(action=="sessionAdd" && !sessions.Values.Any(s=>s.canAdd))
                throw new UserError("Codex does not offer multiple logins here. Use the available workspaces, or add a separate tracking profile.");
            sessions.Clear();
            using(var client=new CodexClient(Executable(),null)) {
                var choices=await client.Sessions(action=="sessionAdd",ct);
                foreach(var choice in choices) sessions.Add(Guid.NewGuid().ToString("N"),choice);
                return sessions.Select(pair=>new {id=pair.Key,pair.Value.label,pair.Value.kind,pair.Value.active,pair.Value.disabled,pair.Value.canAdd}).ToArray();
            }
        } else if(action=="activate") {
            CliSession choice;
            if(id==null || !sessions.TryGetValue(id,out choice) || choice.disabled || choice.active)
                throw new UserError("Reload the saved Codex logins and choose an available account.");
            sessions.Clear();
            var pc=entries.SingleOrDefault(e=>e.id==Local);
            if(pc==null) { pc=new Entry {id=Local}; entries.Insert(0,pc); }
            using(var client=new CodexClient(Executable(),null)) {
                var confirmed=await client.Activate(choice,ct);
                SetIdentity(pc,confirmed);
                try { await Update(pc,client,ct); }
                catch(UserError ex) { pc.error=ex.Message; }
            }
        } else if(action=="refresh") {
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
                    RequireWorkspace(entry.data);
                    if(PickWorkspace!=null && entries.Any(e=>Same(e.data,entry.data))) {
                        var names=await client.OtherWorkspaces(entry.data,ct);
                        if(names.Length>0) {
                            int choice=await PickWorkspace(names,ct);
                            entry.data=await client.SelectWorkspace(choice,ct);
                            RequireWorkspace(entry.data);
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
