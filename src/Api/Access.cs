using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Npgsql;

record Login(string Password);
record Session(string Role,string Csrf,DateTimeOffset Until);

sealed class SecretFiles {
    readonly string root=Path.Combine(Path.GetTempPath(),"autotube-auth");
    public SecretFiles() {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Use Linux Compose");
        Directory.CreateDirectory(root,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
        foreach (var role in new[]{"admin","limited"}) {
            var path=Path.Combine(root,role);
            File.WriteAllText(path,Token());
            File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite);
        }
    }
    public static string Token()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public bool Matches(string reference,string supplied)=>CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(root,reference))),Encoding.UTF8.GetBytes(supplied));
}

static class Access {
    public static async Task Map(WebApplication app,NpgsqlDataSource db) {
        var secrets=new SecretFiles();
        var sessions=new ConcurrentDictionary<string,Session>();
        await using var create=db.CreateCommand("""
            CREATE TABLE IF NOT EXISTS audit(at timestamptz DEFAULT now(),actor text,operation text,status int)
            """);
        await create.ExecuteNonQueryAsync();
        app.UseRouting();
        app.Use(async (ctx,next)=>{
            var request=ctx.Request;
            var route=(ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unknown";
            if (route is "/health/ready") { await next(); return; }
            ctx.Response.Headers.CacheControl="no-store";
            var id=request.Cookies["at_session"]??"";
            sessions.TryGetValue(id,out var session);
            var actor=session?.Role??"anonymous";
            try {
                if (route=="/sessions" && request.Method=="POST") {
                    if (request.Headers["X-Login"]!="1") { ctx.Response.StatusCode=403; return; }
                    await next();
                    return;
                }
                if (session==null || session.Until<=DateTimeOffset.UtcNow) {
                    sessions.TryRemove(id,out _);
                    ctx.Response.StatusCode=401;
                    return;
                }
                if (session.Role!="admin" && route!="/sessions" &&
                    !(route.StartsWith("/workspaces/{scope}",StringComparison.Ordinal) && request.RouteValues["scope"]?.ToString()==session.Role && request.Method=="GET") &&
                    !(route=="/channels/{id}" && request.RouteValues["id"]?.ToString()=="limited" && request.Method=="GET")) {
                    ctx.Response.StatusCode=403;
                    return;
                }
                if (request.Method!="GET" && request.Headers["X-CSRF"]!=session.Csrf) {
                    ctx.Response.StatusCode=403;
                    return;
                }
                ctx.Items["session"]=session;
                await next();
            } finally {
                if (request.Method!="GET" || ctx.Response.StatusCode>=400 || route.Contains("/files/")) {
                    await using var log=db.Sql("INSERT INTO audit(actor,operation,status) VALUES($1,$2,$3)",
                        actor,request.Method+" "+route,ctx.Response.StatusCode);
                    await log.ExecuteNonQueryAsync();
                }
            }
        });
        app.MapPost("/sessions",(Login login,HttpContext ctx)=>{
            var role=login.Password is {Length:64} ?
                new[]{"admin","limited"}.FirstOrDefault(r=>secrets.Matches(r,login.Password)) : null;
            if (role==null) return Results.Unauthorized();
            foreach (var pair in sessions.Where(p=>p.Value.Until<=DateTimeOffset.UtcNow))
                sessions.TryRemove(pair.Key,out _);
            var id=SecretFiles.Token();
            var session=new Session(role,SecretFiles.Token(),DateTimeOffset.UtcNow.AddHours(4));
            sessions[id]=session;
            ctx.Response.Cookies.Append("at_session",id,new CookieOptions{
                HttpOnly=true,SameSite=SameSiteMode.Strict,Secure=ctx.Request.IsHttps,Path="/",Expires=session.Until});
            return Results.Ok(session);
        });
        app.MapGet("/sessions",(HttpContext ctx)=>Results.Ok(ctx.Items["session"]));
        app.MapDelete("/sessions",(HttpContext ctx)=>{
            sessions.TryRemove(ctx.Request.Cookies["at_session"]!,out _);
            ctx.Response.Cookies.Delete("at_session");
            return Results.Ok(new {signedOut=true});
        });
        app.MapGet("/audit",async ()=>{
            await using var cmd=db.CreateCommand("SELECT at,actor,operation,status FROM audit ORDER BY at DESC LIMIT 100");
            await using var rows=await cmd.ExecuteReaderAsync();
            var entries=new List<object>();
            while(await rows.ReadAsync()) entries.Add(new {at=rows.GetDateTime(0),actor=rows.GetString(1),
                operation=rows.GetString(2),status=rows.GetInt32(3)});
            return Results.Ok(entries);
        });
    }
}
