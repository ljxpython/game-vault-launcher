using GameLauncher.Core.Configuration;
using Microsoft.Data.Sqlite;

namespace GameLauncher.Data.Database;

public sealed class SqliteConnectionFactory(AppSettings settings)
{
    public SqliteConnection CreateConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = settings.DatabasePath,
            ForeignKeys = true
        };

        return new SqliteConnection(builder.ToString());
    }
}

