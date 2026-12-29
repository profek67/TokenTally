using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Web.Script.Serialization;

class ModelUsageTest
{
    static string Event(int total,int input,int cached,int output)
    {
        return new JavaScriptSerializer().Serialize(new {timestamp="2026-02-02T00:30:00+02:00",type="event_msg",
            payload=new {type="token_count",info=new {total_token_usage=new {total_tokens=total},
            last_token_usage=new {total_tokens=input+output,input_tokens=input,cached_input_tokens=cached,output_tokens=output}}}})+"\n";
    }
    static void Main(string[] args)
    {
        var usage=new ModelUsage();
        if(args.Length>0){
            var timer=Stopwatch.StartNew();
            var rows=usage.Read(args[0]);
            Console.WriteLine("{0} groups in {1}ms",rows.Length,timer.ElapsedMilliseconds);
            foreach(var model in rows.Select(b=>b.model).Distinct()) Console.WriteLine(model);
            timer.Restart();
            usage.Read(args[0]);
            Console.WriteLine("Second scan {0}ms",timer.ElapsedMilliseconds);
            return;
        }
        string root=Path.Combine(Path.GetTempPath(),"TokenTally-"+Guid.NewGuid().ToString("N"));
        var dir=Directory.CreateDirectory(Path.Combine(root,"sessions"));
        var file=Path.Combine(dir.FullName,"rollout-test.jsonl");
        try {
            var context="{\"type\":\"turn_context\",\"payload\":{\"model\":\"gpt-test\"}}\n";
            string count=Event(22,20,10,2);
            File.WriteAllText(file,context+new string('a',90000)+"\n"+count+count+"{bad\n"+Event(27,3,12,2)+context.Replace("test","second")+Event(300032,300000,0,5).TrimEnd());
            var first=usage.Read(root).Single();
            if(first.date!="2026-02-01" || first.input!=20 || first.output!=2 || first.cached!=10 || first.model!="gpt-test" || first.longContext) throw new Exception("Incorrect usage");
            File.AppendAllText(file,"\n");
            var second=usage.Read(root);
            if(second.Length!=2 || !second.Any(b=>b.longContext && b.model=="gpt-second") || usage.Read(root).Sum(b=>b.input)!=300020) throw new Exception("Append or repeat");
            Console.WriteLine("PASS local usage, UTC, cache, repeated events, long contexts and partial writes");
        } finally {File.Delete(file);dir.Delete();Directory.Delete(root);}
    }
}
