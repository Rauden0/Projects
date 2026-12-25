using BookHub.Mvc.Models;
using BusinessLayer.Dto.User;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookHub.Mvc.Data;

public static class IdentityDatabaseInitializer
{
    public const string AdminRole = "Admin";

    /// <summary>
    /// Creates or updates the identity database with migrations. Databases created earlier by EnsureCreated
    /// have the tables but no migration history, so the migrations they already contain are recorded first.
    /// </summary>
    public static void MigrateIdentityDatabase(this ApplicationDbContext db)
    {
        var history = db.GetService<IHistoryRepository>();

        if (!history.Exists() && ColumnExists(db, "AspNetUsers", "Id"))
        {
            var hasDisplayName = ColumnExists(db, "AspNetUsers", nameof(ApplicationUser.DisplayName));
            var alreadyApplied = db.Database.GetMigrations()
                .Where(id => id.EndsWith("_InitialIdentity") || (hasDisplayName && id.EndsWith("_AddDisplayName")));

            db.Database.ExecuteSqlRaw(history.GetCreateIfNotExistsScript());
            foreach (var id in alreadyApplied)
                db.Database.ExecuteSqlRaw(history.GetInsertScript(new HistoryRow(id, ProductInfo.GetVersion())));
        }

        db.Database.Migrate();
    }

    /// <summary>
    /// Ensures the admin role exists and, when AdminAccount:Email and AdminAccount:Password are configured,
    /// creates that account. An existing account is never promoted, because anyone could have registered the e-mail.
    /// </summary>
    public static async Task SeedAdminAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(AdminRole))
            EnsureSucceeded(await roles.CreateAsync(new IdentityRole(AdminRole)));

        var email = configuration["AdminAccount:Email"];
        var password = configuration["AdminAccount:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await users.IsInRoleAsync(existing, AdminRole))
                logger.LogWarning("The AdminAccount:Email account already exists without the admin role, it was left unchanged.");
            return;
        }

        var admin = new ApplicationUser { UserName = email, Email = email, DisplayName = AdminRole };
        EnsureSucceeded(await users.CreateAsync(admin, password));
        EnsureSucceeded(await users.AddToRoleAsync(admin, AdminRole));

        // The shop keeps its own user record, paired with the login by e-mail.
        var shopUsers = services.GetRequiredService<IUserService>();
        if ((await shopUsers.GetUserByEmailAsync(email)).IsFaulted)
        {
            await shopUsers.CreateAsync(new CreateUserDto
            {
                Email = email,
                DisplayName = AdminRole,
                Password = string.Empty,
                Role = RoleType.Admin
            });
        }
    }

    private static bool ColumnExists(ApplicationDbContext db, string table, string column) =>
        db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info({table}) WHERE name = {column}")
            .Single() > 0;

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "Creating the admin account failed: " + string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
