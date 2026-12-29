using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiInterviewCoach.Infrastructure.Persistence.Migrations.MemoryDb
{
    /// <inheritdoc />
    public partial class AddCandidateMemoryEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EvaluationMemories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CandidateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InterviewId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvaluationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OverallScore = table.Column<double>(type: "REAL", nullable: false),
                    TechnicalScore = table.Column<double>(type: "REAL", nullable: true),
                    CodingScore = table.Column<double>(type: "REAL", nullable: true),
                    ArchitectureScore = table.Column<double>(type: "REAL", nullable: true),
                    SystemDesignScore = table.Column<double>(type: "REAL", nullable: true),
                    CloudScore = table.Column<double>(type: "REAL", nullable: true),
                    AiScore = table.Column<double>(type: "REAL", nullable: true),
                    CommunicationScore = table.Column<double>(type: "REAL", nullable: true),
                    ConfidenceScore = table.Column<double>(type: "REAL", nullable: true),
                    QuestionsAttempted = table.Column<int>(type: "INTEGER", nullable: false),
                    QuestionsAnsweredCorrectly = table.Column<int>(type: "INTEGER", nullable: false),
                    WeakTopicCount = table.Column<int>(type: "INTEGER", nullable: false),
                    StrongTopicCount = table.Column<int>(type: "INTEGER", nullable: false),
                    DurationSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationMemories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuestionMemories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CandidateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuestionId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Technology = table.Column<string>(type: "TEXT", nullable: false),
                    Category = table.Column<string>(type: "TEXT", nullable: false),
                    Difficulty = table.Column<string>(type: "TEXT", nullable: false),
                    Score = table.Column<double>(type: "REAL", nullable: false),
                    AskedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionMemories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationMemories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CandidateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Technology = table.Column<string>(type: "TEXT", nullable: true),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationMemories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TopicMemories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CandidateId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Technology = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Score = table.Column<double>(type: "REAL", nullable: false),
                    Trend = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    LastAttemptedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsWeakArea = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsStrongArea = table.Column<bool>(type: "INTEGER", nullable: false),
                    RecentScoresJson = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopicMemories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationMemories_CandidateId_EvaluationDate",
                table: "EvaluationMemories",
                columns: new[] { "CandidateId", "EvaluationDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationMemories_CandidateId_InterviewId",
                table: "EvaluationMemories",
                columns: new[] { "CandidateId", "InterviewId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionMemories_CandidateId_AskedAt",
                table: "QuestionMemories",
                columns: new[] { "CandidateId", "AskedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationMemories_CandidateId",
                table: "RecommendationMemories",
                column: "CandidateId");

            migrationBuilder.CreateIndex(
                name: "IX_TopicMemories_CandidateId_Technology",
                table: "TopicMemories",
                columns: new[] { "CandidateId", "Technology" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvaluationMemories");

            migrationBuilder.DropTable(
                name: "QuestionMemories");

            migrationBuilder.DropTable(
                name: "RecommendationMemories");

            migrationBuilder.DropTable(
                name: "TopicMemories");
        }
    }
}
