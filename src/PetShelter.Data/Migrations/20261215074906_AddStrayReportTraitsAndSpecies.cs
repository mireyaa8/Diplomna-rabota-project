using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetShelter.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStrayReportTraitsAndSpecies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SpeciesId",
                table: "StrayReports",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StrayReportTraits",
                columns: table => new
                {
                    StrayReportId = table.Column<int>(type: "int", nullable: false),
                    PersonalityTraitId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StrayReportTraits", x => new { x.StrayReportId, x.PersonalityTraitId });
                    table.ForeignKey(
                        name: "FK_StrayReportTraits_PersonalityTraits_PersonalityTraitId",
                        column: x => x.PersonalityTraitId,
                        principalTable: "PersonalityTraits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StrayReportTraits_StrayReports_StrayReportId",
                        column: x => x.StrayReportId,
                        principalTable: "StrayReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StrayReports_SpeciesId",
                table: "StrayReports",
                column: "SpeciesId");

            migrationBuilder.CreateIndex(
                name: "IX_StrayReportTraits_PersonalityTraitId",
                table: "StrayReportTraits",
                column: "PersonalityTraitId");

            migrationBuilder.AddForeignKey(
                name: "FK_StrayReports_Species_SpeciesId",
                table: "StrayReports",
                column: "SpeciesId",
                principalTable: "Species",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StrayReports_Species_SpeciesId",
                table: "StrayReports");

            migrationBuilder.DropTable(
                name: "StrayReportTraits");

            migrationBuilder.DropIndex(
                name: "IX_StrayReports_SpeciesId",
                table: "StrayReports");

            migrationBuilder.DropColumn(
                name: "SpeciesId",
                table: "StrayReports");
        }
    }
}
