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
                      state=CASE WHEN stage>=2 THEN 'complete' ELSE 'queued' END, lease=NULL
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

    static async Task Run(string file,string dir) {
        var script = Path.GetFullPath(File.Exists(file) ? file : Path.Combine("src/Worker",file));
        var info = new System.Diagnostics.ProcessStartInfo("python3") {
            WorkingDirectory=dir, ArgumentList={script}, UseShellExecute=false
        };
        using var process = System.Diagnostics.Process.Start(info)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(true); throw; }
        if (process.ExitCode != 0) throw new InvalidDataException();
    }

    async Task Perform(int stage, Guid id) {
        if (stage == 3) {
            await using var owner=db.Sql("SELECT channel FROM productions WHERE id=$1",id);
            var prior=new Edition((string)(await owner.ExecuteScalarAsync())!,id,1);
            var assets=Fixture.Store;
            await assets.Save(prior with {Version=2},async dir=>{
                foreach (var item in assets.List(prior)) {
                    var target=Path.Combine(dir,item.Name);
                    File.Copy(assets.Resolve(prior,item.Name),target);
                    using var stream=File.OpenRead(target);
                    if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))!=item.Hash)
                        throw new InvalidDataException();
                }
                await Run("remux.py",dir);
            });
            return;
        }
        if (stage == 2) {
            await using var scope=db.Sql("SELECT channel FROM productions WHERE id=$1",id);
            var channel=(string)(await scope.ExecuteScalarAsync())!;
            await Fixture.Store.Save(new(channel,id,1), async dir => {
                await using var version=db.Sql("SELECT revision FROM productions WHERE id=$1",id);
                var revision=(int)(await version.ExecuteScalarAsync())!;
                var story = Story.Load() with {ChannelId=channel,Revision=revision};
                await using var width=db.Sql("SELECT caption_width FROM productions WHERE id=$1",id);
                await using var recipe = db.Sql("SELECT recipe::text FROM productions WHERE id=$1",id);
                if (await recipe.ExecuteScalarAsync() is string json) {
                    using var data=System.Text.Json.JsonDocument.Parse(json);
                    story=System.Text.Json.JsonSerializer.Deserialize<Story>(data.RootElement.GetProperty("plan").GetProperty("story"),System.Text.Json.JsonSerializerOptions.Web)!;
                    await File.WriteAllTextAsync(Path.Combine(dir,"plan.json"),json);
                }
                if (story.Errors(channel,revision).Any()) throw new InvalidDataException();
                await File.WriteAllTextAsync(Path.Combine(dir,"story.json"),
                    System.Text.Json.JsonSerializer.Serialize(story with {ChannelId=channel,LineWidth=(int)(await width.ExecuteScalarAsync())!},System.Text.Json.JsonSerializerOptions.Web));
                await Run("render.py",dir);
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
