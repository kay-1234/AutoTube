using Hangfire;
using Hangfire.PostgreSql;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(Database.Connection));
builder.Services.AddHangfire(c => c.UsePostgreSqlStorage(
    options => options.UseNpgsqlConnection(Database.Connection),
    new PostgreSqlStorageOptions { QueuePollInterval = TimeSpan.FromSeconds(1) }));
builder.Services.AddHangfireServer(o => o.WorkerCount = 1);
builder.Services.AddHostedService<Dispatcher>();
await builder.Build().RunAsync();

// Committed production rows double as an outbox. Expired dispatches can be reclaimed.
class Dispatcher(NpgsqlDataSource db, IBackgroundJobClient queue) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken token) {
        while (!token.IsCancellationRequested) {
            try {
                var run = Guid.NewGuid();
                await using var claim = db.Sql("""
                    UPDATE productions SET state='sent', run=$1, lease=now()+interval '30 seconds'
                    WHERE id=(SELECT id FROM productions
                      WHERE state='queued' OR (state IN ('sent','running') AND lease<now())
                      ORDER BY lease NULLS FIRST LIMIT 1 FOR UPDATE SKIP LOCKED)
                    RETURNING id
                    """,run);
                if (await claim.ExecuteScalarAsync(token) is Guid id)
                    queue.Enqueue<Produce>(p => p.Execute(id,run));
            } catch (Exception) when (!token.IsCancellationRequested) {
                Console.Error.WriteLine("Dispatch unavailable");
            }
            await Task.Delay(1000,token);
        }
    }
}

public class Produce(NpgsqlDataSource db) {
    [AutomaticRetry(Attempts=0)]
    public async Task Execute(Guid id, Guid run) {
        await using var start = db.Sql("""
            UPDATE productions SET state='running', attempts=attempts+1, lease=now()+interval '5 minutes'
            WHERE id=$1 AND run=$2 AND state='sent' RETURNING stage
            """,id,run);
        if (await start.ExecuteScalarAsync() is not int stage) return;
        try {
            await Perform(stage,id);
            await using var finish = db.Sql("""
                WITH done AS (
                    UPDATE productions SET stage=stage+1,
                      state=CASE WHEN stage=2 THEN 'complete' ELSE 'queued' END, lease=NULL
                    WHERE id=$1 AND run=$2 RETURNING id,stage-1 AS previous,run)
                INSERT INTO steps SELECT id,previous,run,now() FROM done
                """,id,run);
            await finish.ExecuteNonQueryAsync();
        } catch (Exception) {
            await using var fail = db.Sql("""
                UPDATE productions SET state='failed', lease=NULL WHERE id=$1 AND run=$2
                """,id,run);
            await fail.ExecuteNonQueryAsync();
        }
    }

    static async Task Perform(int stage, Guid id) {
        if (stage == 2) {
            await Fixture.Store.Save(Fixture.Edition(id), async dir => {
                var story = Story.Load();
                if (story.Errors().Any()) throw new InvalidDataException();
                await File.WriteAllTextAsync(Path.Combine(dir,"story.json"),
                    System.Text.Json.JsonSerializer.Serialize(story,System.Text.Json.JsonSerializerOptions.Web));
                var script = Path.GetFullPath(File.Exists("render.py") ? "render.py" : "src/Worker/render.py");
                var info = new System.Diagnostics.ProcessStartInfo("python3") {
                    WorkingDirectory=dir, ArgumentList={script}, UseShellExecute=false
                };
                using var process = System.Diagnostics.Process.Start(info)!;
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
                try { await process.WaitForExitAsync(timeout.Token); }
                catch (OperationCanceledException) { process.Kill(true); throw; }
                if (process.ExitCode != 0) throw new InvalidDataException();
            });
            return;
        }
        if (stage == 1) {
            if (Story.Load().Errors().Any()) throw new InvalidDataException();
            return;
        }
        var file = "examples/channel.json";
        using var input = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file));
        if (input.RootElement.GetProperty("revision").GetInt32() != 1)
            throw new InvalidDataException();
    }
}
