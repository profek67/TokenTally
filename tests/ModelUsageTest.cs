using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

class ModelUsageTest
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ModelUsage.ZstdDll,CallingConvention=CallingConvention.Cdecl)]
    static extern ulong ZSTD_compress([Out] byte[] dst,ulong capacity,byte[] src,ulong length,int level);
    static byte[] Pack(string text)
    {
        var src=Encoding.UTF8.GetBytes(text);
        var dst=new byte[src.Length*2+1024];
        ulong length=ZSTD_compress(dst,(ulong)dst.Length,src,(ulong)src.Length,1);
        if(length>(ulong)dst.Length) throw new Exception("Could not compress fixture");
        return dst.Take((int)length).ToArray();
    }
    static string Event(int total,int input,int cached,int output)
    {
        return new JavaScriptSerializer().Serialize(new {timestamp="2026-02-02T00:30:00+02:00",type="event_msg",
            payload=new {type="token_count",info=new {total_token_usage=new {total_tokens=total},
            last_token_usage=new {total_tokens=input+output,input_tokens=input,cached_input_tokens=cached,output_tokens=output}}}})+"\n";
    }
    static string Header(string user,string account)
    {
        return new JavaScriptSerializer().Serialize(new {type="session_meta",payload=new {
            id=Guid.NewGuid(),account_scoped=true,creator_user_id=user,creator_account_id=account}})+"\n";
    }
    static void Main()
    {
        var usage=new ModelUsage();
        var owners=new Dictionary<Tuple<string,string>,string> {
            {Tuple.Create("local-user","personal"),"pc"},
            {Tuple.Create("local-user","team"),"managed"}
        };
        string root=Path.Combine(Path.GetTempPath(),"TokenTally-"+Guid.NewGuid().ToString("N"));
        var dir=Directory.CreateDirectory(Path.Combine(root,"sessions"));
        string managed=Path.Combine(root,"managed");
        var archive=Directory.CreateDirectory(Path.Combine(managed,"archived_sessions"));
        var homes=new[]{managed,root};
        var file=Path.Combine(dir.FullName,"rollout-test.jsonl");
        try {
            var context="{\"type\":\"turn_context\",\"payload\":{\"model\":\"gpt-test\"}}\n";
            string count=Event(22,20,10,2);
            string header=Header("local-user","personal");
            File.WriteAllText(file,header+context+new string('a',90000)+"\n"+count+count+"{bad\n"+Event(27,3,12,2)+context.Replace("test","second")+Event(300032,300000,0,5).TrimEnd());
            var first=usage.Read(homes,owners).Single();
            if(first.profile!="pc" || first.date!="2026-02-01" || first.input!=20 || first.output!=2 || first.cached!=10 || first.model!="gpt-test" || first.longContext) throw new Exception("Incorrect usage");
            File.AppendAllText(file,"\n");
            var second=usage.Read(homes,owners);
            if(second.Length!=2 || !second.Any(b=>b.longContext && b.model=="gpt-second") || usage.Read(homes,owners).Sum(b=>b.input)!=300020) throw new Exception("Append or repeat");
            Console.WriteLine("PASS local usage, UTC, cache, repeated events, long contexts and partial writes");
            File.WriteAllText(Path.Combine(archive.FullName,"rollout-copy.jsonl"),header+context+count);
            File.WriteAllText(Path.Combine(archive.FullName,"rollout-one.jsonl"),Header("local-user","team")+context+count);
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-fork.jsonl"),Header("local-user","team")+header+context+count);
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-wrong.jsonl"),Header("unknown-user","team")+context+count);
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-no-id.jsonl"),context+count);
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-unscoped.jsonl"),Header("local-user","team").Replace("true","false")+context+count);
            var combined=usage.Read(homes,owners);
            if(combined.Length!=3 || combined.Single(b=>b.profile=="managed").input!=40 || combined.Sum(b=>b.input)!=300060)
                throw new Exception("Account matching or duplicate session");
            var result=new JavaScriptSerializer().Serialize(combined);
            if(result.Contains("local-user") || result.Contains("personal")) throw new Exception("Account ID leaked");
            var packed=Path.Combine(archive.FullName,"rollout-older.jsonl.zst");
            var bytes=Pack(Header("local-user","team")+context+count+new string('x',200000)+"\n"+Event(45,21,5,2));
            File.WriteAllBytes(packed,bytes);
            File.WriteAllBytes(Path.Combine(archive.FullName,"rollout-duplicate.jsonl.zst"),Pack(header+context+count));
            File.WriteAllBytes(Path.Combine(archive.FullName,"rollout-corrupt.jsonl.zst"),new byte[]{1,2,3});
            for(int i=0;i<2;i++)
                if(usage.Read(homes,owners).Sum(b=>b.input)!=300101) throw new Exception("Compressed sessions or cache");
            File.WriteAllBytes(packed,bytes.Take(bytes.Length-1).ToArray());
            if(usage.Read(homes,owners).Sum(b=>b.input)!=300060) throw new Exception("Truncated compressed data was used");
            File.WriteAllBytes(packed,bytes);
            if(usage.Read(homes,owners).Sum(b=>b.input)!=300101) throw new Exception("Repaired session not rescanned");
            var cached=(IDictionary)typeof(ModelUsage).GetField("files",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(usage);
            if(!cached.Contains(packed)) throw new Exception("Compressed session was not cached");
            File.Delete(packed);
            usage.Read(homes,owners);
            if(cached.Contains(packed)) throw new Exception("Removed session stayed in memory");
            Console.WriteLine("PASS compressed history, duplicate copies, corrupt archives and rescan");
            owners.Remove(Tuple.Create("local-user","personal"));
            owners[Tuple.Create("local-user","team")]="pc";
            var switched=usage.Read(new[]{root},owners).Single();
            if(switched.profile!="pc" || switched.input!=20) throw new Exception("Stale owner after switch");
            owners[Tuple.Create("unknown-user","team")]="added";
            if(usage.Read(new[]{root},owners).Single(b=>b.profile=="added").input!=20)
                throw new Exception("Previously excluded account was not rescanned");
            Console.WriteLine("PASS linked homes, account-scoped headers, fork ownership, deduplication and switched profiles");
            var replay=Path.Combine(dir.FullName,"rollout-replay.jsonl");
            string creator=Header("live-user","personal");
            string next=Event(44,20,10,2).Replace("2026-02-02","2026-02-03");
            File.WriteAllText(replay,creator+context+count+context.Replace("test","new")+next);
            owners.Clear();
            owners[Tuple.Create("live-user","personal")]="pc";
            File.WriteAllBytes(Path.Combine(archive.FullName,"rollout-replay-copy.jsonl.zst"),Pack(creator+context+count));
            usage.Read(homes,owners);
            File.AppendAllText(replay,count+next);
            var totals=usage.Read(homes,owners);
            var last=usage.Live.Single();
            if(totals.Length!=2 || totals.Sum(b=>b.input+b.output)!=44 || last.model!="gpt-new" ||
                last.profile!="pc" || last.sessionTokens!=44 ||
                last.lastActive!=new DateTimeOffset(2026,2,2,22,30,0,TimeSpan.Zero).ToUnixTimeMilliseconds())
                throw new Exception("Replayed counters changed the session or UTC totals");
            string recent=count.Replace("2026-02-02","2026-02-04");
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-new.jsonl"),Header("live-user","team")+context+recent);
            string child=Header("live-user","personal").Replace("\"account_scoped\":true","\"source\":{\"subagent\":{}},\"account_scoped\":true");
            File.WriteAllText(Path.Combine(dir.FullName,"rollout-child.jsonl"),child+context+recent);
            owners[Tuple.Create("live-user","team")]="work";
            usage.Read(homes,owners);
            if(usage.Live.Length!=2 || usage.Live[0].profile!="work" || usage.Live[1].sessionTokens!=44)
                throw new Exception("Latest session per profile");
            string encoded=new JavaScriptSerializer().Serialize(usage.Live);
            if(encoded.Contains("live-user") || encoded.Contains("personal") || encoded.Contains("team"))
                throw new Exception("Live session exposed an account identifier");
            owners.Clear();
            if(usage.Read(homes,owners).Length!=0 || usage.Live.Length!=0) throw new Exception("Unlinked session");
            Console.WriteLine("PASS replay counters, latest active models, UTC activity and cleared identities");
        } finally {
            foreach(var f in dir.GetFiles()) f.Delete();
            foreach(var f in archive.GetFiles()) f.Delete();
            dir.Delete();archive.Delete();Directory.Delete(managed);Directory.Delete(root);
        }
    }
}
