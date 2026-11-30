using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Exam.Data.Migrations;

/// <summary>
/// Destructive demo reset requested by the project owner: remove all application data
/// and provision only admin/admin@1234. Restore a backup to recover deleted data.
/// </summary>
[DbContext(typeof(ExamDbContext))]
[Migration("20261121120000_ResetDemoToAdminOnly")]
public sealed partial class ResetDemoToAdminOnly : Migration
{
    // Fixed, salted ASP.NET Identity V3 hash; do not regenerate during script generation.
    internal const string AdminPasswordHash = "AQAAAAIAAYagAAAAEMRFjtx1WO8Lz6BnOXYawMKV1txsqRWLUi2/CaPtdRpnfjWOpJVlZJ7HOVnMMnALPQ==";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Keep FK checks enabled. EF executes this reset and its history entry in a transaction.
        migrationBuilder.Sql($"""
            DELETE FROM [Responses];
            DELETE FROM [ExamResults];
            DELETE FROM [AttemptOptions];
            DELETE FROM [AttemptQuestions];
            DELETE FROM [Attempts];
            DELETE FROM [SessionOptions];
            DELETE FROM [SessionQuestions];
            DELETE FROM [SessionCandidates];
            DELETE FROM [SessionClasses];
            DELETE FROM [ExamSessions];
            DELETE FROM [ExamQuestions];
            DELETE FROM [Exams];
            DELETE FROM [AnswerOptions];
            DELETE FROM [Questions];
            DELETE FROM [Topics];
            DELETE FROM [ClassStudents];
            DELETE FROM [Classes];
            DELETE FROM [LecturerSubjects];
            DELETE FROM [Subjects];
            DELETE FROM [AuthSessions];
            DELETE FROM [AspNetUserTokens];
            DELETE FROM [AspNetUserLogins];
            DELETE FROM [AspNetUserClaims];
            DELETE FROM [UserRoles];
            DELETE FROM [AspNetRoleClaims];
            DELETE FROM [Users];
            DELETE FROM [Roles];

            INSERT INTO [Roles] ([Name], [NormalizedName], [ConcurrencyStamp])
            VALUES (N'Student', N'STUDENT', CONVERT(nvarchar(36), NEWID())),
                   (N'Lecturer', N'LECTURER', CONVERT(nvarchar(36), NEWID())),
                   (N'Administrator', N'ADMINISTRATOR', CONVERT(nvarchar(36), NEWID()));

            INSERT INTO [Users]
                ([UserName], [NormalizedUserName], [FullName], [StudentCode], [IsActive],
                 [RequestedRole], [EmailConfirmed], [PasswordHash], [SecurityStamp],
                 [ConcurrencyStamp], [PhoneNumberConfirmed], [TwoFactorEnabled],
                 [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
            VALUES
                (N'admin', N'ADMIN', N'Quản trị viên', NULL, 1,
                 NULL, 0, N'{AdminPasswordHash}', CONVERT(nvarchar(36), NEWID()),
                 CONVERT(nvarchar(36), NEWID()), 0, 0, NULL, 1, 0);

            INSERT INTO [UserRoles] ([UserID], [RoleID])
            SELECT u.[UserID], r.[RoleID]
            FROM [Users] u CROSS JOIN [Roles] r
            WHERE u.[NormalizedUserName] = N'ADMIN' AND r.[NormalizedName] = N'ADMINISTRATOR';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("ResetDemoToAdminOnly deletes data permanently. Restore a pre-reset database backup instead of downgrading this migration.");
}

