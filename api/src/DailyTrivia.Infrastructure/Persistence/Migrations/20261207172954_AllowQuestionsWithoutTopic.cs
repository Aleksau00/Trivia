using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DailyTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowQuestionsWithoutTopic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "topic_id",
                table: "questions",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "topic_id",
                table: "questions",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
