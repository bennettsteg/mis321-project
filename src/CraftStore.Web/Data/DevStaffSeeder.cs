using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Development-only Staff accounts (Staff have no registration flow): a Manager and a Cashier whose passwords are
/// published in the README. They are inserted at startup, and only in Development, never through the model's HasData
/// seed: HasData lands in migrations, which would carry the public credentials into production.
/// </summary>
public static class DevStaffSeeder
{
    public const string ManagerEmail = "manager@craftstore.test";
    public const string ManagerPassword = "Manager123!";
    public const string CashierEmail = "cashier@craftstore.test";
    public const string CashierPassword = "Cashier123!";

    /// <summary>Adds whichever dev accounts are missing (matched by email); safe to run on every startup.</summary>
    public static async Task EnsureSeededAsync(CraftStoreDbContext db, IPasswordHasher hasher, ILogger logger)
    {
        // A non-relational provider (the in-memory one used by tests) has no migrations: create it (with the model seed) first.
        if (!db.Database.IsRelational())
            await db.Database.EnsureCreatedAsync();

        // Before the first `dotnet ef database update` there is no Staff table yet; don't crash the dev host over it.
        if (db.Database.IsRelational() && (await db.Database.GetPendingMigrationsAsync()).Any())
        {
            logger.LogWarning("Database has pending migrations; skipping dev Staff seeding. Run `dotnet ef database update`, then restart.");
            return;
        }

        var existing = await db.Staff.Select(s => s.Email).ToListAsync();

        foreach (var (email, password, role) in new[]
        {
            (ManagerEmail, ManagerPassword, StaffRole.Manager),
            (CashierEmail, CashierPassword, StaffRole.Cashier)
        })
        {
            if (!existing.Contains(email))
                db.Staff.Add(new Staff { Email = email, PasswordHash = hasher.Hash(password), Role = role });
        }

        await db.SaveChangesAsync();
    }
}
