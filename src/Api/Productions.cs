using Npgsql;

record Order(Guid Key, string ChannelId, int Revision);

static class Productions {
    public static async Task<Edition> Current(NpgsqlDataSource db,Guid id) {
        await using var cmd=db.Sql("SELECT stage FROM productions WHERE id=$1",id);
        return Fixture.Edition(id) with {Channel=Scope.Id,Version=await cmd.ExecuteScalarAsync() is 4 ? 2 : 1};
    }

    public static async Task Map(WebApplication app, NpgsqlDataSource db) {
        await using var migrate = db.CreateCommand("""
            CREATE TABLE IF NOT EXISTS productions(
              id uuid PRIMARY KEY, channel text NOT NULL, revision int NOT NULL,
              FOREIGN KEY(channel,revision) REFERENCES channels(id,revision),
              stage int NOT NULL DEFAULT 0, state text NOT NULL DEFAULT 'queued',
              lease timestamptz, run uuid, attempts int NOT NULL DEFAULT 0);
            ALTER TABLE productions ADD COLUMN IF NOT EXISTS caption_width int NOT NULL DEFAULT 12;
            ALTER TABLE productions ADD COLUMN IF NOT EXISTS recipe jsonb;
            ALTER TABLE productions ADD COLUMN IF NOT EXISTS evidence jsonb;
            ALTER TABLE productions ADD COLUMN IF NOT EXISTS quality_revision int NOT NULL DEFAULT 0;
            CREATE UNIQUE INDEX IF NOT EXISTS single_angle ON productions(channel,(recipe->'plan'->>'angle')) WHERE recipe IS NOT NULL;
            CREATE TABLE IF NOT EXISTS steps(
              id uuid REFERENCES productions, stage int, run uuid, finished timestamptz,
              PRIMARY KEY(id,stage))
            """);
        await migrate.ExecuteNonQueryAsync();
        app.MapGet("/productions/{id:guid}/assets", async (Guid id) =>
            Fixture.Store.List(await Current(db,id)));
        app.MapGet("/productions/{id:guid}/files/{name}", async (Guid id, string name,int? version) => {
            if (name is not ("video.mp4" or "video.srt")) return Results.NotFound();
            var current=await Current(db,id);
            if(version<1 || version>current.Version) return Results.NotFound();
            if(!Fixture.Store.List(current with {Version=version??current.Version}).Any(a=>a.Name==name && !a.Missing)) return Results.NotFound();
            var path = Fixture.Store.Resolve(current with {Version=version??current.Version},name);
            if (!File.Exists(path)) return Results.NotFound();
            return name == "video.mp4" ? Results.File(path,"video/mp4",enableRangeProcessing:true)
                : Results.File(path,"application/x-subrip","video.srt");
        });
        app.MapPost("/productions/{id:guid}/retry", async (Guid id) => {
            await using var retry = db.Sql("""
                UPDATE productions SET state='queued' WHERE id=$1 AND state='failed'
                """,id);
            return await retry.ExecuteNonQueryAsync()==1 ? Results.Ok() : Results.Conflict();
        });
        app.MapPost("/productions", async (Order order) => {
            if (order.Key == Guid.Empty || order.ChannelId != "space-demo" || order.Revision != 1)
                return Results.BadRequest();
            await using var insert = db.Sql("""
                INSERT INTO productions(id,channel,revision,caption_width) VALUES($1,$2,$3,
                    coalesce((SELECT (body::jsonb->>'CaptionWidth')::int FROM fixture_state WHERE id='budget:'||$2),12)) ON CONFLICT DO NOTHING
                """,order.Key,order.ChannelId,order.Revision);
            await insert.ExecuteNonQueryAsync();
            return Results.Ok(new {id=order.Key});
        });
        app.MapGet("/productions/{id:guid}", async (Guid id) => {
            await using var read = db.Sql("""
                SELECT json_build_object('id',id,'channel',channel,'revision',revision,
                    'stage',stage,'state',state,'attempts',attempts,'run',run,
                    'steps',(SELECT json_agg(s.run ORDER BY s.stage) FROM steps s WHERE s.id=p.id))::text
                FROM productions p WHERE id=$1
                """,id);
            return await read.ExecuteScalarAsync() is string json
                ? Results.Content(json,"application/json") : Results.NotFound();
        });
    }
}
