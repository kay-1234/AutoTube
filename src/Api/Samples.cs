using Npgsql;
using System.Text.Json;

// Imported, fictional history. Never insert jobs, approvals, receiver receipts or slots.
record SampleVideo(Guid Id,string Title,DateTimeOffset PublishAt,string Mode,int Seconds,int CaptionWidth);
partial class Operations {
    public List<SampleVideo> Samples {get;set;}=[];
}
static class Samples {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapPost("/analytics/samples",async ()=>{
            var id="sample-"+Guid.NewGuid().ToString("N")[..12];
            var template=JsonSerializer.Deserialize<Channel>(await File.ReadAllTextAsync("examples/channel.json"),JsonSerializerOptions.Web)!;
            var channel=template with {Id=id,Name="字幕比較 "+id};
            var now=store.Now;
            var zone=TimeSpan.FromHours(9);
            var start=new DateTimeOffset(now.ToOffset(zone).Date,zone).AddDays(-2);
            var o=new Operations {Virtual=now};
            var ledger=new Ledger();
            foreach(var (hour,title,mode,seconds,width) in new[]{
                (7,"朝の月","still",0,12),(12,"昼の月","intro",5,6),
                (20,"夜の月","full",30,12),(31,"翌朝の星","still",0,6)}) {
                var key=Guid.NewGuid();
                var at=start.AddHours(hour);
                o.Samples.Add(new(key,title,at,mode,seconds,width));
                var cost=ledger.Reserve(new(key,1,7+seconds,"fixture"),channel,at)!;
                ledger.Settle(key,0,cost.Estimate);
            }
            await using var conn=await db.OpenConnectionAsync();
            await using var tx=await conn.BeginTransactionAsync();
            await using var cmd=conn.CreateCommand();
            cmd.CommandText="""
                WITH inserted AS (INSERT INTO channels VALUES ($1,1,$2::jsonb) RETURNING id)
                INSERT INTO fixture_state(id,body) VALUES ('operations:'||$1,$3),('budget:'||$1,$4)
                """;
            cmd.Parameters.AddWithValue(id);
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(channel,JsonSerializerOptions.Web));
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(o));
            cmd.Parameters.AddWithValue(JsonSerializer.Serialize(ledger));
            await cmd.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return Results.Ok(new {id});
        });
    }
}
