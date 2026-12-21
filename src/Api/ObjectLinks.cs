using System.Security.Cryptography;
using System.Text;
using Npgsql;

static class ObjectLinks {
    record IssueLink(string Name,int Seconds);
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        var secret=RandomNumberGenerator.GetBytes(32);
        byte[] Sign(string path,long until,string role)=>HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes($"{role}|{path}|{until}"));
        const string root="/workspaces/{scope}/jobs/{id:guid}";
        app.MapPost(root+"/links",async (string scope,Guid id,IssueLink input,HttpContext ctx)=>{
            if(input.Name is not ("video.srt" or "video.mp4") || input.Seconds is <1 or >300) return Results.BadRequest();
            await using var cmd=db.Sql("SELECT stage FROM productions WHERE id=$1 AND channel=$2 AND state='complete'",id,scope);
            if(await cmd.ExecuteScalarAsync() is not int stage) return Results.NotFound();
            var version=stage==4?2:1;
            var ops=await store.Read<Operations>("operations:"+scope);
            var until=ops.Now(store).AddSeconds(input.Seconds).ToUnixTimeSeconds();
            var wall=store.Now.AddSeconds(input.Seconds).ToUnixTimeSeconds();
            var path=$"/workspaces/{scope}/jobs/{id}/objects/{version}/{input.Name}/{wall}";
            var signature=Convert.ToHexString(Sign(path,until,((Session)ctx.Items["session"]!).Role));
            return Results.Ok(new {url=$"{path}?until={until}&signature={signature}"});
        });
        app.MapGet(root+"/objects/{version:int}/{name}/{wall:long}",async
            (string scope,Guid id,int version,string name,long wall,long until,string signature,HttpContext ctx)=>{
            var ops=await store.Read<Operations>("operations:"+scope);
            var role=((Session)ctx.Items["session"]!).Role;
            var expected=Convert.ToHexString(Sign(ctx.Request.Path,until,role));
            if(until<=ops.Now(store).ToUnixTimeSeconds() || wall<=store.Now.ToUnixTimeSeconds() ||
                !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected),Encoding.ASCII.GetBytes(signature)))
                return Results.StatusCode(403);
            var edition=new Edition(scope,id,version);
            if(!Fixture.Store.List(edition).Any(a=>a.Name==name && !a.Missing)) return Results.NotFound();
            return Results.File(Fixture.Store.Resolve(edition,name),name=="video.mp4"?"video/mp4":"application/x-subrip",
                enableRangeProcessing:true);
        });
    }
}
