using Npgsql;
using System.Text.Json;

record CopySettings(string Source,string Id);
record StartJob(Guid Key);

static class Workspaces {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        const string path="/workspaces/{scope}";
        app.MapGet("/workspaces",async ()=>{
            var ids=new List<string>();
            await using var sql=db.CreateCommand("SELECT DISTINCT id FROM channels ORDER BY id LIMIT 100");
            await using var read=await sql.ExecuteReaderAsync();
            while(await read.ReadAsync()) ids.Add(read.GetString(0));
            return Results.Ok(ids);
        });
        app.MapPost("/workspaces",async (CopySettings copy)=>{
            if(string.IsNullOrEmpty(copy.Id) || string.IsNullOrEmpty(copy.Source)) return Results.BadRequest();
            if(await store.Channel(copy.Source) is not Channel source) return Results.NotFound();
            var config=source with {Id=copy.Id,Name=copy.Id,Revision=1,Sources=new(false,false,false),
                Publishing=new("manual",true,null,null)};
            if(!config.Valid(copy.Id)) return Results.BadRequest();
            await using var sql=db.Sql("INSERT INTO channels VALUES ($1,1,$2::jsonb) ON CONFLICT DO NOTHING",
                copy.Id,JsonSerializer.Serialize(config,JsonSerializerOptions.Web));
            return await sql.ExecuteNonQueryAsync()==1?Results.Ok(config):Results.Conflict();
        });
        app.MapGet(path,async (string scope)=>{
            if(await store.Channel(scope) is not Channel config) return Results.NotFound();
            var ledger=await store.Read<Ledger>("budget:"+scope);
            var jobs=new List<object>();
            await using var cmd=db.Sql("SELECT id,revision,state FROM productions WHERE channel=$1 ORDER BY id LIMIT 100",scope);
            await using var r=await cmd.ExecuteReaderAsync();
            while(await r.ReadAsync()) jobs.Add(new {id=r.GetGuid(0),revision=r.GetInt32(1),state=r.GetString(2)});
            var connected=scope=="space-demo"?(await store.Read<Operations>(Operations.Key)).Valid(store,config.Revision)
                :ledger.MockGrant!=null;
            return Results.Ok(new {config,jobs,connected,stopped=ledger.Paused});
        });
        app.MapPost(path+"/connection",async (string scope,StopRequest data)=>{
            if(scope=="space-demo" || await store.Channel(scope)==null) return Results.BadRequest();
            return await store.Update<Ledger>("budget:"+scope,l=>{
                l.MockGrant=data.Stopped?null:Guid.NewGuid();
                return Results.Ok(new {connected=l.MockGrant!=null});
            });
        });
        app.MapPost(path+"/stop",async (string scope,StopRequest data)=>{
            if(await store.Channel(scope)==null) return Results.NotFound();
            return await store.Update<Ledger>("budget:"+scope,l=>{
                l.Paused=data.Stopped;
                return Results.Ok(new {l.Paused});
            });
        });
        app.MapPost(path+"/jobs",async (string scope,StartJob job)=>{
            if(job.Key==Guid.Empty || await store.Channel(scope) is not Channel c) return Results.BadRequest();
            if((await store.Read<Operations>(Operations.Key)).Stopped) return Results.Conflict();
            return await store.Write<Ledger>("budget:"+scope,async (ledger,conn)=>{
                if(ledger.Paused) return Results.Conflict();
                await using var cmd=conn.CreateCommand();
                cmd.Parameters.AddWithValue(job.Key);
                cmd.CommandText="SELECT channel FROM productions WHERE id=$1";
                if(await cmd.ExecuteScalarAsync() is string prior)
                    return prior==scope?Results.Ok(job):Results.Conflict();
                if(ledger.Find(job.Key,0)!=null) return Results.Conflict();
                var entry=ledger.Reserve(new(job.Key,c.Revision,7,"fixture"),c,store.Now);
                if(entry?.State!="reserved") return Results.Conflict(new {code="budget"});
                cmd.Parameters.AddWithValue(scope);
                cmd.Parameters.AddWithValue(c.Revision);
                cmd.CommandText="INSERT INTO productions(id,channel,revision) VALUES ($1,$2,$3) ON CONFLICT DO NOTHING";
                if(await cmd.ExecuteNonQueryAsync()!=1) {
                    ledger.Entries.Remove(entry);
                    return Results.Conflict();
                }
                ledger.Settle(job.Key,0,entry.Estimate);
                return Results.Ok(job);
            });
        });
        app.MapGet(path+"/jobs/{id:guid}/assets",async (string scope,Guid id)=>{
            await using var cmd=db.Sql("SELECT stage FROM productions WHERE id=$1 AND channel=$2",id,scope);
            if(await cmd.ExecuteScalarAsync() is not int stage) return Results.NotFound();
            return Results.Ok(Fixture.Store.List(new(scope,id,stage==4?2:1)));
        });
    }
}
