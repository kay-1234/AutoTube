record MotionInput(string Mode,bool Timeout);
record Motion(Guid Task,Guid Draft,string Mode,int Seconds,string State,DateTimeOffset ExpiresAt);

static class Motions {
    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/drafts/{draft:guid}/motions";
        app.MapPost(path,async (Guid draft,MotionInput input)=>{
            var scriptChannel=await store.Channel("space-demo");
            if (scriptChannel is not {Revision:1}) return Results.Conflict();
            return await store.Update<Ledger>("budget:space-demo",ledger=>{
                if (!ledger.Drafts.TryGetValue(draft,out var script) || script.Plan==null) return Results.NotFound();
                var seconds=input.Mode switch {"still"=>0,"intro"=>5,"full"=>script.Plan.Story.Duration,_=>-1};
                if (seconds<0 || seconds==0 && input.Timeout) return Results.BadRequest();
                var prior=ledger.Motions.Values.SingleOrDefault(m=>m.Draft==draft && m.Mode==input.Mode);
                if (prior!=null) return Results.Ok(prior);
                var job=Guid.NewGuid();
                if (seconds>0) {
                    var entry=ledger.Reserve(new(job,1,seconds,"fixture"),scriptChannel!,store.Now);
                    if (entry?.State!="reserved") return Results.Conflict(new {code="budget"});
                    ledger.Settle(job,0,input.Timeout ? null:entry.Estimate);
                }
                var motion=new Motion(job,draft,input.Mode,seconds,input.Timeout?"confirmFallback":"pending",store.Now.AddHours(1));
                ledger.Motions.Add(job,motion);
                return Results.Ok(motion);
            });
        });
        app.MapGet(path+"/{task:guid}",async (Guid draft,Guid task)=>{
            var ledger=await store.Read<Ledger>("budget:space-demo");
            if (!ledger.Motions.TryGetValue(task,out var m) || m.Draft!=draft) return Results.NotFound();
            if (m.State=="confirmFallback") return Results.Ok(m);
            if (store.Now>=m.ExpiresAt) return Results.StatusCode(410);
            return Results.Ok(m with {State="ready"});
        });
    }
}
