using Npgsql;

// Request-local selection. Always validate the channel and production before dispatch.
static class Scope {
    static readonly AsyncLocal<Channel?> Selected=new();
    public static string Id=>Selected.Value?.Id??"space-demo";
    public static int Revision=>Selected.Value?.Revision??1;
    public static void Use(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.Use(async (ctx,next)=>{
            var route=(ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText??"";
            var id=ctx.Request.Query["workspace"].FirstOrDefault()??"space-demo";
            // Script-backed edits and the original sample endpoint use space-demo only.
            // Other channels submit jobs via /workspaces/{scope}/jobs.
            if(id!="space-demo" && (route is "/productions" or "/productions/{id:guid}/edits"
                or "/channels/space-demo/drafts" or "/drafts/{draft:guid}/motions"
                or "/drafts/{draft:guid}/motions/{task:guid}")) {
                ctx.Response.StatusCode=409;
                return;
            }
            if(!route.StartsWith("/analytics") && !route.StartsWith("/automation") && !route.StartsWith("/slots") && !route.StartsWith("/productions") &&
                !route.StartsWith("/operations") && !route.StartsWith(Operations.Root+"/") &&
                route!="/library") {await next();return;}
            if(await store.Channel(id) is not Channel channel){ctx.Response.StatusCode=404;return;}
            Selected.Value=channel;
            try {
                if(route.StartsWith("/productions/") && Guid.TryParse(ctx.Request.RouteValues["id"]?.ToString(),out var job)){
                    await using var check=db.Sql("SELECT channel FROM productions WHERE id=$1",job);
                    if(await check.ExecuteScalarAsync() is string owner && owner!=id){ctx.Response.StatusCode=404;return;}
                }
                if(ctx.Request.Method!="GET" && (route=="/slots" || route.EndsWith("/uploads") ||
                    route.EndsWith("/schedules") || route.EndsWith("/production") || route.EndsWith("/retry"))) {
                    if((await store.Read<Operations>("operations:space-demo")).Stopped ||
                        (await store.Read<Ledger>("budget:"+id)).Paused) {ctx.Response.StatusCode=409;return;}
                }
                await next();
            }finally{Selected.Value=null;}
        });
    }
}
