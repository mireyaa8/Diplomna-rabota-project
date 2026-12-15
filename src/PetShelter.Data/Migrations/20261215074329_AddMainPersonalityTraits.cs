using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetShelter.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMainPersonalityTraits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsMain",
                table: "PersonalityTraits",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 1,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 2,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 3,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 4,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 5,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 6,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 7,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 8,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 9,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 10,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 11,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 12,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 13,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 14,
                column: "IsMain",
                value: true);

            migrationBuilder.UpdateData(
                table: "PersonalityTraits",
                keyColumn: "Id",
                keyValue: 15,
                column: "IsMain",
                value: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsMain",
                table: "PersonalityTraits");
        }
    }
}
