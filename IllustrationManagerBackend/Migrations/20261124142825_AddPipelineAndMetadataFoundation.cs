using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddPipelineAndMetadataFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tags_Name",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationTags_TagId",
                table: "IllustrationTags");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationFiles_FilePath",
                table: "IllustrationFiles");

            migrationBuilder.AddColumn<string>(
                name: "DisplayNamesJson",
                table: "Tags",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Tags",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<float>(
                name: "Confidence",
                table: "IllustrationTags",
                type: "real",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "IllustrationTags",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<bool>(
                name: "IsRejected",
                table: "IllustrationTags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ModelVersion",
                table: "IllustrationTags",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "IllustrationTags",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "IllustrationTags",
                type: "text",
                nullable: false,
                defaultValue: "manual");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AutoTaggedAt",
                table: "Illustrations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rating",
                table: "Illustrations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RootName",
                table: "IllustrationFiles",
                type: "text",
                nullable: false,
                defaultValue: "local-default");

            migrationBuilder.CreateTable(
                name: "AuthorExternalAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Platform = table.Column<string>(type: "text", nullable: false),
                    ExternalUserId = table.Column<string>(type: "text", nullable: false),
                    ExternalAccount = table.Column<string>(type: "text", nullable: true),
                    DisplayName = table.Column<string>(type: "text", nullable: true),
                    ProfileUrl = table.Column<string>(type: "text", nullable: true),
                    SyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorExternalAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthorExternalAccounts_Authors_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Authors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BackgroundJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobType = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    PayloadJson = table.Column<string>(type: "jsonb", nullable: true),
                    TotalItems = table.Column<int>(type: "integer", nullable: false),
                    ProcessedItems = table.Column<int>(type: "integer", nullable: false),
                    SucceededItems = table.Column<int>(type: "integer", nullable: false),
                    FailedItems = table.Column<int>(type: "integer", nullable: false),
                    SkippedItems = table.Column<int>(type: "integer", nullable: false),
                    CurrentItemLabel = table.Column<string>(type: "text", nullable: true),
                    ResultSummaryJson = table.Column<string>(type: "jsonb", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true),
                    ErrorSamplesJson = table.Column<string>(type: "jsonb", nullable: true),
                    QueuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackgroundJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IllustrationExternalSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Platform = table.Column<string>(type: "text", nullable: false),
                    ExternalId = table.Column<string>(type: "text", nullable: false),
                    PageIndex = table.Column<int>(type: "integer", nullable: true),
                    SourceUrl = table.Column<string>(type: "text", nullable: true),
                    OriginalTitle = table.Column<string>(type: "text", nullable: true),
                    OriginalCaption = table.Column<string>(type: "text", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    XRestrict = table.Column<int>(type: "integer", nullable: true),
                    SyncStatus = table.Column<string>(type: "text", nullable: false),
                    SyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RawMetadataJson = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IllustrationExternalSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IllustrationExternalSources_Illustrations_IllustrationId",
                        column: x => x.IllustrationId,
                        principalTable: "Illustrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IllustrationInferenceLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "text", nullable: false),
                    ModelVersion = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IllustrationInferenceLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IllustrationInferenceLogs_Illustrations_IllustrationId",
                        column: x => x.IllustrationId,
                        principalTable: "Illustrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(@"
                UPDATE ""IllustrationFiles"" AS f
                SET ""RootName"" = COALESCE(NULLIF(i.""Source"", ''), 'local-default')
                FROM ""Illustrations"" AS i
                WHERE f.""IllustrationId"" = i.""Id"";
            ");

            migrationBuilder.Sql(@"
                WITH ranked AS (
                    SELECT ""Id"",
                           lower(btrim(""Name"")) AS norm,
                           ROW_NUMBER() OVER (PARTITION BY lower(btrim(""Name"")) ORDER BY ""Id"") AS rn
                    FROM ""Tags""
                )
                UPDATE ""Tags"" t
                SET ""NormalizedName"" = CASE WHEN r.rn = 1 THEN r.norm ELSE r.norm || '#' || left(t.""Id""::text, 8) END
                FROM ranked r
                WHERE t.""Id"" = r.""Id"";
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_IllustrationId_IsRejected",
                table: "IllustrationTags",
                columns: new[] { "IllustrationId", "IsRejected" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_TagId_IsRejected",
                table: "IllustrationTags",
                columns: new[] { "TagId", "IsRejected" });

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_AutoTaggedAt",
                table: "Illustrations",
                column: "AutoTaggedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_Rating",
                table: "Illustrations",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_RootName_FilePath",
                table: "IllustrationFiles",
                columns: new[] { "RootName", "FilePath" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthorExternalAccounts_AuthorId",
                table: "AuthorExternalAccounts",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthorExternalAccounts_Platform_ExternalUserId",
                table: "AuthorExternalAccounts",
                columns: new[] { "Platform", "ExternalUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundJobs_JobType_QueuedAt",
                table: "BackgroundJobs",
                columns: new[] { "JobType", "QueuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundJobs_Status_QueuedAt",
                table: "BackgroundJobs",
                columns: new[] { "Status", "QueuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationExternalSources_IllustrationId_Platform",
                table: "IllustrationExternalSources",
                columns: new[] { "IllustrationId", "Platform" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationExternalSources_Platform_ExternalId_PageIndex",
                table: "IllustrationExternalSources",
                columns: new[] { "Platform", "ExternalId", "PageIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationExternalSources_PublishedAt",
                table: "IllustrationExternalSources",
                column: "PublishedAt");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationExternalSources_SyncStatus",
                table: "IllustrationExternalSources",
                column: "SyncStatus");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationInferenceLogs_IllustrationId_Provider_ModelVers~",
                table: "IllustrationInferenceLogs",
                columns: new[] { "IllustrationId", "Provider", "ModelVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuthorExternalAccounts");

            migrationBuilder.DropTable(
                name: "BackgroundJobs");

            migrationBuilder.DropTable(
                name: "IllustrationExternalSources");

            migrationBuilder.DropTable(
                name: "IllustrationInferenceLogs");

            migrationBuilder.DropIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationTags_IllustrationId_IsRejected",
                table: "IllustrationTags");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationTags_TagId_IsRejected",
                table: "IllustrationTags");

            migrationBuilder.DropIndex(
                name: "IX_Illustrations_AutoTaggedAt",
                table: "Illustrations");

            migrationBuilder.DropIndex(
                name: "IX_Illustrations_Rating",
                table: "Illustrations");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationFiles_RootName_FilePath",
                table: "IllustrationFiles");

            migrationBuilder.DropColumn(
                name: "DisplayNamesJson",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "IsRejected",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "ModelVersion",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "IllustrationTags");

            migrationBuilder.DropColumn(
                name: "AutoTaggedAt",
                table: "Illustrations");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Illustrations");

            migrationBuilder.DropColumn(
                name: "RootName",
                table: "IllustrationFiles");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                table: "Tags",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_TagId",
                table: "IllustrationTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_FilePath",
                table: "IllustrationFiles",
                column: "FilePath",
                unique: true);
        }
    }
}
