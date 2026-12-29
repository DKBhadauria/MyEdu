using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevAssistant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGitPublishOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GitPublishOperations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DeveloperTaskId = table.Column<int>(type: "INTEGER", nullable: true),
                    RepositoryId = table.Column<int>(type: "INTEGER", nullable: true),
                    LocalPath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    RemoteUrl = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Branch = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    CommitMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    CommitSha = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    FilesCommitted = table.Column<int>(type: "INTEGER", nullable: false),
                    Log = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GitPublishOperations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GitPublishOperations_DeveloperTasks_DeveloperTaskId",
                        column: x => x.DeveloperTaskId,
                        principalTable: "DeveloperTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GitPublishOperations_Repositories_RepositoryId",
                        column: x => x.RepositoryId,
                        principalTable: "Repositories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GitPublishOperations_DeveloperTaskId",
                table: "GitPublishOperations",
                column: "DeveloperTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_GitPublishOperations_RepositoryId",
                table: "GitPublishOperations",
                column: "RepositoryId");

            migrationBuilder.CreateIndex(
                name: "IX_GitPublishOperations_StartedAtUtc",
                table: "GitPublishOperations",
                column: "StartedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GitPublishOperations");
        }
    }
}
