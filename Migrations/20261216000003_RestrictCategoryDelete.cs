using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseApp.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(DBContext))]
    [Migration("20261216000003_RestrictCategoryDelete")]    
    public partial class RestrictCategoryDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            RebuildDetailItemWithDeleteRule(migrationBuilder, "RESTRICT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            RebuildDetailItemWithDeleteRule(migrationBuilder, "CASCADE");
        }

        private static void RebuildDetailItemWithDeleteRule(MigrationBuilder migrationBuilder, string deleteAction)
        {
            migrationBuilder.Sql(
                $"""
                PRAGMA foreign_keys = OFF;

                CREATE TABLE "ef_temp_DetailItem" (
                    "id" INTEGER NOT NULL CONSTRAINT "PK_DetailItem" PRIMARY KEY AUTOINCREMENT,
                    "ParentID" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Note" TEXT NULL,
                    CONSTRAINT "FK_DetailItem_TreeItem_ParentID" FOREIGN KEY ("ParentID") REFERENCES "TreeItem" ("id") ON DELETE {deleteAction}
                );

                INSERT INTO "ef_temp_DetailItem" ("id", "ParentID", "Date", "Amount", "Note")
                SELECT "id", "ParentID", "Date", "Amount", "Note"
                FROM "DetailItem";

                DROP TABLE "DetailItem";
                ALTER TABLE "ef_temp_DetailItem" RENAME TO "DetailItem";

                CREATE INDEX "IX_DetailItem_Date" ON "DetailItem" ("Date");
                CREATE INDEX "IX_DetailItem_ParentID" ON "DetailItem" ("ParentID");
                CREATE INDEX "IX_DetailItem_Date_ParentID" ON "DetailItem" ("Date", "ParentID");

                PRAGMA foreign_keys = ON;
                """,
                suppressTransaction: true);
        }
    }
}
