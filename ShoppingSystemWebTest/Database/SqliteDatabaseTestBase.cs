using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShoppingSystemWeb.Data;

namespace ShoppingSystemWebTest.Database
{
    // Gives every test its own SQLite in-memory database.
    public abstract class SqliteDatabaseTestBase : DatabaseTestBase
    {
        private SqliteConnection _connection = null!;

        [SetUp]
        public void OpenDatabase()
        {
            // The in-memory database exists only while this connection stays open.
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            Options = new DbContextOptionsBuilder<ShoppingSystemWebContext>()
                .UseSqlite(_connection)
                .Options;

            // The schema comes from the current model; the Migrations folder is not applied.
            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        [TearDown]
        public void CloseDatabase()
        {
            _connection.Dispose();
        }
    }
}
