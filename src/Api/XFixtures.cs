record XRequest(Guid Job,int Revision,string Region,bool Regional,bool Counts,bool MockKey,bool Simulate429);

static class XFixtures {
    public static void Map(WebApplication app,FixtureStore store) {
        app.MapPost("/channels/{id}/x-fixtures",async (string id,XRequest input)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            if (input.Revision!=c.Revision) return Results.Conflict();
            if (input.Job==Guid.Empty || input.Region is not ("JP" or "US")) return Results.BadRequest();
            if (!input.MockKey || !(input.Regional || input.Counts))
                return Results.Ok(new {state="disabled",calls=0});
            return await store.Update<Ledger>("budget:"+id,ledger=>{
                var now=store.Now;
                if (ledger.XRetryAt>now)
                    return Results.Json(new {state="rateLimited",calls=0,nextAt=ledger.XRetryAt},statusCode:429);
                if (ledger.XRequests.TryGetValue(input.Job,out var previous))
                    return previous==input ? Results.Ok(new {state="duplicate",calls=0}):Results.Conflict();
                var calls=0;
                foreach (var product in new[]{"x-region","x-count"}) {
                    if (product=="x-region" ? !input.Regional : !input.Counts) continue;
                    var quote=new Quote(Guid.NewGuid(),c.Revision,1,product);
                    var entry=ledger.Reserve(quote,c,now)!;
                    if (entry.State=="budget") return Results.Ok(new {state="budget",calls});
                    calls++;
                    ledger.XRequests[input.Job]=input;
                    ledger.Settle(entry.Job,0,input.Simulate429 ? 0:entry.Estimate);
                    if (input.Simulate429) {
                        ledger.XRetryAt=now.AddMinutes(1);
                        return Results.Json(new {state="rateLimited",calls,nextAt=ledger.XRetryAt},statusCode:429);
                    }
                    var key=$"x-{c.Revision}-{product}-{input.Region}";
                    ledger.XTopics.RemoveAll(t=>t.Id==key);
                    ledger.XTopics.Add(new(key,product,input.Region=="JP"?"月":"Moon",
                        input.Region+(product=="x-count"?" · 120件":" · 地域トレンド"),now,c.Genre));
                }
                return Results.Ok(new {state="ok",calls});
            });
        });
    }
}
