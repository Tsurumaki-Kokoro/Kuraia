using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IllustrationManagerBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddCoreQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IllustrationFiles_IllustrationId",
                table: "IllustrationFiles");

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_IsDeleted_CreatedAt",
                table: "Illustrations",
                columns: new[] { "IsDeleted", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_IsDeleted_IsFavorite",
                table: "Illustrations",
                columns: new[] { "IsDeleted", "IsFavorite" });

            migrationBuilder.CreateIndex(
                name: "IX_Illustrations_Source",
                table: "Illustrations",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_IllustrationId_LastModified",
                table: "IllustrationFiles",
                columns: new[] { "IllustrationId", "LastModified" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Illustrations_IsDeleted_CreatedAt",
                table: "Illustrations");

            migrationBuilder.DropIndex(
                name: "IX_Illustrations_IsDeleted_IsFavorite",
                table: "Illustrations");

            migrationBuilder.DropIndex(
                name: "IX_Illustrations_Source",
                table: "Illustrations");

            migrationBuilder.DropIndex(
                name: "IX_IllustrationFiles_IllustrationId_LastModified",
                table: "IllustrationFiles");

            migrationBuilder.CreateIndex(
                name: "IX_IllustrationFiles_IllustrationId",
                table: "IllustrationFiles",
                column: "IllustrationId");
        }
    }
}
