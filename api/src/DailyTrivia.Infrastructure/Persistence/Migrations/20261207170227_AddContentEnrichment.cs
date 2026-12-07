using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DailyTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContentEnrichment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ai_review",
                table: "questions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "content_batches",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider_batch_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    effort = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    question_ids = table.Column<List<int>>(type: "integer[]", nullable: false),
                    succeeded = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    collected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_content_batches", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_content_batches_provider_batch_id",
                table: "content_batches",
                column: "provider_batch_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_content_batches_status",
                table: "content_batches",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "content_batches");

            migrationBuilder.DropColumn(
                name: "ai_review",
                table: "questions");
        }
    }
}
