using System;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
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
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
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
        if (active != null) active.Cancel();
    }

    void Reply(object payload)
    {
        if (closed) return;
        try { web.PostWebMessageAsJson(json.Serialize(payload)); }
        catch (InvalidOperationException) { }
    }

    async void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (closed || e.Source != App.Home || web.Source != App.Home) return;
        Command c;
        try { c = json.Deserialize<Command>(e.WebMessageAsJson); }
        catch (Exception) { return; }
        if (c == null || c.request < 1) return;
        int request = c.request;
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
        active = new CancellationTokenSource(TimeSpan.FromMinutes(c.action=="add"?5:3));
        try {
            if(c.action=="locate") {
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
            var result=await profiles.Run(c.action,c.id,active.Token);
            Reply(new { request,result });
        }
        catch (UserError ex) { Reply(new { request,error=ex.Message }); }
        catch (OperationCanceledException) { Reply(new { request,error="The request was canceled or timed out." }); }
        catch (Exception) { Reply(new { request,error="Could not update profiles. Check Codex, your connection and local storage." }); }
        finally { active.Dispose(); active = null; }
    }
}
