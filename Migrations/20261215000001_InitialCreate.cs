using System;
using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ExpenseApp.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(DBContext))]
    [Migration("20261215000001_InitialCreate")]    
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TreeItem",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    color = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    iconPath = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TreeItem", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "DetailItem",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ParentID = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Amount = table.Column<double>(type: "REAL", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetailItem", x => x.id);
                    table.ForeignKey(
                        name: "FK_DetailItem_TreeItem_ParentID",
                        column: x => x.ParentID,
                        principalTable: "TreeItem",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "TreeItem",
                columns: new[] { "id", "Title", "color", "iconPath" },
                columnTypes: new[] { "INTEGER", "TEXT", "TEXT", "TEXT" },
                values: new object[,]
                {
                    { 1, "طعام", "#00FFFF", null },
                    { 2, "مواصلات", "#FFE4C4", null },
                    { 3, "صحة", "#0000FF", null },
                    { 4, "رفاهية", "#8A2BE2", null },
                    { 5, "فواتير", "#A52A2A", null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DetailItem");

            migrationBuilder.DropTable(
                name: "TreeItem");
        }
    }
}
