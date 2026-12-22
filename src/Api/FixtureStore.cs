using Npgsql;
using System.Text.Json;

// Local fixture state. Serialize updates across API instances, including first use.
sealed class FixtureStore(NpgsqlDataSource db, TimeProvider clock) {
    public DateTimeOffset Now => clock.GetUtcNow();

    public Task<IResult> Update<T>(string key, Func<T,IResult> change) where T:new() =>
        Write<T>(key,(state,_)=>Task.FromResult(change(state)));

    public async Task<IResult> Write<T>(string key, Func<T,NpgsqlConnection,Task<IResult>> change) where T:new() {
        await using var connection = await db.OpenConnectionAsync();
        await using var tx = await connection.BeginTransactionAsync();
        var result=await InTransaction(key,connection,change);
        await tx.CommitAsync();
        return result;
    }

    public static async Task<IResult> InTransaction<T>(string key,NpgsqlConnection connection,
        Func<T,NpgsqlConnection,Task<IResult>> change) where T:new() {
        await using var cmd = connection.CreateCommand();
        cmd.Parameters.AddWithValue(key);
        cmd.CommandText = "INSERT INTO fixture_state VALUES($1,'{}') ON CONFLICT DO NOTHING";
        await cmd.ExecuteNonQueryAsync();
        cmd.CommandText = "SELECT body FROM fixture_state WHERE id=$1 FOR UPDATE";
        var state = JsonSerializer.Deserialize<T>((string)(await cmd.ExecuteScalarAsync())!)!;
        var result = await change(state,connection);
        cmd.Parameters.AddWithValue(JsonSerializer.Serialize(state));
        cmd.CommandText = "UPDATE fixture_state SET body=$2 WHERE id=$1";
        await cmd.ExecuteNonQueryAsync();
        return result;
    }

    public async Task<T> Read<T>(string key) where T:new() {
        await using var cmd=db.Sql("SELECT body FROM fixture_state WHERE id=$1",key);
        return await cmd.ExecuteScalarAsync() is string body ? JsonSerializer.Deserialize<T>(body)! : new();
    }

    public async Task<Channel?> Channel(string id) {
        await using var sql = db.Sql("SELECT body::text FROM channels WHERE id=$1 ORDER BY revision DESC LIMIT 1",id);
        return await sql.ExecuteScalarAsync() is string body
            ? JsonSerializer.Deserialize<Channel>(body,JsonSerializerOptions.Web) : null;
    }
}
