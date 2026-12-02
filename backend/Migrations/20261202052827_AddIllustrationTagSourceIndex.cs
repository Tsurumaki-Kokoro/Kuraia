using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kuraia.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddIllustrationTagSourceIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_IllustrationTags_TagId_Source_Active",
                table: "IllustrationTags",
                columns: new[] { "TagId", "Source" },
                filter: "\"IsRejected\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IllustrationTags_TagId_Source_Active",
                table: "IllustrationTags");
        }
    }
}
