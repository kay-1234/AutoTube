using System.Security.Cryptography;
using System.Text;

record Target(string Destination);
record Callback(string State,string Destination);
record Advance(int Seconds);
record Challenge(string Digest,string Destination,DateTimeOffset Until);
record Grant(Guid Id,string Destination,DateTimeOffset Until,int Revision);

partial class Operations {
    public const string Root="/channels/space-demo";
    public const string Key="operations:space-demo";
    public DateTimeOffset? Virtual {get;set;}
    public Challenge? Pending {get;set;}
    public Grant? Link {get;set;}
    public DateTimeOffset Now(FixtureStore store)=>Virtual??store.Now;
    public bool Valid(FixtureStore store,int revision)=>Link!=null && Link.Until>Now(store) && Link.Revision==revision;
    public object Connection(FixtureStore store,int revision)=>new {
        destination=Link?.Destination,grant=Link?.Id,valid=Valid(store,revision),until=Link?.Until,now=Now(store),dryRun=true
    };
}

static class Connections {
    static string Digest(HttpContext ctx,string state)=>Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(ctx.Request.Cookies["at_session"]+"|"+state)));

    public static void Map(WebApplication app,FixtureStore store) {
        const string root=Operations.Root;
        Task<IResult> Change(Func<Operations,IResult> action)=>store.Update(Operations.Key,action);
        app.MapPost(root+"/clock",(Advance step)=>Change(o=>{
            if (step.Seconds is <0 or >604800 || o.Now(store).Year>=2099) return Results.BadRequest();
            o.Virtual=o.Now(store).AddSeconds(step.Seconds);
            return Results.Ok(new {now=o.Virtual});
        }));
        app.MapPost(root+"/authorizations",(Target target,HttpContext ctx)=>Change(o=>{
            if (target.Destination is not ("demo-jp" or "demo-alt")) return Results.BadRequest();
            var state=SecretFiles.Token();
            o.Pending=new(Digest(ctx,state),target.Destination,o.Now(store).AddMinutes(5));
            return Results.Ok(new {state,until=o.Pending.Until});
        }));
        app.MapPost(root+"/callbacks",async (Callback input,HttpContext ctx)=>{
            var revision=(await store.Channel("space-demo"))!.Revision;
            return await Change(o=>{
                var pending=o.Pending;
                if (pending==null || pending.Digest!=Digest(ctx,input.State)) return Results.Conflict();
                o.Pending=null;
                if (pending.Until<=o.Now(store) || pending.Destination!=input.Destination) return Results.Conflict();
                o.Link=new(Guid.NewGuid(),input.Destination,o.Now(store).AddHours(1),revision);
                return Results.Ok(o.Connection(store,revision));
            });
        });
        app.MapGet(root+"/connection",async ()=>{
            var o=await store.Read<Operations>(Operations.Key);
            return Results.Ok(o.Connection(store,(await store.Channel("space-demo"))!.Revision));
        });
        app.MapPost(root+"/refreshes",async ()=>{
            var revision=(await store.Channel("space-demo"))!.Revision;
            return await Change(o=>{
                if (o.Link==null || o.Link.Revision!=revision) return Results.Conflict();
                o.Link=o.Link with {Until=o.Now(store).AddHours(1)};
                return Results.Ok(o.Connection(store,revision));
            });
        });
        app.MapDelete(root+"/connection",()=>Change(o=>{
            o.Pending=null;
            o.Link=null;
            return Results.Ok(o.Connection(store,0));
        }));
    }
}
