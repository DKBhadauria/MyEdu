using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiInterviewCoach.Infrastructure.Persistence.Migrations.AppDb
{
    /// <inheritdoc />
    public partial class AddCodingProblemToSessionQuestion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodingProblemJson",
                table: "InterviewSessionQuestion",
                type: "TEXT",
                maxLength: 8000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CodingProblemJson",
                table: "InterviewSessionQuestion");
        }
    }
}
