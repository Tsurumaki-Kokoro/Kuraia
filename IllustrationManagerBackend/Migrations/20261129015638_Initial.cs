using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ValueJson = table.Column<string>(type: "jsonb", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Authors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    AvatarPath = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Authors", x => x.Id);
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
                name: "DuplicateGroupSnapshots",
                columns: table => new
                {
                    Checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    FileCount = table.Column<int>(type: "integer", nullable: false),
                    TotalSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ReclaimableBytes = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DuplicateGroupSnapshots", x => x.Checksum);
                });

            migrationBuilder.CreateTable(
                name: "Illustrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: true),
                    IsFavorite = table.Column<bool>(type: "boolean", nullable: false),
                    Rating = table.Column<string>(type: "text", nullable: true),
                    AutoTaggedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Illustrations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LibraryInitializationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetRootsJson = table.Column<string>(type: "jsonb", nullable: true),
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
                name: "ManagedStorageRoots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    RootDirectory = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ReadOnly = table.Column<bool>(type: "boolean", nullable: false),
                    SentinelFile = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    AutoTagOnImport = table.Column<bool>(type: "boolean", nullable: false),
                    AutoPixivSyncOnImport = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagedStorageRoots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    NormalizedName = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "text", nullable: true),
                    DisplayNamesJson = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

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
                name: "IllustrationAuthors",
                columns: table => new
                {
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IllustrationAuthors", x => new { x.IllustrationId, x.AuthorId });
                    table.ForeignKey(
                        name: "FK_IllustrationAuthors_Authors_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Authors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IllustrationAuthors_Illustrations_IllustrationId",
                        column: x => x.IllustrationId,
                        principalTable: "Illustrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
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
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                name: "IllustrationFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RootName = table.Column<string>(type: "text", nullable: false, defaultValue: "local-default"),
                    FilePath = table.Column<string>(type: "text", nullable: false),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    FileExtension = table.Column<string>(type: "text", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Checksum = table.Column<string>(type: "text", nullable: false),
                    HashAlgorithm = table.Column<string>(type: "text", nullable: false, defaultValue: "SHA256"),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false),
                    AspectRatio = table.Column<double>(type: "double precision", nullable: true),
                    ColorSpace = table.Column<string>(type: "text", nullable: true),
                    ThumbnailPath = table.Column<string>(type: "text", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsMissing = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IllustrationFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IllustrationFiles_Illustrations_IllustrationId",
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

            migrationBuilder.CreateTable(
                name: "IllustrationTags",
                columns: table => new
                {
                    IllustrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    TagId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false, defaultValue: "manual"),
                    Provider = table.Column<string>(type: "text", nullable: true),
                    ModelVersion = table.Column<string>(type: "text", nullable: true),
                    Confidence = table.Column<float>(type: "real", nullable: true),
                    IsRejected = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IllustrationTags", x => new { x.IllustrationId, x.TagId });
                    table.ForeignKey(
                        name: "FK_IllustrationTags_Illustrations_IllustrationId",
                        column: x => x.IllustrationId,
                        principalTable: "Illustrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IllustrationTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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
                name: "IX_Authors_Name",
                table: "Authors",
                column: "Name",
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
                name: "IX_DuplicateGroupSnapshots_FileCount_TotalSizeBytes",
                table: "DuplicateGroupSnapshots",
                columns: new[] { "FileCount", "TotalSizeBytes" });

            migrationBuilder.CreateIndex(
                name: "IX_DuplicateGroupSnapshots_ReclaimableBytes_FileCount",
                table: "DuplicateGroupSnapshots",
                columns: new[] { "ReclaimableBytes", "FileCount" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationAuthors_AuthorId",
                table: "IllustrationAuthors",
                column: "AuthorId");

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
                name: "IX_IllustrationFiles_Checksum",
                table: "IllustrationFiles",
                column: "Checksum");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_IllustrationId_LastModified",
                table: "IllustrationFiles",
                columns: new[] { "IllustrationId", "LastModified" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_RootName_FilePath",
                table: "IllustrationFiles",
                columns: new[] { "RootName", "FilePath" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationInferenceLogs_IllustrationId_Provider_ModelVers~",
                table: "IllustrationInferenceLogs",
                columns: new[] { "IllustrationId", "Provider", "ModelVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_AutoTaggedAt",
                table: "Illustrations",
                column: "AutoTaggedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_IsDeleted_CreatedAt",
                table: "Illustrations",
                columns: new[] { "IsDeleted", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_IsDeleted_IsFavorite",
                table: "Illustrations",
                columns: new[] { "IsDeleted", "IsFavorite" });

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_Rating",
                table: "Illustrations",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_Source",
                table: "Illustrations",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_IllustrationId_IsRejected",
                table: "IllustrationTags",
                columns: new[] { "IllustrationId", "IsRejected" });

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_TagId_IsRejected",
                table: "IllustrationTags",
                columns: new[] { "TagId", "IsRejected" });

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

            migrationBuilder.CreateIndex(
                name: "IX_ManagedStorageRoots_CreatedAt",
                table: "ManagedStorageRoots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedStorageRoots_Name",
                table: "ManagedStorageRoots",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropTable(
                name: "AuthorExternalAccounts");

            migrationBuilder.DropTable(
                name: "BackgroundJobs");

            migrationBuilder.DropTable(
                name: "DuplicateGroupSnapshots");

            migrationBuilder.DropTable(
                name: "IllustrationAuthors");

            migrationBuilder.DropTable(
                name: "IllustrationExternalSources");

            migrationBuilder.DropTable(
                name: "IllustrationFiles");

            migrationBuilder.DropTable(
                name: "IllustrationInferenceLogs");

            migrationBuilder.DropTable(
                name: "IllustrationTags");

            migrationBuilder.DropTable(
                name: "LibraryInitializationItems");

            migrationBuilder.DropTable(
                name: "ManagedStorageRoots");

            migrationBuilder.DropTable(
                name: "Authors");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropTable(
                name: "Illustrations");

            migrationBuilder.DropTable(
                name: "LibraryInitializationRuns");
        }
    }
}
