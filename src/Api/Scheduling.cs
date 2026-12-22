using Npgsql;

record ScheduleInput(string Outcome,DateTimeOffset At);
record Probe(string Outcome="ok");
record Receipt(string State,DateTimeOffset? PublishAt);
partial class Operations {
    // Local receiver is authoritative. A lost reply never updates the observed state.
    public Dictionary<Guid,Receipt> Receiver {get;set;}=[];
    public Receipt? ReadRemote(Slot slot,DateTimeOffset now) {
        if(!Receiver.TryGetValue(slot.Id,out var record)) return null;
        if(record.State=="scheduled" && record.PublishAt<=now)
            Receiver[slot.Id]=record=record with {State="published"};
        return record;
    }
    public bool Observe(Slot slot,DateTimeOffset now) {
        var receipt=ReadRemote(slot,now);
        if(receipt==null) return false;
        slot.State=receipt.State;
        slot.PublishAt=receipt.PublishAt;
        slot.Video=slot.RemoteId;
        slot.Publications=receipt.State=="published"?1:0;
        slot.Warning=null;
        return true;
    }
}
partial class Slot {
    public DateTimeOffset? PublishAt {get;set;}
    public DateTimeOffset? RequestedAt {get;set;}
    public int Publications {get;set;}
    public int ScheduleCalls {get;set;}
    public string? Warning {get;set;}
}

static class Scheduling {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        async Task<IResult> Send(Guid id,ScheduleInput input,bool cancel) {
            if(input.Outcome is not ("ok" or "lost" or "notReached" or "failed")) return Results.BadRequest();
            var item=cancel?null:await Uploads.Item(id,store,db);
            var channel=(await store.Channel(Scope.Id))!;
            if(!cancel && !(await store.Read<Ledger>("budget:"+Scope.Id)).CanSend(channel,store.Now))
                return Results.Conflict(new {code="budget"});
            return await store.Update<Operations>(Operations.Key,o=>{
                if(!o.Slots.TryGetValue(id,out var s)) return Results.NotFound();
                if(s.State is "schedulePending" or "cancelPending") return Results.Json(s,statusCode:202);
                if(s.State is not ("private" or "scheduled") || !o.Observe(s,o.Now(store)) ||
                   s.Video==null || s.Bound==null || !o.Valid(store,s.Revision) ||
                   o.Link?.Destination!=s.Bound.Data.Destination || s.Publications!=0) return Results.Conflict();
                if(cancel) {
                    if(s.State!="scheduled") return Results.Conflict();
                } else {
                    if(item==null || !s.Processed || s.Production!=item.Id || s.Revision!=channel.Revision ||
                        o.Paused(s) || o.Current(item,store) is not Approval approval ||
                        approval.Grant!=s.Bound.Grant || approval.Fingerprint!=s.Bound.Fingerprint ||
                        approval.Data.At!=input.At || approval.Data.Visibility!="private" || input.At<=o.Now(store)) {
                        s.Warning="予約条件を再確認してください";
                        return Results.Conflict(new {s.Warning});
                    }
                    if(s.State=="scheduled" && s.PublishAt==input.At && s.Bound==approval) return Results.Ok(s);
                    s.ScheduleCalls++;
                }
                if(input.Outcome=="failed") {
                    s.Warning=cancel?"取消失敗":"予約失敗";
                    return Results.Conflict(new {s.Warning});
                }
                if(input.Outcome!="notReached") {
                    o.Receiver[id]=cancel ? new("cancelled",null) : new("scheduled",input.At);
                    if(!cancel) s.Bound=o.Current(item!,store);
                }
                s.RequestedAt=input.At;
                if(input.Outcome!="ok") {
                    s.State=cancel?"cancelPending":"schedulePending";
                    s.Warning=cancel?"取消確認中":"予約結果を照合してください";
                    return Results.Json(s,statusCode:202);
                }
                o.Observe(s,o.Now(store));
                return Results.Ok(s);
            });
        }
        app.MapPost("/slots/{id:guid}/schedules",(Guid id,ScheduleInput input)=>Send(id,input,false));
        app.MapPost("/slots/{id:guid}/cancellations",(Guid id,ScheduleInput input)=>Send(id,input,true));
    }
}
