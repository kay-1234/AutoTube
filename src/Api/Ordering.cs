using Npgsql;

// All API writers take the same PostgreSQL fences before resolving configuration,
// permissions or assets. Keep waiters out of the pool used by the protected work.
static class Ordering {
    public static void Use(WebApplication app) {
        var options=new NpgsqlConnectionStringBuilder(Database.Connection) {
            ApplicationName="autotube-ordering",MaxPoolSize=16
        };
        var locks=NpgsqlDataSource.Create(options.ConnectionString);
        app.Lifetime.ApplicationStopped.Register(locks.Dispose);
        app.Use(async (ctx,next)=>{
            var req=ctx.Request;
            var route=(ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
            if(req.Method=="GET" || route==null || route=="/sessions") {await next();return;}
            var explicitId=route.StartsWith("/channels/{id}")?req.RouteValues["id"]?.ToString():
                req.RouteValues["scope"]?.ToString();
            var selected=req.Query["workspace"];
            if(selected.Count>1 || selected.Count==1 && explicitId!=null && selected[0]!=explicitId) {
                ctx.Response.StatusCode=409;
                return;
            }
            var id=explicitId??selected.FirstOrDefault()??"space-demo";
            var global=route=="/operations/stop";
            await Locked(locks,id,global,ctx.RequestAborted,next);
        });
    }

    public static async Task Locked(NpgsqlDataSource locks,string id,bool global,CancellationToken token,Func<Task> next) {
        await using var conn=await locks.OpenConnectionAsync(token);
        await using var tx=await conn.BeginTransactionAsync(token);
        await using var cmd=conn.CreateCommand();
        cmd.CommandText=global?"SELECT pg_advisory_xact_lock(35::bigint)":
            "SELECT pg_advisory_xact_lock_shared(35::bigint)";
        await cmd.ExecuteNonQueryAsync(token);
        if(!global) {
            cmd.CommandText="SELECT pg_advisory_xact_lock(35,hashtext($1))";
            cmd.Parameters.AddWithValue(id);
            await cmd.ExecuteNonQueryAsync(token);
        }
        await next();
        await tx.CommitAsync();
    }
}
