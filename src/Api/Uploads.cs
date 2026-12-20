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
        return !ops.Paused(s) && s.Production==item.Id && s.Revision==c.Revision && c.Revision==1 &&
            approval!=null && approval.Data.At==s.At && (s.Bound==null || s.Bound==approval) &&
            c.Publishing is {DryRun:true,Mode:"manual"};
    }

    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapPost("/slots/{id:guid}/uploads",async (Guid id,UploadInput input)=>{
            if(input.Outcome is not ("ok" or "disconnect" or "lost")) return Results.BadRequest();
            var item=await Item(id,store,db);
            if(item==null) return Results.Conflict();
            var channel=(await store.Channel("space-demo"))!;
            return await store.Update<Operations>(Operations.Key,ops=>{
                var s=ops.Slots[id];
                if(!Allowed(ops,s,item,store,channel) || input.Destination!=ops.Link?.Destination)
                    return Results.Conflict();
                if(s.State is "unknown" or "private") return Results.Ok(s);
                if(s.State is not ("planned" or "interrupted")) return Results.Conflict();
                var size=new FileInfo(Fixture.Store.Resolve(new("space-demo",item.Id,item.Edition),"video.mp4")).Length;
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
                    s.Processed=true;
                    s.State=input.Outcome=="lost"?"unknown":"private";
                    if(s.State=="private") s.Video=s.RemoteId;
                }
                return Results.Ok(s);
            });
        });
        app.MapPost("/slots/{id:guid}/reconciliations",(Guid id)=>store.Update<Operations>(Operations.Key,o=>{
            if(!o.Slots.TryGetValue(id,out var s)) return Results.NotFound();
            s.Observe(o.Now(store));
            if(s.State=="unknown" && s.RemoteId!=null) {
                s.Video=s.RemoteId;
                s.State="private";
            }
            return Results.Ok(s);
        }));
    }
}
