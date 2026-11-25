using Dugtong.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Infrastructure;

/// <summary>Creates SQLite in-memory databases with the full schema. The connection must stay open for the DB to live.</summary>
public static class TestDbFactory
{
    public static SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        return connection;
    }

    public static DbContextOptions<ApplicationDbContext> Options(SqliteConnection connection) =>
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;

    public static ApplicationDbContext CreateContext(SqliteConnection connection, bool ensureCreated = true)
    {
        var db = new ApplicationDbContext(Options(connection));
        if (ensureCreated)
            db.Database.EnsureCreated();
        return db;
    }
}
