using Npgsql;

record ScheduleInput(string Outcome,DateTimeOffset At);
partial class Slot {
    public DateTimeOffset? PublishAt {get;set;}
    public int Publications {get;set;}
    public int ScheduleCalls {get;set;}
    public string? Warning {get;set;}
    public void Observe(DateTimeOffset now) {
        if(State=="schedulePending") { State="scheduled"; Warning=null; }
        if(State=="cancelPending") {
            State="cancelled";
            PublishAt=null;
            Warning=null;
        }
        if(State=="scheduled" && PublishAt<=now) {
            State="published";
            Publications=1;
        }
    }
}

static class Scheduling {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapPost("/slots/{id:guid}/schedules",async (Guid id,ScheduleInput input)=>{
            var item=await Uploads.Item(id,store,db);
            if(item==null) return Results.Conflict();
            var channel=(await store.Channel("space-demo"))!;
            return await store.Update<Operations>(Operations.Key,o=>{
                var s=o.Slots[id];
                if(s.State is "schedulePending" or "cancelPending") return Results.Json(s,statusCode:202);
                s.Observe(o.Now(store));
                var approval=o.Current(item,store);
                if(s.State is not ("private" or "scheduled") || s.Video==null || !s.Processed ||
                    s.Publications!=0 || s.Production!=item.Id || s.Revision!=channel.Revision ||
                    o.Paused(s) || approval==null || s.Bound==null || approval.Grant!=s.Bound.Grant ||
                    approval.Fingerprint!=s.Bound.Fingerprint || approval.Data.At!=input.At ||
                    approval.Data.Visibility!="private" || input.At<=o.Now(store)) {
                    s.Warning="予約条件を再確認してください";
                    return Results.Conflict(new {s.Warning});
                }
                if(s.State=="scheduled" && s.PublishAt==input.At && s.Bound==approval) return Results.Ok(s);
                if(input.Outcome is not ("ok" or "lost")) {
                    s.Warning="疑似予約に失敗しました";
                    return Results.Conflict(new {s.Warning});
                }
                s.Bound=approval;
                s.PublishAt=input.At;
                s.ScheduleCalls++;
                if(input.Outcome=="lost") {
                    s.State="schedulePending";
                    s.Warning="予約結果を照合してください";
                    return Results.Json(s,statusCode:202);
                }
                s.State="scheduled";
                s.Warning=null;
                return Results.Ok(s);
            });
        });
        app.MapPost("/slots/{id:guid}/cancellations",(Guid id,ScheduleInput input)=>
            store.Update<Operations>(Operations.Key,o=>{
                if(!o.Slots.TryGetValue(id,out var s)) return Results.NotFound();
                if(s.State is "schedulePending" or "cancelPending") return Results.Json(s,statusCode:202);
                s.Observe(o.Now(store));
                if(s.State!="scheduled" || !o.Valid(store,s.Revision) || o.Link?.Destination!=s.Bound?.Data.Destination)
                    return Results.Conflict();
                if(input.Outcome=="lost") {
                    s.State="cancelPending";
                    s.Warning="取消確認中";
                    return Results.Json(s,statusCode:202);
                }
                s.State="cancelled";
                s.PublishAt=null;
                s.Warning=null;
                return Results.Ok(s);
            }));
    }
}
