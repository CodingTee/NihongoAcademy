using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NihongoAcademy.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserLessonUnlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TutorMessages");

            migrationBuilder.DropTable(
                name: "TutorConversations");

            migrationBuilder.CreateTable(
                name: "UserLessonUnlocks",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    LessonId = table.Column<int>(type: "int", nullable: false),
                    UnlockedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserLessonUnlocks", x => new { x.UserId, x.LessonId });
                    table.ForeignKey(
                        name: "FK_UserLessonUnlocks_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserLessonUnlocks_LessonId",
                table: "UserLessonUnlocks",
                column: "LessonId");

            migrationBuilder.CreateIndex(
                name: "IX_UserLessonUnlocks_UserId",
                table: "UserLessonUnlocks",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserLessonUnlocks");

            migrationBuilder.CreateTable(
                name: "TutorConversations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    LastActiveDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TutorConversations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TutorMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StepsJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TutorMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TutorMessages_TutorConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "TutorConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TutorConversations_LastActiveDate",
                table: "TutorConversations",
                column: "LastActiveDate");

            migrationBuilder.CreateIndex(
                name: "IX_TutorConversations_UserId",
                table: "TutorConversations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TutorMessages_ConversationId",
                table: "TutorMessages",
                column: "ConversationId");
        }
    }
}
