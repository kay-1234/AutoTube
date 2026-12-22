using Npgsql;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;

record Schedule(string Zone, string[] Times, int LeadMinutes);
record Budget(string Currency, decimal MonthlyLimit, int MaxRetries);
record Content(int Seconds, int GeneratedSeconds, string Voice, string Captions);
record Sources(bool Youtube, bool Trends, bool X);
record Publishing(string Mode, bool DryRun, string? TargetChannelId, string? CredentialRef);
record Channel(string Id, int Revision, string Name, string Genre, string Locale, string[] Keywords,
    string[] Exclude, Sources Sources, Schedule Schedule, Content Content, Budget Budget, Publishing Publishing, TopicRules? Selection=null) {
    public bool Valid(string id) =>
        id == Id && Regex.IsMatch(id, @"\A[a-z0-9-]{1,64}\z") && Revision is >= 0 and < int.MaxValue &&
        Keywords is {Length: >0} && Exclude != null && (Selection==null || Selection.Valid()) &&
        Schedule is { Zone: "Asia/Tokyo", Times.Length: 3, LeadMinutes: >=0 } &&
        Schedule.Times.Distinct().Count() == 3 &&
        Schedule.Times.All(t => TimeOnly.TryParseExact(t,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)) &&
        Budget is {Currency:"JPY", MonthlyLimit:>=0, MaxRetries:>=0} &&
        Content is {Seconds:>0 and <=180, GeneratedSeconds:>=0} && Content.GeneratedSeconds <= Content.Seconds &&
        !Keywords.Concat(Exclude).Concat([Name,Genre,Locale,Content.Voice,Content.Captions]).Any(string.IsNullOrWhiteSpace) &&
        Sources is {Youtube:false, Trends:false, X:false} &&
        Publishing is {Mode:"manual", DryRun:true, TargetChannelId:null, CredentialRef:null};
}

static class Channels {
    public static async Task Map(WebApplication app, NpgsqlDataSource db) {
        await using var migration = db.CreateCommand("""
            CREATE TABLE IF NOT EXISTS channels(
              id text, revision int, body jsonb NOT NULL, PRIMARY KEY(id,revision))
            """);
        await migration.ExecuteNonQueryAsync();
        await using var seed = db.Sql("""
            INSERT INTO channels VALUES ('space-demo',1,$1::jsonb) ON CONFLICT DO NOTHING
            """, File.ReadAllText("examples/channel.json"));
        await seed.ExecuteNonQueryAsync();

        app.MapGet("/channels/{id}", async (string id, int? revision) => {
            await using var cmd = db.Sql("""
                SELECT body::text FROM channels WHERE id=$1 AND ($2=-1 OR revision=$2)
                ORDER BY revision DESC LIMIT 1
                """,id,revision ?? -1);
            return await cmd.ExecuteScalarAsync() is string json
                ? Results.Content(json,"application/json") : Results.NotFound();
        });
        app.MapPut("/channels/{id}", async (string id, Channel value) => {
            if (!value.Valid(id)) return Results.BadRequest();
            var next = value with { Revision = value.Revision + 1 };
            await using var cmd = db.Sql("""
                INSERT INTO channels SELECT $1,$2+1,$3::jsonb
                WHERE $2=(SELECT coalesce(max(revision),0) FROM channels WHERE id=$1)
                ON CONFLICT DO NOTHING
                """,id,value.Revision,JsonSerializer.Serialize(next, JsonSerializerOptions.Web));
            return await cmd.ExecuteNonQueryAsync() == 1 ? Results.Ok(next) : Results.Conflict();
        });
    }
}
