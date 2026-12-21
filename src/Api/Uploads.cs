using Npgsql;

record UploadInput(string Outcome,string Destination);
partial class Slot {
    public Guid? Session {get;set;}
    public Approval? Bound {get;set;}
    public long Offset {get;set;}
    public int Starts {get;set;}
    public string? Video {get;set;}
    public string? RemoteId {get;set;}
    public bool Processed {get;set;}
}

static class Uploads {
    public static async Task<LibraryItem?> Item(Guid id,FixtureStore store,NpgsqlDataSource db) {
        var ops=await store.Read<Operations>(Operations.Key);
        return ops.Slots.GetValueOrDefault(id)?.Production is Guid production
            ? await Library.Find(db,production) : null;
    }

    public static bool Allowed(Operations ops,Slot s,LibraryItem item,FixtureStore store,Channel c) {
        var approval=ops.Current(item,store);
        return !ops.Paused(s) && s.Production==item.Id && s.Revision==c.Revision && c.Revision==Scope.Revision &&
            approval!=null && approval.Data.At==s.At && (s.Bound==null || s.Bound==approval) &&
            c.Publishing is {DryRun:true,Mode:"manual"};
    }

    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapPost("/slots/{id:guid}/uploads",async (Guid id,UploadInput input)=>{
            if(input.Outcome is not ("ok" or "disconnect" or "lost")) return Results.BadRequest();
            var item=await Item(id,store,db);
            if(item==null) return Results.Conflict();
            var channel=(await store.Channel(Scope.Id))!;
            var ledger=await store.Read<Ledger>("budget:"+Scope.Id);
            var month=store.Now.ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM");
            if(ledger.Paused || ledger.Entries.Where(e=>e.Month==month).Sum(e=>e.Actual??e.Estimate)>=channel.Budget.MonthlyLimit)
                return Results.Conflict(new {code="budget"});
            return await store.Update<Operations>(Operations.Key,ops=>{
                var s=ops.Slots[id];
                if(!Allowed(ops,s,item,store,channel) || input.Destination!=ops.Link?.Destination)
                    return Results.Conflict();
                if(s.State is "unknown" or "private") return Results.Ok(s);
                if(s.State is not ("planned" or "interrupted")) return Results.Conflict();
                var size=new FileInfo(Fixture.Store.Resolve(new(Scope.Id,item.Id,item.Edition),"video.mp4")).Length;
                if(s.Session==null) {
                    s.Session=Guid.NewGuid();
                    s.Bound=ops.Current(item,store);
                    s.Starts++;
                }
                // Local receiver acknowledges a byte range, never a network request.
                if(input.Outcome=="disconnect") {
                    s.Offset+=(size-s.Offset)/2;
                    s.State="interrupted";
                } else {
                    s.Offset=size;
                    s.RemoteId="fixture-"+s.Session;
                    ops.Receiver[id]=new("private",null);
                    s.Processed=true;
                    s.State=input.Outcome=="lost"?"unknown":"private";
                    if(s.State=="private") s.Video=s.RemoteId;
                }
                return Results.Ok(s);
            });
        });
        app.MapPost("/slots/{id:guid}/reconciliations",(Guid id,Probe probe)=>store.Update<Operations>(Operations.Key,o=>{
            if(probe.Outcome is not ("ok" or "unavailable")) return Results.BadRequest();
            if(!o.Slots.TryGetValue(id,out var s)) return Results.NotFound();
            if(probe.Outcome=="unavailable" || !o.Observe(s,o.Now(store))) {
                s.Warning="照合不能・再送保留";
                return Results.Json(s,statusCode:202);
            }
            return Results.Ok(s);
        }));
    }
}
