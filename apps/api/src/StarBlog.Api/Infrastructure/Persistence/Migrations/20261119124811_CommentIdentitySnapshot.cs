using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StarBlog.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CommentIdentitySnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "author_kind",
                table: "comment",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "guest");

            migrationBuilder.AddColumn<string>(
                name: "contact_email",
                table: "comment",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name",
                table: "comment",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "匿名");

            migrationBuilder.AddColumn<string>(
                name: "url",
                table: "comment",
                type: "TEXT",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "comment",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "comment_notification_subscription",
                columns: table => new
                {
                    email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    confirm_token = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    confirmed_at = table.Column<DateTime>(type: "TEXT", nullable: true),
                    created_at = table.Column<DateTime>(type: "TEXT", nullable: false),
                    updated_at = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comment_notification_subscription", x => x.email);
                });

            migrationBuilder.CreateIndex(
                name: "ix_comment_notification_subscription_confirm_token",
                table: "comment_notification_subscription",
                column: "confirm_token",
                unique: true);

            // Backfill display_name / url from legacy anonymous_user rows.
            migrationBuilder.Sql(
                """
                UPDATE comment
                SET display_name = CASE
                        WHEN anonymous_user.name IS NOT NULL AND length(trim(anonymous_user.name)) > 0
                            THEN substr(trim(anonymous_user.name), 1, 64)
                        ELSE '匿名'
                    END,
                    url = anonymous_user.url
                FROM anonymous_user
                WHERE comment.anonymous_user_id = anonymous_user.id;
                """);

            // Grandfather historical OTP-proven emails as confirmed subscriptions.
            migrationBuilder.Sql(
                """
                INSERT OR IGNORE INTO comment_notification_subscription (email, confirm_token, confirmed_at, created_at, updated_at)
                SELECT lower(trim(email)),
                       lower(hex(randomblob(16))),
                       datetime('now'),
                       datetime('now'),
                       datetime('now')
                FROM anonymous_user
                WHERE email IS NOT NULL AND length(trim(email)) > 0
                GROUP BY lower(trim(email));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comment_notification_subscription");

            migrationBuilder.DropColumn(
                name: "author_kind",
                table: "comment");

            migrationBuilder.DropColumn(
                name: "contact_email",
                table: "comment");

            migrationBuilder.DropColumn(
                name: "display_name",
                table: "comment");

            migrationBuilder.DropColumn(
                name: "url",
                table: "comment");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "comment");
        }
    }
}
