using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

public class UserError : Exception
{
    public UserError(string message) : base(message) { }
}

sealed class Bridge
{
    public class Command
    {
        public int request { get; set; }
        public string action { get; set; }
        public string id { get; set; }
    }

    readonly Profiles profiles;
    readonly ChatWindows chats = new ChatWindows();
    readonly ModelUsage models = new ModelUsage();
    bool readingModels;
    readonly JavaScriptSerializer json = new JavaScriptSerializer {MaxJsonLength=32*1024*1024};
    readonly CoreWebView2 web;
    CancellationTokenSource active;
    int pending;
    bool closed;
    TaskCompletionSource<int> selection;

    public Bridge(CoreWebView2 web, string root)
    {
        this.web = web;
        profiles = new Profiles(root);
        profiles.PickWorkspace=Pick;
        web.WebMessageReceived += Receive;
    }

    async Task<int> Pick(string[] names,CancellationToken ct)
    {
        var source=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        selection=source;
        try {
            using(ct.Register(()=>source.TrySetCanceled())) {
                Reply(new {request=pending,workspaces=names});
                return await source.Task;
            }
        } finally { selection=null; }
    }

    public void Close()
    {
        closed = true;
        chats.Dispose();
        if (active != null) active.Cancel();
    }

    void Reply(object payload)
    {
        if (closed) return;
        try { web.PostWebMessageAsJson(json.Serialize(payload)); }
        catch (InvalidOperationException) { }
    }

    static void SaveExport(string action,string payload)
    {
        bool png=action=="savePng";
        string extension=png?".png":".csv";
        if(String.IsNullOrEmpty(payload) || payload.Length>11184812) throw new UserError("Export must be 8 MB or smaller.");
        byte[] data;
        try { data=Convert.FromBase64String(payload); }
        catch(FormatException) { throw new UserError("Couldn’t decode the exported file."); }
        if(data.Length==0 || data.Length>8388608 || (png && !data.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})))
            throw new UserError("Invalid export format or size.");
        using(var pick=new SaveFileDialog {
            Title=png?"Save share card":"Save daily usage",
            FileName="TokenTally-"+DateTime.Now.ToString("yyyy-MM-dd")+extension,
            Filter=png?"PNG image|*.png":"CSV file|*.csv",DefaultExt=extension.Substring(1),
            RestoreDirectory=true,OverwritePrompt=true
        }) {
            if(pick.ShowDialog(Form.ActiveForm)!=DialogResult.OK) throw new OperationCanceledException();
            if(!String.Equals(Path.GetExtension(pick.FileName),extension,StringComparison.OrdinalIgnoreCase))
                throw new UserError("Choose a file ending in "+extension+".");
            try { File.WriteAllBytes(pick.FileName,data); }
            catch(Exception) { throw new UserError("Couldn’t save the file. Choose a writable folder and try again."); }
        }
    }

    async void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (closed || e.Source != App.Home || web.Source != App.Home) return;
        Command c;
        try { c = json.Deserialize<Command>(e.WebMessageAsJson); }
        catch (Exception) { return; }
        if (c == null || c.request < 1) return;
        int request = c.request;
        if(c.action=="launchChat") {
            try {
                chats.Open(profiles.ChatFolder(c.id));
                Reply(new {request,result=true});
            } catch(UserError ex) { Reply(new {request,error=ex.Message}); }
            catch(Exception) { Reply(new {request,error="Couldn’t open ChatGPT. Check the desktop app installation and profile folder."}); }
            return;
        }
        if(c.action=="models") {
            if(readingModels) { Reply(new {request,error="Already reading local model usage."}); return; }
            readingModels=true;
            try {
                Dictionary<Tuple<string,string>,string> owners;
                var homes=profiles.UsageHomes(out owners);
                var buckets=await Task.Run(()=>models.Read(homes,owners));
                Reply(new {request,result=buckets,live=models.Live});
            } catch(Exception) { Reply(new {request,error="Unable to read local Codex usage."}); }
            finally { readingModels=false; }
            return;
        }
        if(c.action=="workspace") {
            int index;
            if(selection!=null && request==pending && Int32.TryParse(c.id,out index)) selection.TrySetResult(index);
            return;
        }
        if (c.action == "cancel")
        {
            if (active != null && pending == request) active.Cancel();
            return;
        }
        if (active != null)
        {
            Reply(new { request, error = "Wait for the current update to finish." });
            return;
        }
        pending = request;
        active = new CancellationTokenSource(TimeSpan.FromMinutes(c.action=="add" || c.action=="activate" || c.action=="sessionAdd"?5:3));
        try {
            if(c.action=="savePng" || c.action=="saveCsv" || c.action=="print") {
                await Task.Yield(); // WebView2 requires the message callback to return before a modal dialog.
                if(closed) return;
                if(c.action=="print") web.ShowPrintUI();
                else SaveExport(c.action,c.id);
                Reply(new { request,result=true });
                return;
            }
            if(c.action=="locate") {
                await Task.Yield();
                if(closed) return;
                using(var pick=new System.Windows.Forms.OpenFileDialog {
                    Title="Select the official Codex CLI or its npm launcher",
                    Filter="Codex CLI|codex.exe;codex.cmd;codex.ps1",
                    RestoreDirectory=true
                }) {
                    if(pick.ShowDialog(System.Windows.Forms.Form.ActiveForm)!=System.Windows.Forms.DialogResult.OK)
                        throw new OperationCanceledException();
                    profiles.Choose(pick.FileName);
                }
                c.action="refresh";
            }
            string folder=null;
            if(c.action=="launchCli") {
                await Task.Yield();
                if(closed) return;
                using(var pick=new FolderBrowserDialog {Description="Choose a project folder to open in Codex"}) {
                    if(pick.ShowDialog(Form.ActiveForm)!=DialogResult.OK) throw new OperationCanceledException();
                    folder=pick.SelectedPath;
                }
            }
            var result=await profiles.Run(c.action,c.id,active.Token,folder);
            Reply(new { request,result });
        }
        catch (UserError ex) { Reply(new { request,error=ex.Message }); }
        catch (OperationCanceledException) { Reply(new { request,error="The request was canceled or timed out." }); }
        catch (Exception) { Reply(new { request,error="Could not update profiles. Check Codex, your connection and local storage." }); }
        finally { active.Dispose(); active = null; }
    }
}
