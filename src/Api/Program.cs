using Npgsql;

var app = WebApplication.CreateBuilder(args).Build();
await using var db = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder {
    Host = "db", Username = "postgres", Database = "postgres",
    Password = File.ReadAllText("/keys/db").Trim(), Timeout = 2, CommandTimeout = 3
}.ConnectionString);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health/ready", async () => {
    try {
        await using var probe = db.CreateCommand("SELECT 1");
        await probe.ExecuteScalarAsync();
        return Results.Ok();
    } catch (Exception) {
        return Results.StatusCode(503);
    }
});
await app.RunAsync();
