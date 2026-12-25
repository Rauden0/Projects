using BookHub.Mvc.Data;
using BookHub.Mvc.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Tests.IntegrationTests;

[TestFixture]
public class IdentityDatabaseTests
{
    private SqliteConnection _connection = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    [TearDown]
    public void TearDown() => _connection.Dispose();

    private ApplicationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);

    [Test]
    public void Migrate_CreatesAUsableDatabaseFromNothing()
    {
        using var db = NewContext();
        db.MigrateIdentityDatabase();

        db.Users.Add(new ApplicationUser { UserName = "a", DisplayName = "A" });
        db.SaveChanges();

        Assert.That(db.Users.Single().DisplayName, Is.EqualTo("A"));
        Assert.That(db.Database.GetPendingMigrations(), Is.Empty);
    }

    [Test]
    public void Migrate_KeepsAccountsOfADatabaseMadeByEnsureCreated()
    {
        using (var old = NewContext())
        {
            old.Database.EnsureCreated();
            old.Users.Add(new ApplicationUser { UserName = "a", DisplayName = "A" });
            old.SaveChanges();
        }

        using var db = NewContext();
        db.MigrateIdentityDatabase();
        db.MigrateIdentityDatabase();

        Assert.That(db.Users.Single().DisplayName, Is.EqualTo("A"));
        Assert.That(db.Database.GetPendingMigrations(), Is.Empty);
    }
}
