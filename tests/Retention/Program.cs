using Npgsql;
using Microsoft.AspNetCore.Http;

var schema="clean_"+Guid.NewGuid().ToString("N");
var settings=new NpgsqlConnectionStringBuilder(Database.Connection){SearchPath=schema};
await using var db=NpgsqlDataSource.Create(settings.ConnectionString);
await using var setup=db.CreateCommand($"CREATE SCHEMA {schema}; CREATE TABLE {schema}.fixture_state(id text PRIMARY KEY,body text NOT NULL)");
await setup.ExecuteNonQueryAsync();
try {
    var clock=new FixedClock();
    var store=new FixtureStore(db,clock);
    var now=clock.GetUtcNow();
    var old=new Observation(now.AddDays(-30).AddSeconds(-1),1,false);
    var boundary=new Observation(now.AddDays(-30),2,false);
    var fresh=new Observation(now,3,false);
    async Task Add(string key,Observation sample) {
        await store.Update<History>(key,h=>{h.Samples.Add(sample);return Results.Ok();});
    }
    await Add("views:forgotten",old);
    await Add("views:mixed",old);
    await Add("views:mixed",boundary);
    await Add("other",old);
    var cleanup=new ViewCleanup(db,store);
    await Task.WhenAll(cleanup.Sweep(default),Add("views:mixed",fresh));
    async Task Check() {
        if ((await store.Read<History>("views:forgotten")).Samples.Count!=0)
            throw new Exception("Unreferenced sample retained");
        if (!(await store.Read<History>("views:mixed")).Samples.SequenceEqual([boundary,fresh]))
            throw new Exception("Lost a concurrent or boundary observation");
        if ((await store.Read<History>("other")).Samples.Count!=1) throw new Exception("Wrong scope");
    }
    await Check();
    await cleanup.Sweep(default);
    await Check();
    Console.WriteLine("Retention OK");
} finally {
    await using var drop=db.CreateCommand($"DROP SCHEMA {schema} CASCADE");
    await drop.ExecuteNonQueryAsync();
}
class FixedClock:TimeProvider {
    public override DateTimeOffset GetUtcNow()=>new(2026,12,20,0,0,0,TimeSpan.Zero);
}
