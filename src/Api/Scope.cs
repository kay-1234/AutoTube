using Npgsql;

// Request-local selection. Always validate the channel and production before dispatch.
static class Scope {
    public const string Studio="/workspaces/{scope}/revisions/{revision:int}";
    static readonly AsyncLocal<Channel?> Selected=new();
    public static string Id=>Selected.Value?.Id??"space-demo";
    public static int Revision=>Selected.Value?.Revision??1;
    public static async Task InChannel(Channel channel,Func<Task> work) {
        var previous=Selected.Value;
        Selected.Value=channel;
        try { await work(); } finally { Selected.Value=previous; }
    }
    public static void Use(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.Use(async (ctx,next)=>{
            var route=(ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText??"";
            var id=ctx.Request.Query["workspace"].FirstOrDefault()??"space-demo";
            var studio=route.StartsWith(Studio);
            if(studio) {
                var target=ctx.Request.RouteValues["scope"]!.ToString()!;
                if(ctx.Request.Query.ContainsKey("workspace") && id!=target) {ctx.Response.StatusCode=409;return;}
                id=target;
                route=route[Studio.Length..];
            }
            if(route.StartsWith("/channels/{id}/") && ctx.Request.Query.TryGetValue("revision",out var expected)) {
                var owner=ctx.Request.RouteValues["id"]!.ToString()!;
                if(!int.TryParse(expected,out var rev) || (await store.Channel(owner))?.Revision!=rev) {
                    ctx.Response.StatusCode=409;return;
                }
            }
            // Keep legacy endpoints restricted to the original workspace.
            // Other channels submit jobs via /workspaces/{scope}/jobs.
            if(!studio && id!="space-demo" && (route is "/productions" or "/productions/{id:guid}/edits"
                or "/channels/space-demo/drafts" or "/drafts/{draft:guid}/motions"
                or "/drafts/{draft:guid}/motions/{task:guid}")) {
                ctx.Response.StatusCode=409;
                return;
            }
            if(!studio && !route.StartsWith("/analytics") && !route.StartsWith("/automation") && !route.StartsWith("/slots") && !route.StartsWith("/productions") &&
                !route.StartsWith("/operations") && !route.StartsWith(Operations.Root+"/") &&
                route!="/library") {await next();return;}
            if(await store.Channel(id) is not Channel channel){ctx.Response.StatusCode=404;return;}
            if(studio && (ctx.Request.RouteValues["revision"]?.ToString()!=channel.Revision.ToString() ||
                ctx.Request.Method!="GET" && ((await store.Read<Operations>("operations:space-demo")).Stopped ||
                (await store.Read<Ledger>("budget:"+id)).Paused))) {ctx.Response.StatusCode=409;return;}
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
