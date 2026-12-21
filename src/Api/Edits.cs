using System.Text.Json;
using Npgsql;

record Evidence(bool SourceVerified,bool RightsKnown,bool Disclosed,bool MissingAudio=false);
record Repair(string Stage);
record Media(bool Audio,bool Black,bool VolumeOk,bool DurationOk,int Seconds);

static class Edits {
    const string path="/productions/{id:guid}";
    static readonly JsonSerializerOptions Web=JsonSerializerOptions.Web;

    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapPost(path+"/edits",async (Guid id,Evidence evidence)=>{
            if (await store.Channel("space-demo") is not {Revision:1} c) return Results.Conflict();
            await using var conn=await db.OpenConnectionAsync();
            await using var tx=await conn.BeginTransactionAsync();
            await using var cmd=conn.CreateCommand();
            cmd.CommandText="SELECT body FROM fixture_state WHERE id='budget:space-demo' FOR UPDATE";
            if (await cmd.ExecuteScalarAsync() is not string body) return Results.NotFound();
            var ledger=JsonSerializer.Deserialize<Ledger>(body)!;
            if (!ledger.Motions.TryGetValue(id,out var task)) return Results.NotFound();
            cmd.Parameters.AddWithValue(id);
            cmd.CommandText="SELECT recipe IS NOT NULL FROM productions WHERE id=$1";
            if (await cmd.ExecuteScalarAsync() is bool exists)
                return exists ? Results.Ok(new {id}) : Results.Conflict();
            if (task.State=="confirmFallback" || task.ExpiresAt<=store.Now) return Results.Conflict();
            var draft=ledger.Drafts[task.Draft];
            if (draft.Plan==null || draft.Revision!=c.Revision) return Results.Conflict();
            var board=await store.Read<Board>(Topics.Key(c));
            if (board.Decisions.GetValueOrDefault(draft.Input.Topic)?.LastOrDefault()?.Choice.Action!="accept")
                return Results.Conflict();
            var charge=Guid.NewGuid();
            var quote=new Quote(charge,1,draft.Plan.Story.Scenes.Length+1,"fixture");
            var reservation=ledger.Reserve(quote,c,store.Now);
            if (reservation?.State!="reserved") return Results.Conflict(new {code="budget"});
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(new {draft.Plan,task.Seconds,task.Draft,charge,evidence.MissingAudio},Web));
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(evidence,Web));
            cmd.Parameters.AddWithValue(ledger.CaptionWidth);
            cmd.CommandText="""
                INSERT INTO productions(id,channel,revision,recipe,evidence,caption_width)
                VALUES($1,'space-demo',1,$2::jsonb,$3::jsonb,$4) ON CONFLICT DO NOTHING
                """;
            if (await cmd.ExecuteNonQueryAsync()!=1) return Results.Conflict(new {code="duplicate"});
            ledger.Settle(charge,0,reservation.Estimate);
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(ledger));
            cmd.CommandText="UPDATE fixture_state SET body=$1 WHERE id='budget:space-demo'";
            await cmd.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return Results.Ok(new {id});
        });

        app.MapPost(path+"/repairs",async (Guid id,Repair input)=>{
            var report=Fixture.Store.Resolve(Fixture.Edition(id),"quality.json");
            if (input.Stage!="speech" || !File.Exists(report)) return Results.BadRequest();
            var media=JsonSerializer.Deserialize<Media>(await File.ReadAllTextAsync(report),Web)!;
            if (media.Audio) return Results.Conflict();
            await using var cmd=db.Sql("""
                UPDATE productions SET state='queued'
                WHERE id=$1 AND stage=3 AND state='complete' AND recipe IS NOT NULL
                """,id);
            return await cmd.ExecuteNonQueryAsync()==1 ? Results.Ok(new {edition=2}):Results.Conflict();
        });
        app.MapGet(path+"/quality",(Guid id)=>Review(db,id,null));
        app.MapPut(path+"/quality",(Guid id,Evidence evidence)=>Review(db,id,evidence));
    }

    static async Task<IResult> Review(NpgsqlDataSource db,Guid id,Evidence? update) {
        await using var cmd=update==null
            ? db.Sql("SELECT evidence::text FROM productions WHERE id=$1 AND state='complete'",id)
            : db.Sql("""
                UPDATE productions SET quality_revision=quality_revision+1,evidence=$2::jsonb
                WHERE id=$1 AND state='complete' RETURNING evidence::text
                """,id,JsonSerializer.Serialize(update,Web));
        if (await cmd.ExecuteScalarAsync() is not string json) return Results.NotFound();
        var evidence=JsonSerializer.Deserialize<Evidence>(json,Web)!;
        var edition=await Productions.Current(db,id);
        var files=Fixture.Store.List(edition);
        var rework=new List<string>();
        if (!evidence.SourceVerified) rework.Add("script");
        if (!evidence.RightsKnown) rework.Add("images");
        if (!evidence.Disclosed) rework.Add("disclosure");
        var report=Fixture.Store.Resolve(edition,"quality.json");
        if (!File.Exists(report)) return Results.Conflict(new {code="missingReport"});
        var media=JsonSerializer.Deserialize<Media>(await File.ReadAllTextAsync(report),Web)!;
        if (!media.Audio || !media.VolumeOk || files.Any(a=>a.Missing && a.Name.EndsWith(".wav"))) rework.Add("speech");
        if (media.Black || !media.DurationOk || files.Length==0 ||
            files.Any(a=>a.Missing && !a.Name.EndsWith(".wav"))) rework.Add("edit");
        return Results.Ok(new {state=rework.Count==0?"awaitingApproval":"revise",publishable=false,
            rework,media.Audio,media.Black,media.VolumeOk,media.Seconds});
    }
}
