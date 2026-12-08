using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetShelter.Data.Migrations
{
    /// <inheritdoc />
    public partial class SplitAnimalColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Новите колони (числа от изброимия тип AnimalColor).
            migrationBuilder.AddColumn<int>(
                name: "PrimaryColor",
                table: "Animals",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SecondaryColor",
                table: "Animals",
                type: "int",
                nullable: true);

            // 2. Пренасяме старите текстови цветове, за да не се загубят данни.
            //    Пример: „бял с кафяви петна“ → основен Бял (2), допълнителен Кафяв (4).
            //    Непознатите текстове остават „Неуточнен“ (0) и служителят ги избира наново.
            migrationBuilder.Sql(@"
UPDATE Animals SET PrimaryColor = CASE
    WHEN Color LIKE N'бял%' THEN 2
    WHEN Color LIKE N'черн%' THEN 1
    WHEN Color LIKE N'сив%' THEN 3
    WHEN Color LIKE N'кафяв%' THEN 4
    WHEN Color LIKE N'риж%' THEN 5
    WHEN Color LIKE N'злат%' THEN 6
    WHEN Color LIKE N'крем%' THEN 7
    WHEN Color LIKE N'тигр%' THEN 8
    WHEN Color LIKE N'трицвет%' THEN 9
    WHEN Color LIKE N'пъст%' OR Color LIKE N'%-%' THEN 10
    ELSE 0 END,
SecondaryColor = CASE
    WHEN Color LIKE N'% с %черн%' THEN 1
    WHEN Color LIKE N'% с %бял%' OR Color LIKE N'% с %бел%' THEN 2
    WHEN Color LIKE N'% с %сив%' THEN 3
    WHEN Color LIKE N'% с %кафяв%' THEN 4
    WHEN Color LIKE N'% с %риж%' THEN 5
    ELSE NULL END
WHERE Color IS NOT NULL;");

            // 3. Едва сега махаме старата колона.
            migrationBuilder.DropColumn(
                name: "Color",
                table: "Animals");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrimaryColor",
                table: "Animals");

            migrationBuilder.DropColumn(
                name: "SecondaryColor",
                table: "Animals");

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Animals",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }
    }
}
