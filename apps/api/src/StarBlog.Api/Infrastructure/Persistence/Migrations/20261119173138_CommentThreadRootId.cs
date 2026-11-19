using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StarBlog.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CommentThreadRootId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "thread_root_id",
                table: "comment",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            // Top-level comments are their own thread root.
            migrationBuilder.Sql(
                """
                UPDATE comment
                SET thread_root_id = id
                WHERE parent_id IS NULL OR length(trim(parent_id)) = 0;
                """);

            // Walk parents via recursive CTE; orphaned parent_id rows fall back to self.
            migrationBuilder.Sql(
                """
                UPDATE comment
                SET thread_root_id = COALESCE((
                    WITH RECURSIVE chain(id, root_id, depth) AS (
                        SELECT id, id, 0 FROM comment WHERE parent_id IS NULL OR length(trim(parent_id)) = 0
                        UNION ALL
                        SELECT c.id, chain.root_id, chain.depth + 1
                        FROM comment c
                        INNER JOIN chain ON c.parent_id = chain.id
                        WHERE chain.depth < 64
                    )
                    SELECT root_id FROM chain WHERE chain.id = comment.id
                ), id)
                WHERE parent_id IS NOT NULL AND length(trim(parent_id)) > 0;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_comment_post_id_thread_root_id_created_time",
                table: "comment",
                columns: new[] { "post_id", "thread_root_id", "created_time" });

            migrationBuilder.CreateIndex(
                name: "ix_comment_post_id_visible",
                table: "comment",
                columns: new[] { "post_id", "visible" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_comment_post_id_thread_root_id_created_time",
                table: "comment");

            migrationBuilder.DropIndex(
                name: "ix_comment_post_id_visible",
                table: "comment");

            migrationBuilder.DropColumn(
                name: "thread_root_id",
                table: "comment");
        }
    }
}
