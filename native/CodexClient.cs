using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string,object>;

sealed class Daily
{
    public string startDate;
    public long tokens, observed;
}

sealed class ProfileSnapshot
{
    public string userId, email, workspaceId, workspace, plan;
    public long? lifetimeTokens;
    public Daily[] dailyUsageBuckets;
    public RateWindow[] limits;
}

sealed class CodexClient : IDisposable
{
    const string Invalid = "Unexpected profile response. Update the Codex CLI and try again.";
    const string NoSession = "No Codex sign-in on this PC. Select Add profile to sign in with ChatGPT.";
    readonly bool managed;
    readonly Process server;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    int nextId, disposed;
    bool initialized;
    string loginId;

    internal static ProcessStartInfo StartInfo(string exe,string home,string folder)
    {
        bool interactive=folder!=null;
        if(interactive && (home==null || !Path.IsPathRooted(folder) || !Directory.Exists(folder)))
            throw new UserError("Choose an existing project folder for the selected profile.");
        var start = new ProcessStartInfo(exe, interactive ? "" : "app-server --stdio") {
            UseShellExecute = false, CreateNoWindow = !interactive,
            RedirectStandardInput = !interactive, RedirectStandardOutput = !interactive, RedirectStandardError = !interactive,
            WorkingDirectory = interactive ? folder : Path.GetDirectoryName(Path.GetFullPath(exe))
        };
        if(!interactive) start.StandardOutputEncoding = new UTF8Encoding(false);
        if (home!=null) {
            SetProfile(start,home);
            if(!interactive) start.WorkingDirectory = Path.GetFullPath(home);
            start.Arguments += (interactive?"":" ")+"-c cli_auth_credentials_store=auto";
        }
        return start;
    }

