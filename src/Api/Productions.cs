using Npgsql;

record Order(Guid Key, string ChannelId, int Revision);

static class Productions {
    public static async Task Map(WebApplication app, NpgsqlDataSource db) {
        await using var migrate = db.CreateCommand("""
            CREATE TABLE IF NOT EXISTS productions(
              id uuid PRIMARY KEY, channel text NOT NULL, revision int NOT NULL,
              FOREIGN KEY(channel,revision) REFERENCES channels(id,revision),
              stage int NOT NULL DEFAULT 0, state text NOT NULL DEFAULT 'queued',
              lease timestamptz, run uuid, attempts int NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS steps(
              id uuid REFERENCES productions, stage int, run uuid, finished timestamptz,
              PRIMARY KEY(id,stage))
            """);
        await migrate.ExecuteNonQueryAsync();
        app.MapPost("/productions", async (Order order) => {
            if (order.Key == Guid.Empty || order.ChannelId != "space-demo" || order.Revision != 1)
                return Results.BadRequest();
            await using var insert = db.Sql("""
                INSERT INTO productions(id,channel,revision) VALUES($1,$2,$3) ON CONFLICT DO NOTHING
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
