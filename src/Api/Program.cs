using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.RespectRequiredConstructorParameters = true);
var app = builder.Build();
await using var db = NpgsqlDataSource.Create(Database.Connection);
await Channels.Map(app, db);
await using var schema = db.CreateCommand("CREATE TABLE IF NOT EXISTS fixture_state(id text PRIMARY KEY,body text NOT NULL)");
await schema.ExecuteNonQueryAsync();
var store = new FixtureStore(db,TimeProvider.System);
Searches.Map(app,store,new FixedVideos());
Views.Map(app,store);
Feeds.Map(app,store);
Topics.Map(app,store);
BudgetLedger.Map(app,store);
XFixtures.Map(app,store);
await Productions.Map(app, db);
app.MapPost("/stories/validate", (Story story) => {
    var errors = story.Errors().ToArray();
    return errors.Length == 0 ? Results.Ok(errors) : Results.BadRequest(errors);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health/ready", async () => {
    try {
        await using var probe = db.CreateCommand("SELECT 1");
        probe.CommandTimeout = 2;
        await probe.ExecuteScalarAsync();
        return Results.Ok();
    } catch (Exception) {
        return Results.StatusCode(503);
    }
});
await app.RunAsync();
