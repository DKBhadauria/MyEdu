using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiInterviewCoach.Infrastructure.Persistence.Migrations.AppDb
{
    /// <inheritdoc />
    public partial class AddInterviewReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InterviewReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CandidateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InterviewSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OverallScore = table.Column<double>(type: "REAL", nullable: false),
                    ReadinessScore = table.Column<double>(type: "REAL", nullable: false),
                    ReportJson = table.Column<string>(type: "TEXT", nullable: false),
                    GeneratedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterviewReports_Candidates_CandidateId",
                        column: x => x.CandidateId,
                        principalTable: "Candidates",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_InterviewReports_InterviewSessions_InterviewSessionId",
                        column: x => x.InterviewSessionId,
                        principalTable: "InterviewSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewReports_CandidateId_GeneratedAt",
                table: "InterviewReports",
                columns: new[] { "CandidateId", "GeneratedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewReports_InterviewSessionId",
                table: "InterviewReports",
                column: "InterviewSessionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InterviewReports");
        }
    }
}