    static void SetProfile(ProcessStartInfo start,string home)
    {
        if(String.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home) || !Directory.Exists(home))
            throw new UserError("Could not open the local account folder.");
        foreach(var key in start.EnvironmentVariables.Keys.Cast<string>().ToArray()) {
            if(key.StartsWith("CODEX_", StringComparison.OrdinalIgnoreCase) ||
               key.StartsWith("OPENAI_", StringComparison.OrdinalIgnoreCase) ||
               key.StartsWith("CHATGPT_", StringComparison.OrdinalIgnoreCase))
                start.EnvironmentVariables.Remove(key);
        }
        start.EnvironmentVariables["CODEX_HOME"]=Path.GetFullPath(home);
    }

    public Task<ProfileSnapshot> CheckLogin(CancellationToken ct)
    {
        return Run(ct, 15, Identity);
    }

    public static void LaunchDesktop(string home)
    {
        var alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WindowsApps\OpenAI.Codex_2p2nqsd0c76g0\chatgpt-desktop.exe");
        if(!File.Exists(alias))
            throw new UserError("Install or update the ChatGPT desktop app from Microsoft Store and enable its chatgpt-desktop.exe app execution alias.");
        try {
            var start=new ProcessStartInfo(alias) { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(alias) };
            SetProfile(start,home);
            // Desktop must use the same credential store as the linked CLI home.
            var config=Path.Combine(home,"config.toml");
            if(!File.Exists(config)) {
                using(var file=new FileStream(config,FileMode.CreateNew,FileAccess.Write))
                using(var writer=new StreamWriter(file)) writer.WriteLine("cli_auth_credentials_store = \"auto\"");
            }
            // Desktop builds may otherwise forward this launch to the default window.
            var data=Path.Combine(home,"Desktop");
            Directory.CreateDirectory(data);
            start.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=data;
            start.Arguments="--user-data-dir=\""+data+"\"";
            using(var process=Process.Start(start)) {
                if(process==null) throw new InvalidOperationException();
            }
        } catch(Exception) { throw new UserError("Could not open the desktop app. Check the Windows installation and the selected profile folder."); }
    }

    public static void LaunchCli(string exe,string home,string folder)
    {
        if(String.IsNullOrWhiteSpace(folder)) throw new UserError("Choose a project folder.");
        var start=StartInfo(exe,home,folder);
        try {
            using(var process=Process.Start(start)) {
                if(process==null) throw new InvalidOperationException();
            }
        } catch(Exception) { throw new UserError("Couldn’t launch the Codex terminal. Verify the CLI and project folder."); }
    }

    public CodexClient(string exe, string home)
    {
        managed=home!=null;
        var start=StartInfo(exe,home,null);
        try {
            server = Process.Start(start);
            server.BeginErrorReadLine(); // Drain stderr without surfacing CLI diagnostics or login URLs.
        } catch (Exception) {
            Dispose();
            throw new UserError("Could not start the Codex CLI. Check its installation and try again.");
        }
    }

    static object Get(Json data, string key)
    {
        object value;
        return data != null && data.TryGetValue(key, out value) ? value : null;
    }

    static long Count(object value)
    {
        if (!(value is int || value is long) || Convert.ToInt64(value) < 0) throw new UserError(Invalid);
        return Convert.ToInt64(value);
    }

    void Send(object message)
    {
        server.StandardInput.WriteLine(json.Serialize(message));
        server.StandardInput.Flush();
    }

    async Task<Json> Receive(Task stop)
    {
        if (stop.IsCompleted) throw new OperationCanceledException();
        var line = server.StandardOutput.ReadLineAsync();
        if (await Task.WhenAny(line, stop).ConfigureAwait(false) == stop) throw new OperationCanceledException();
        string text = await line.ConfigureAwait(false);
        if (text == null) throw new UserError("The Codex CLI stopped. Update Codex and try again.");
        return json.Deserialize<Json>(text);
    }

    async Task<Json> Call(string method, object args, Task stop)
    {
        if (stop.IsCompleted) throw new OperationCanceledException();
        int id = ++nextId;
        Send(new { id, method, @params = args });
        while (true) {
            var data = await Receive(stop).ConfigureAwait(false);
            if (!Equals(Get(data,"id"), id) || data.ContainsKey("method")) continue;
            var error = Get(data,"error") as Json;
            if (error != null) {
                if(method=="accountSession/list") throw new UserError("Codex couldn’t list saved logins. Check the connection and update the Codex CLI.");
                if(method=="accountSession/switch") throw new UserError("Codex couldn’t switch to that workspace. Check that the login is still active and complete any required organization sign-in.");
                if(method=="accountSession/add") throw new UserError("This Codex installation couldn’t add a login. Update the CLI and check your organization’s sign-in policy.");
                if (Equals(Get(error,"code"), -32601)) throw new UserError("Update Codex to a version that supports profile usage.");
                if (method == "account/login/start") throw new UserError("Could not start ChatGPT sign-in. Close any other login attempt and retry.");
                if (method == "account/logout") throw new UserError("Codex could not sign out this profile. Please try again.");
                if (method == "account/usage/read") throw new UserError("Profile usage is unavailable. Check your connection and sign-in, then try again.");
                throw new UserError("Codex could not read this account. Check the connection and try again.");
            }
            var result = Get(data,"result") as Json;
            if (result == null) throw new UserError(Invalid);
            return result;
        }
    }

    async Task<T> Run<T>(CancellationToken ct, int seconds, Func<Task,Task<T>> action)
    {
        using (var budget = CancellationTokenSource.CreateLinkedTokenSource(ct)) {
            budget.CancelAfter(TimeSpan.FromSeconds(seconds));
            var stop = Task.Delay(Timeout.Infinite, budget.Token);
            try {
                if (!initialized) {
                    await Call("initialize", new {
                        clientInfo = new { name = "tokentally", title = "TokenTally", version = "4.5.0" },
                        capabilities = new { experimentalApi = true }
                    }, stop).ConfigureAwait(false);
                    Send(new { method = "initialized", @params = new {} });
                    initialized = true;
                }
                return await action(stop).ConfigureAwait(false);
            } catch (OperationCanceledException) {
                Dispose();
                ct.ThrowIfCancellationRequested();
                throw new UserError("Codex timed out. Please try again.");
            } catch (UserError) {
                Dispose();
                throw;
            } catch (Exception) {
                Dispose();
                ct.ThrowIfCancellationRequested();
                throw new UserError(Invalid);
            }
        }
    }

    async Task<ProfileSnapshot> Identity(Task stop)
    {
        var result = await Call("account/read", new { refreshToken = false }, stop).ConfigureAwait(false);
        var account = Get(result,"account") as Json;
        if (!Equals(Get(account,"type"), "chatgpt")) throw new UserError(NoSession);
        var info = new ProfileSnapshot {
            userId = Get(result,"userId") as string, email = Get(account,"email") as string,
            workspaceId = Get(Get(result,"workspaceRouting") as Json,"chatgptAccountId") as string,
            workspace = Get(account,"workspaceName") as string, plan = Get(account,"planType") as string
        };
        if (String.IsNullOrWhiteSpace(info.userId) && String.IsNullOrWhiteSpace(info.email)) throw new UserError(Invalid);
        return info;
    }

    static RateWindow[] Windows(Json result)
    {
        var limits=Get(Get(result,"rateLimitsByLimitId") as Json,"codex") as Json ?? Get(result,"rateLimits") as Json;
        var id=Get(limits,"limitId");
        if(id!=null && !Equals(id,"codex")) return null;
        var windows=new List<RateWindow>();
        foreach(var key in new[]{"primary","secondary"}){
            var w=Get(limits,key) as Json;
            var used=Get(w,"usedPercent");
            var minutes=Get(w,"windowDurationMins");
            var reset=Get(w,"resetsAt");
            if(!(used is int) || (int)used<0 || (int)used>100 || !(minutes is int) || (int)minutes<=0 ||
                !(reset is int || reset is long) || Convert.ToInt64(reset)<=0 || Convert.ToInt64(reset)>253402300799L) continue;
            windows.Add(new RateWindow {usedPercent=(int)used,windowDurationMins=(int)minutes,resetsAt=Convert.ToInt64(reset)});
        }
        return windows.Count==0?null:windows.ToArray();
    }

    public async Task<ProfileSnapshot> Read(CancellationToken ct)
    {
        var snapshot=await Run(ct, 45, async stop => {
            var first = await Identity(stop).ConfigureAwait(false);
            var result = await Call("account/usage/read", null, stop).ConfigureAwait(false);
            var last = await Identity(stop).ConfigureAwait(false);
            if (last.userId != first.userId || last.email != first.email || last.workspaceId != first.workspaceId || last.workspace != first.workspace)
                throw new UserError("The active account changed during the update. Refresh to try again.");
            var summary = Get(result,"summary") as Json;
            if (summary == null) throw new UserError(Invalid);
            var total = Get(summary,"lifetimeTokens");
            if (total != null) last.lifetimeTokens = Count(total);
            var days = (Get(result,"dailyUsageBuckets") ?? new object[0]) as System.Collections.IList;
            if (days == null) throw new UserError(Invalid);
            last.dailyUsageBuckets = days.Cast<Json>().Select(day => {
                var date = Get(day,"startDate") as string;
                if (String.IsNullOrWhiteSpace(date)) throw new UserError(Invalid);
                return new Daily { startDate = date, tokens = Count(Get(day,"tokens")) };
            }).ToArray();
            return last;
        }).ConfigureAwait(false);
        // Optional quota reads must not turn a successful usage refresh into an error.
        if(!String.IsNullOrWhiteSpace(snapshot.userId) && !String.IsNullOrWhiteSpace(snapshot.workspaceId)){
            try {
                snapshot.limits=await Run(ct,4,async stop=>{
                    var result=await Call("account/rateLimits/read",null,stop).ConfigureAwait(false);
                    var after=await Identity(stop).ConfigureAwait(false);
                    return after.userId==snapshot.userId && after.workspaceId==snapshot.workspaceId?Windows(result):null;
                }).ConfigureAwait(false);
            } catch(UserError) {}
        }
        return snapshot;
    }

    public Task<ProfileSnapshot> Login(CancellationToken ct)
    {
        if (!managed) throw new UserError("Your existing Codex session is read-only.");
        return Run(ct, 300, async stop => {
            var result = await Call("account/login/start", new { type = "chatgpt" }, stop).ConfigureAwait(false);
            if(!Equals(Get(result,"type"), "chatgpt")) throw new UserError(Invalid);
            await BrowserLogin(result,stop).ConfigureAwait(false);
            return await Identity(stop).ConfigureAwait(false);
        });
    }

    async Task BrowserLogin(Json result,Task stop)
    {
        loginId = (Get(result,"loginId") ?? Get(result,"login_id")) as string;
        Uri url;
        if (String.IsNullOrWhiteSpace(loginId) ||
            !Uri.TryCreate((Get(result,"authUrl") ?? Get(result,"auth_url")) as string, UriKind.Absolute, out url) ||
            url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
            (url.Host != "auth.openai.com" && url.Host != "chatgpt.com"))
            throw new UserError("Codex did not return a valid OpenAI sign-in link. Update Codex and retry.");
        if (stop.IsCompleted) throw new OperationCanceledException();
        try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception) { throw new UserError("Could not open the default browser. Check your Windows browser settings."); }
        while (true) {
            var message = await Receive(stop).ConfigureAwait(false);
            var args = Get(message,"params") as Json;
            if (!Equals(Get(message,"method"), "account/login/completed") || !Equals(Get(args,"loginId"), loginId)) continue;
            loginId = null;
            if (!Equals(Get(args,"success"),true))
                throw new UserError("ChatGPT sign-in did not finish. Try again and approve the connection in your browser.");
            return;
        }
    }

    public Task<CliSession[]> Sessions(bool add,CancellationToken ct)
    {
        if(managed) throw new UserError("Open Codex sessions on this PC instead.");
        return Run(ct,add?300:45,async stop=>{
            if(add) {
                var result=await Call("accountSession/add",new {switchToAddedAccount=false},stop).ConfigureAwait(false);
                await BrowserLogin(result,stop).ConfigureAwait(false);
            }
            var response=await Call("accountSession/list",new {refreshWorkspaceMetadata=true},stop).ConfigureAwait(false);
            var list=Get(response,"sessions") as System.Collections.IList;
            if(list==null) throw new UserError(Invalid);
            var choices=new List<CliSession>();
            bool multi=Equals(Get(response,"supportsChatgptAccountSwitching"),true);
            foreach(var session in list.OfType<Json>()) {
                var saved=Get(session,"sessionId") as string;
                var workspaces=Get(session,"workspaces") as System.Collections.IList;
                if(String.IsNullOrEmpty(saved) || workspaces==null) continue;
                bool active=Equals(Get(session,"isActive"),true);
                var name=Get(session,"email") as string ?? Get(session,"displayName") as string ?? "Codex login";
                foreach(var w in workspaces.OfType<Json>()) {
                    var account=Get(w,"accountId") as string;
                    if(String.IsNullOrEmpty(account) || Equals(Get(w,"isDeactivated"),true)) continue;
                    var kind=Get(w,"kind") as string;
                    var label=kind=="personal"?"Personal":Get(w,"name") as string;
                    choices.Add(new CliSession {
                        session=saved,account=account,user=Get(session,"userId") as string,workspaceKind=kind,
                        label=name+" · "+(String.IsNullOrWhiteSpace(label)?"Workspace "+(choices.Count+1):label),
                        active=active && Equals(account,Get(session,"selectedWorkspaceAccountId")),
                        disabled=!active && !multi,canAdd=multi
                    });
                }
            }
            return choices.ToArray();
        });
    }

    public Task<ProfileSnapshot> Activate(CliSession choice,CancellationToken ct)
    {
        if(managed || choice.disabled || choice.active) throw new UserError("Choose an available Codex login.");
        return Run(ct,300,async stop=>{
            var result=await Call("accountSession/switch",new {sessionId=choice.session,accountId=choice.account,allowBrowserLogin=true},stop).ConfigureAwait(false);
            if(result.ContainsKey("auth_url") || result.ContainsKey("authUrl")) await BrowserLogin(result,stop).ConfigureAwait(false);
            var profile=await Identity(stop).ConfigureAwait(false);
            if(profile.workspaceId!=choice.account || (!String.IsNullOrEmpty(choice.user) && profile.userId!=choice.user))
                throw new UserError("Codex didn’t confirm the selected account. Refresh and check the active login before continuing.");
            return profile;
        });
    }

    string sessionId;
    string[] alternatives;

    public Task<string[]> OtherWorkspaces(ProfileSnapshot current,CancellationToken ct)
    {
        if(!managed) throw new UserError("Your existing Codex session is read-only.");
        return Run(ct,30,async stop=>{
            var result=await Call("accountSession/list",new {refreshWorkspaceMetadata=true},stop).ConfigureAwait(false);
            var sessions=Get(result,"sessions") as System.Collections.IList;
            var active=sessions==null?null:sessions.OfType<Json>().SingleOrDefault(s=>Equals(Get(s,"isActive"),true));
            sessionId=Get(active,"sessionId") as string;
            var choices=Get(active,"workspaces") as System.Collections.IList;
            if(choices==null || String.IsNullOrEmpty(sessionId)) return new string[0];
            var available=choices.OfType<Json>().Where(w=>Get(w,"accountId") is string &&
                !Equals(Get(w,"accountId"),current.workspaceId) &&
                !Equals(Get(w,"accountId"),Get(active,"selectedWorkspaceAccountId")) &&
                !Equals(Get(w,"isDeactivated"),true) && !Equals(Get(w,"canAccessWithSession"),false)).ToArray();
            alternatives=available.Select(w=>(string)Get(w,"accountId")).ToArray();
            return available.Select((w,i)=>Equals(Get(w,"kind"),"personal")?"Personal":
                String.IsNullOrWhiteSpace(Get(w,"name") as string)?"Workspace "+(i+1):(string)Get(w,"name")).ToArray();
        });
    }

    public Task<ProfileSnapshot> SelectWorkspace(int index,CancellationToken ct)
    {
        if(!managed || alternatives==null || index<0 || index>=alternatives.Length)
            throw new UserError("Invalid workspace selection.");
        return Run(ct,45,async stop=>{
            string accountId=alternatives[index];
            await Call("accountSession/switch",new {sessionId,accountId,allowBrowserLogin=false},stop).ConfigureAwait(false);
            var selected=await Identity(stop).ConfigureAwait(false);
            if(selected.workspaceId!=accountId) throw new UserError("Codex did not confirm the selected workspace. Sign in to it in the browser and retry.");
            return selected;
        });
    }

    public Task Logout(CancellationToken ct)
    {
        if (!managed) throw new UserError("Your existing Codex session is read-only.");
        return Run(ct, 30, stop => Call("account/logout", null, stop));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed,1) != 0 || server == null) return;
        try {
            if (loginId != null) Send(new { id = ++nextId, method = "account/login/cancel", @params = new { loginId } });
            server.StandardInput.Close();
        } catch (Exception) {}
        try {
            if (!server.WaitForExit(400)) { server.Kill(); server.WaitForExit(1000); }
        } catch (InvalidOperationException) {}
        finally { server.Dispose(); }
    }
}
