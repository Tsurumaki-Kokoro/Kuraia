using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddLibraryInitializationPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LastError",
                table: "IllustrationExternalSources",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LibraryInitializationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RunImport = table.Column<bool>(type: "boolean", nullable: false),
                    EnableAutoTag = table.Column<bool>(type: "boolean", nullable: false),
                    AutoTagBatchSize = table.Column<int>(type: "integer", nullable: false),
                    AutoTagIntervalMinutes = table.Column<int>(type: "integer", nullable: false),
                    AutoTagWindowStartHour = table.Column<int>(type: "integer", nullable: true),
                    AutoTagWindowEndHour = table.Column<int>(type: "integer", nullable: true),
                    EnablePixivSync = table.Column<bool>(type: "boolean", nullable: false),
                    PixivBatchSize = table.Column<int>(type: "integer", nullable: false),
                    PixivIntervalMinutes = table.Column<int>(type: "integer", nullable: false),
                    PixivDailyQuota = table.Column<int>(type: "integer", nullable: false),
                    PixivCooldownHours = table.Column<int>(type: "integer", nullable: false),
                    PixivDownloadAuthorAvatars = table.Column<bool>(type: "boolean", nullable: false),
                    EnableDailyAutomationOnComplete = table.Column<bool>(type: "boolean", nullable: false),
                    ImportJobId = table.Column<Guid>(type: "uuid", nullable: true),
                    ImportCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    PrecheckCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    ActiveAutoTagJobId = table.Column<Guid>(type: "uuid", nullable: true),
                    AutoTagLastRunAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AutoTagPausedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ActivePixivJobId = table.Column<Guid>(type: "uuid", nullable: true),
                    PixivLastRunAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PixivCooldownUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PixivPausedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PixivQuotaDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    PixivQuotaUsedToday = table.Column<int>(type: "integer", nullable: false),
                    AutoTagTotal = table.Column<int>(type: "integer", nullable: false),
                    AutoTagFilteredOutCount = table.Column<int>(type: "integer", nullable: false),
                    PixivTotal = table.Column<int>(type: "integer", nullable: false),
                    PixivFilteredOutCount = table.Column<int>(type: "integer", nullable: false),
                    PauseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LibraryInitializationRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LibraryInitializationItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Track = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PageIndex = table.Column<int>(type: "integer", nullable: true),
                    FileLabel = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LibraryInitializationItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LibraryInitializationItems_Illustrations_IllustrationId",
                        column: x => x.IllustrationId,
                        principalTable: "Illustrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LibraryInitializationItems_LibraryInitializationRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "LibraryInitializationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LibraryInitializationItems_IllustrationId_Track_Status",
                table: "LibraryInitializationItems",
                columns: new[] { "IllustrationId", "Track", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LibraryInitializationItems_RunId_Track_IllustrationId",
                table: "LibraryInitializationItems",
                columns: new[] { "RunId", "Track", "IllustrationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LibraryInitializationItems_RunId_Track_Status_CreatedAt",
                table: "LibraryInitializationItems",
                columns: new[] { "RunId", "Track", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LibraryInitializationItems_RunId_Track_Status_ExternalId",
                table: "LibraryInitializationItems",
                columns: new[] { "RunId", "Track", "Status", "ExternalId" });

            migrationBuilder.CreateIndex(
                name: "IX_LibraryInitializationRuns_Status_CreatedAt",
                table: "LibraryInitializationRuns",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LibraryInitializationItems");

            migrationBuilder.DropTable(
                name: "LibraryInitializationRuns");

            migrationBuilder.DropColumn(
                name: "LastError",
                table: "IllustrationExternalSources");
        }
    }
}
