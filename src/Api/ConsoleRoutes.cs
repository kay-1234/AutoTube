record StopRequest(bool Stopped);
static class ConsoleRoutes {
    public static void Map(WebApplication app,FixtureStore store) {
        app.MapGet("/operations",async ()=>{
            var ops=await store.Read<Operations>(Operations.Key);
            var global=await store.Read<Operations>("operations:space-demo");
            var local=await store.Read<Ledger>("budget:"+Scope.Id);
            return Results.Ok(new {ops.Daily,revision=Scope.Revision,stopped=global.Stopped,paused=local.Paused,name=(await store.Channel(Scope.Id))!.Name,now=ops.Now(store),
                external=ops.Slots.Values.Where(s=>s.State is "scheduled" or "cancelPending" or "schedulePending")});
        });
        app.MapPost("/operations/stop",(StopRequest data)=>store.Update<Operations>("operations:space-demo",o=>{
            o.Stopped=data.Stopped;
            return Results.Ok(new {o.Stopped});
        }));
        app.MapPost("/slots/{id:guid}/stop",(Guid id,StopRequest data)=>store.Update<Operations>(Operations.Key,o=>{
            if(!o.Slots.TryGetValue(id,out var slot)) return Results.NotFound();
            slot.Stopped=data.Stopped;
            return Results.Ok(slot);
        }));
        app.Use(async (ctx,next)=>{
            var route=(ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
            if(ctx.Request.Method=="POST" && route is "/productions" or "/productions/{id:guid}/retry"
                or "/productions/{id:guid}/edits" or "/productions/{id:guid}/repairs"
                or "/channels/space-demo/drafts" or "/drafts/{draft:guid}/motions") {
                var ops=await store.Read<Operations>("operations:space-demo");
                if(ops.Stopped || (await store.Read<Ledger>("budget:"+Scope.Id)).Paused) {ctx.Response.StatusCode=409;return;}
            }
            await next();
        });
    }
}
