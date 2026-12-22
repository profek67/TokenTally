using System;
using System.Threading;
using System.Web.Script.Serialization;
class UserError : Exception { public UserError(string message):base(message){} }
class ProfileRead
{
    static void Main(string[] args){
        var api=new Profiles(args[0]);
        using(var limit=new CancellationTokenSource(45000)){
            var json=new JavaScriptSerializer();
            var result=api.Run("refresh",null,limit.Token).GetAwaiter().GetResult();
            var items=json.Deserialize<Row[]>(json.Serialize(result));
            if(items.Length!=1||items[0].error!=null||items[0].tokens==null)
                throw new Exception("Could not read profile: "+items[0].error);
            Console.WriteLine("Live lifetime profile total: "+items[0].tokens);
            var saved=api.Run("list",null,limit.Token).GetAwaiter().GetResult();
            if(json.Serialize(result)!=json.Serialize(saved))throw new Exception("cache mismatch");
            Console.WriteLine("PASS encrypted cache");
        }
    }
    class Row { public string tokens {get;set;} public string error {get;set;} }
}
