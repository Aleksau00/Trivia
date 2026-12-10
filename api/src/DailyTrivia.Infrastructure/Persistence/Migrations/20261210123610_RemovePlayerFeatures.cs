using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DailyTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlayerFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_config");

            migrationBuilder.DropTable(
                name: "daily_attempt_slots");

            migrationBuilder.DropTable(
                name: "daily_trios");

            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "daily_attempts");

            migrationBuilder.DropTable(
                name: "users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "app_config",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    value_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_config", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "daily_trios",
                columns: table => new
                {
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    topic_id = table.Column<int>(type: "integer", nullable: false),
                    easy_question_id = table.Column<int>(type: "integer", nullable: false),
                    hard_question_id = table.Column<int>(type: "integer", nullable: false),
                    medium_question_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_trios", x => new { x.date, x.topic_id });
                    table.ForeignKey(
                        name: "fk_daily_trios_questions_easy_question_id",
                        column: x => x.easy_question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_trios_questions_hard_question_id",
                        column: x => x.hard_question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_trios_questions_medium_question_id",
                        column: x => x.medium_question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_trios_topics_topic_id",
                        column: x => x.topic_id,
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    display_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    interest_topic_ids = table.Column<List<int>>(type: "integer[]", nullable: false),
                    is_guest = table.Column<bool>(type: "boolean", nullable: false),
                    time_zone_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "daily_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    correct_count = table.Column<int>(type: "integer", nullable: false),
                    local_date = table.Column<DateOnly>(type: "date", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total_elapsed_ms = table.Column<int>(type: "integer", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_daily_attempts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    replaced_by_token_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_refresh_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "daily_attempt_slots",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slot_index = table.Column<int>(type: "integer", nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    chosen_option_id = table.Column<int>(type: "integer", nullable: true),
                    delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    difficulty = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    elapsed_ms = table.Column<int>(type: "integer", nullable: true),
                    is_correct = table.Column<bool>(type: "boolean", nullable: true),
                    is_extra = table.Column<bool>(type: "boolean", nullable: false),
                    option_order = table.Column<List<int>>(type: "integer[]", nullable: false),
                    points = table.Column<int>(type: "integer", nullable: false),
                    question_id = table.Column<int>(type: "integer", nullable: false),
                    timed_out = table.Column<bool>(type: "boolean", nullable: false),
                    topic_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_attempt_slots", x => new { x.attempt_id, x.slot_index });
                    table.ForeignKey(
                        name: "fk_daily_attempt_slots_daily_attempts_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "daily_attempts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_daily_attempt_slots_questions_question_id",
                        column: x => x.question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "app_config",
                columns: new[] { "key", "description", "value_json" },
                values: new object[,]
                {
                    { "ads.bonus_freeze_enabled", "Whether the rewarded 'bonus freeze' placement is enabled.", "false" },
                    { "content.buffer_alert_days", "Alert when fewer scheduled daily days remain for a topic.", "14" },
                    { "content.schedule_ahead_days", "How far ahead the auto-planner schedules daily trios.", "30" },
                    { "daily.extended_time_factor", "Timer multiplier for the extended-time accessibility option.", "1.5" },
                    { "daily.grace_seconds", "Network grace added to the server-side timer.", "1.5" },
                    { "daily.slots", "Difficulty of each Daily Challenge slot, in order.", "[\"easy\",\"easy\",\"medium\",\"medium\",\"hard\"]" },
                    { "daily.timer_seconds", "Seconds per Daily Challenge question.", "20" },
                    { "notifications.at_risk_time", "Streak-at-risk nudge time (local).", "\"21:00\"" },
                    { "notifications.reminder_default", "Default daily reminder time (local).", "\"19:00\"" },
                    { "practice.free_rounds", "Free practice rounds per local day.", "3" },
                    { "practice.max_ad_rounds", "Extra practice rounds unlockable with rewarded ads per day.", "2" },
                    { "practice.max_review_items", "Maximum mistake-review items per practice round.", "2" },
                    { "reports.auto_hide_threshold", "Open reports that hide a question from practice.", "3" },
                    { "review.intervals_days", "Mistake-review intervals in days.", "[1,3,7,14]" },
                    { "scoring.base_points", "Base points per difficulty.", "{\"easy\":50,\"medium\":100,\"hard\":150}" },
                    { "scoring.speed_bonus_max", "Maximum speed bonus as a fraction of base points.", "0.5" },
                    { "streak.freeze_cap", "Maximum streak freezes held.", "2" },
                    { "streak.freeze_every_days", "A freeze is earned every N consecutive streak days.", "7" },
                    { "streak.restore_window_hours", "Hours after a missed day during which an ad can restore the streak.", "48" },
                    { "streak.restores_per_7_days", "Ad streak restores allowed per rolling 7 days.", "1" },
                    { "xp.level_step", "XP to go from level L to L+1 is level_step x L.", "100" },
                    { "xp.practice_per_correct", "Practice XP per correct answer.", "5" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_daily_attempt_slots_question_id",
                table: "daily_attempt_slots",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_attempts_local_date_status_score",
                table: "daily_attempts",
                columns: new[] { "local_date", "status", "score" });

            migrationBuilder.CreateIndex(
                name: "ix_daily_attempts_user_id_local_date",
                table: "daily_attempts",
                columns: new[] { "user_id", "local_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_trios_easy_question_id",
                table: "daily_trios",
                column: "easy_question_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_trios_hard_question_id",
                table: "daily_trios",
                column: "hard_question_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_trios_medium_question_id",
                table: "daily_trios",
                column: "medium_question_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_trios_topic_id",
                table: "daily_trios",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_token_hash",
                table: "refresh_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_user_id",
                table: "refresh_tokens",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_display_name",
                table: "users",
                column: "display_name",
                unique: true);
        }
    }
}
