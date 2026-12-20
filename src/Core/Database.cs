using Npgsql;

public static class Database {
    public static string Connection => new NpgsqlConnectionStringBuilder {
        Host = Environment.GetEnvironmentVariable("PGHOST") ?? "db",
        Username = "postgres", Database = "postgres",
        Password = File.Exists("/keys/db") ? File.ReadAllText("/keys/db").Trim() : null,
        Timeout = 3, CommandTimeout = 30
    }.ConnectionString;

    public static NpgsqlCommand Sql(this NpgsqlDataSource db, string sql, params object[] args) {
        var cmd = db.CreateCommand(sql);
        foreach (var arg in args) cmd.Parameters.Add(new NpgsqlParameter { Value = arg });
        return cmd;
    }
}
