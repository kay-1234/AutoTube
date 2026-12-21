using Npgsql;

sealed class ViewCleanup(NpgsqlDataSource db,FixtureStore store) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken token) {
        using var timer=new PeriodicTimer(TimeSpan.FromHours(1));
        do {
            try {
                await Sweep(token);
            } catch (NpgsqlException) when (!token.IsCancellationRequested) {
                Console.Error.WriteLine("Observation cleanup unavailable. Will retry on next tick.");
            }
        } while (await timer.WaitForNextTickAsync(token));
    }

    internal async Task Sweep(CancellationToken token) {
        // Page keys only. Re-read each history under the same lock as writers.
        var after="";
        while (true) {
            var keys=new List<string>();
            await using (var cmd=db.Sql("""
                SELECT id FROM fixture_state WHERE id LIKE 'views:%' AND id>$1
                ORDER BY id LIMIT 100
                """,after)) {
                await using var rows=await cmd.ExecuteReaderAsync(token);
                while (await rows.ReadAsync(token)) keys.Add(rows.GetString(0));
            }
            foreach (var key in keys) {
                token.ThrowIfCancellationRequested();
                await store.Update<History>(key,h=>{
                    h.Prune(store.Now);
                    return Results.Ok();
                });
            }
            if (keys.Count<100) break;
            after=keys[^1];
        }
    }
}
