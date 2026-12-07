using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DailyTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "app_config",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    value_json = table.Column<string>(type: "jsonb", nullable: false),
                    description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_config", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "topics",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    slug = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    accent_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topics", x => x.id);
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

            migrationBuilder.InsertData(
                table: "topics",
                columns: new[] { "id", "accent_color", "is_active", "name", "slug", "sort_order" },
                values: new object[,]
                {
                    { 1, "#2F80ED", true, "Science", "science", 1 },
                    { 2, "#C2793F", true, "History", "history", 2 },
                    { 3, "#14A3A3", true, "Geography", "geography", 3 },
                    { 4, "#D9469C", true, "Arts & Literature", "arts-literature", 4 },
                    { 5, "#F2546E", true, "Entertainment", "entertainment", 5 },
                    { 6, "#F59E0B", true, "Sports", "sports", 6 },
                    { 7, "#5DA832", true, "Nature & Animals", "nature-animals", 7 },
                    { 8, "#7C5CFA", true, "Technology", "technology", 8 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_topics_slug",
                table: "topics",
                column: "slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_config");

            migrationBuilder.DropTable(
                name: "topics");
        }
    }
}
