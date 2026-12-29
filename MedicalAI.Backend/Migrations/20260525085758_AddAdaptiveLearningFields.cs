using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicalAI.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddAdaptiveLearningFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Difficulty",
                table: "TrainingAnalytics",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ImprovementArea",
                table: "TrainingAnalytics",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RecommendedNextCase",
                table: "TrainingAnalytics",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Difficulty",
                table: "TrainingAnalytics");

            migrationBuilder.DropColumn(
                name: "ImprovementArea",
                table: "TrainingAnalytics");

            migrationBuilder.DropColumn(
                name: "RecommendedNextCase",
                table: "TrainingAnalytics");
        }
    }
}
