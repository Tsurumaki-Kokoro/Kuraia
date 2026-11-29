using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedStorageRootsAndScopedInit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TargetRootsJson",
                table: "LibraryInitializationRuns",
                type: "jsonb",
                nullable: true);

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

            migrationBuilder.CreateIndex(
                name: "IX_ManagedStorageRoots_CreatedAt",
                table: "ManagedStorageRoots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedStorageRoots_Name",
                table: "ManagedStorageRoots",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ManagedStorageRoots");

            migrationBuilder.DropColumn(
                name: "TargetRootsJson",
                table: "LibraryInitializationRuns");
        }
    }
}
