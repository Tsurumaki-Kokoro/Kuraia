using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddDuplicateGroupSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.CreateIndex(
                name: "IX_DuplicateGroupSnapshots_FileCount_TotalSizeBytes",
                table: "DuplicateGroupSnapshots",
                columns: new[] { "FileCount", "TotalSizeBytes" });

            migrationBuilder.CreateIndex(
                name: "IX_DuplicateGroupSnapshots_ReclaimableBytes_FileCount",
                table: "DuplicateGroupSnapshots",
                columns: new[] { "ReclaimableBytes", "FileCount" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DuplicateGroupSnapshots");
        }
    }
}
