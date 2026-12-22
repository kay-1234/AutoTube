using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore",LogLevel.Critical);
builder.WebHost.UseSetting("detailedErrors","false");
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.RespectRequiredConstructorParameters = true);
await using var db = NpgsqlDataSource.Create(Database.Connection);
var store = new FixtureStore(db,TimeProvider.System);
builder.Services.AddHostedService(_=>new ViewCleanup(db,store));
builder.Services.AddHostedService(_=>new DailyWorker(db,store,builder.Configuration));
var app = builder.Build();
await Channels.Map(app, db);
await using var schema = db.CreateCommand("CREATE TABLE IF NOT EXISTS fixture_state(id text PRIMARY KEY,body text NOT NULL)");
await schema.ExecuteNonQueryAsync();
Searches.Map(app,store,new FixedVideos());
Views.Map(app,store);
Feeds.Map(app,store);
Topics.Map(app,store);
BudgetLedger.Map(app,store);
XFixtures.Map(app,store);
Drafts.Map(app,store,new FixedScript());
Motions.Map(app,store);
await Productions.Map(app, db,store);
Edits.Map(app,store,db);
var studio=app.MapGroup(Scope.Studio);
Drafts.Map(studio,store,new FixedScript(),true);
Motions.Map(studio,store);
Edits.Map(studio,store,db,true);
Connections.Map(app,store);
Automation.Map(app,store,db);
Comparisons.Map(app,store,db);
Analytics.Map(app,store);
Samples.Map(app,store,db);
Experiments.Map(app,store);
Workspaces.Map(app,store,db);
ObjectLinks.Map(app,store,db);
Library.Map(app,store,db);
Slots.Map(app,store,db);
DailyWorker.Map(app,store);
Uploads.Map(app,store,db);
Scheduling.Map(app,store,db);
app.MapPost("/stories/validate", (Story story) => {
    var errors = story.Errors().ToArray();
    return errors.Length == 0 ? Results.Ok(errors) : Results.BadRequest(errors);
});
app.UseDefaultFiles();
app.UseStaticFiles();
await Access.Map(app,db);
Ordering.Use(app);
Scope.Use(app,store,db);
ConsoleRoutes.Map(app,store);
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
