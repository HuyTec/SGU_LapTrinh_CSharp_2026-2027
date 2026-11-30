using System.Text.RegularExpressions;
using Exam.Data;
using Exam.Data.Migrations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace Exam.Tests;

public class ResetDemoMigrationTests
{
    [Fact]
    public void ResetCoversEveryMappedTableInForeignKeyOrderAndUsesAValidIdentityHash()
    {
        var migration = new ResetDemoToAdminOnly();
        var sql = Assert.IsType<SqlOperation>(Assert.Single(migration.UpOperations)).Sql;
        var tables = Regex.Matches(sql, @"DELETE FROM \[([^\]]+)\];")
            .Select(match => match.Groups[1].Value).ToList();
        using var db = new ExamDbContext(new DbContextOptionsBuilder<ExamDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var entities = db.Model.GetEntityTypes().ToList();
        Assert.Equal(entities.Select(e => e.GetTableName()!).Distinct().Order(), tables.Order());
        foreach (var entity in entities)
        foreach (var fk in entity.GetForeignKeys())
            Assert.True(tables.IndexOf(entity.GetTableName()!) < tables.IndexOf(fk.PrincipalEntityType.GetTableName()!),
                $"Delete {entity.GetTableName()} before {fk.PrincipalEntityType.GetTableName()}.");

        var hash = Regex.Match(sql, @"N'(AQ[^']+)'").Groups[1].Value;
        Assert.NotEmpty(hash);
        var hasher = new PasswordHasher<AppUser>();
        Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(new(), hash, "admin@1234"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(new(), hash, "incorrect"));
        Assert.Throws<NotSupportedException>(() => { _ = migration.DownOperations; });
    }
}

public partial class SqlExamTests
{
    [SqlFact]
    public async Task DemoResetDeletesBusinessDataAndSessionsAndLeavesOnlyAnUnlockedAdministrator()
    {
        await using var db = NewContext();
        var attempt = await Service(db).StartAsync(studentId, sessionId);
        await Service(db).SubmitAsync(studentId, attempt);
        db.AuthSessions.Add(new() { Id = Guid.NewGuid(), UserId = studentId, ExpiresAt = DateTime.UtcNow.AddHours(1) });
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync("20261121120000_ResetDemoToAdminOnly");
        db.ChangeTracker.Clear();
        var admin = await db.Users.SingleAsync();
        Assert.Equal("admin", admin.UserName);
        Assert.Equal("ADMIN", admin.NormalizedUserName);
        Assert.True(admin.IsActive);
        Assert.Null(admin.LockoutEnd);
        Assert.Equal(0, admin.AccessFailedCount);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<AppUser>().VerifyHashedPassword(admin, admin.PasswordHash!, "admin@1234"));
        var membership = await db.UserRoles.SingleAsync();
        Assert.Equal(admin.Id, membership.UserId);
        Assert.Equal("ADMINISTRATOR", (await db.Roles.SingleAsync(r => r.Id == membership.RoleId)).NormalizedName);

        await db.Database.OpenConnectionAsync();
        try
        {
            foreach (var table in db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Distinct())
            {
                using var command = db.Database.GetDbConnection().CreateCommand();
                command.CommandText = $"SELECT COUNT(*) FROM [{table.Replace("]", "]]")}];";
                var expected = table switch { "Users" or "UserRoles" => 1, "Roles" => 3, _ => 0 };
                Assert.Equal(expected, Convert.ToInt32(await command.ExecuteScalarAsync()));
            }
        }
        finally { await db.Database.CloseConnectionAsync(); }

        db.Subjects.Add(new() { Code = "AFTER-RESET", Name = "Created after reset" });
        await db.SaveChangesAsync();
        await db.Database.MigrateAsync();
        Assert.Single(await db.Subjects.ToListAsync());
    }
}
