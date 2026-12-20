using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskFlow.Migrations
{
    /// <summary>
    /// Teamworks: team workspaces with per-team leadership. Creates the Teamworks and
    /// TeamworkMembers tables, scopes invites and attendance sessions to a Teamwork,
    /// and drops the Invite.Role column (invites are always Member now).
    /// </summary>
    public partial class AddTeamwork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Teamworks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teamworks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Teamworks_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeamworkMembers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeamworkId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamworkMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamworkMembers_Teamworks_TeamworkId",
                        column: x => x.TeamworkId,
                        principalTable: "Teamworks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeamworkMembers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddColumn<int>(
                name: "TeamworkId",
                table: "Invites",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TeamworkId",
                table: "AttendanceSessions",
                type: "int",
                nullable: true);

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Invites");

            migrationBuilder.CreateIndex(
                name: "IX_Teamworks_CreatedByUserId",
                table: "Teamworks",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamworkMembers_UserId",
                table: "TeamworkMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamworkMembers_TeamworkId_UserId",
                table: "TeamworkMembers",
                columns: new[] { "TeamworkId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invites_TeamworkId",
                table: "Invites",
                column: "TeamworkId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessions_TeamworkId",
                table: "AttendanceSessions",
                column: "TeamworkId");

            migrationBuilder.AddForeignKey(
                name: "FK_Invites_Teamworks_TeamworkId",
                table: "Invites",
                column: "TeamworkId",
                principalTable: "Teamworks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceSessions_Teamworks_TeamworkId",
                table: "AttendanceSessions",
                column: "TeamworkId",
                principalTable: "Teamworks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invites_Teamworks_TeamworkId",
                table: "Invites");

            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceSessions_Teamworks_TeamworkId",
                table: "AttendanceSessions");

            migrationBuilder.DropTable(
                name: "TeamworkMembers");

            migrationBuilder.DropTable(
                name: "Teamworks");

            migrationBuilder.DropIndex(
                name: "IX_Invites_TeamworkId",
                table: "Invites");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceSessions_TeamworkId",
                table: "AttendanceSessions");

            migrationBuilder.DropColumn(
                name: "TeamworkId",
                table: "Invites");

            migrationBuilder.DropColumn(
                name: "TeamworkId",
                table: "AttendanceSessions");

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Invites",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Member");
        }
    }
}
