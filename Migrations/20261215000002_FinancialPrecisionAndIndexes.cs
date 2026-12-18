using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseApp.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(DBContext))]
    [Migration("20261215000002_FinancialPrecisionAndIndexes")]    
    public partial class FinancialPrecisionAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // إعادة بناء جدول DetailItem لتحويل Amount من REAL إلى TEXT بدقة مالية دون فقدان البيانات
            migrationBuilder.Sql(
                """
                PRAGMA foreign_keys = OFF;

                CREATE TABLE "ef_temp_DetailItem" (
                    "id" INTEGER NOT NULL CONSTRAINT "PK_DetailItem" PRIMARY KEY AUTOINCREMENT,
                    "ParentID" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Note" TEXT NULL,
                    CONSTRAINT "FK_DetailItem_TreeItem_ParentID" FOREIGN KEY ("ParentID") REFERENCES "TreeItem" ("id") ON DELETE CASCADE
                );

                INSERT INTO "ef_temp_DetailItem" ("id", "ParentID", "Date", "Amount", "Note")
                SELECT
                    "id",
                    "ParentID",
                    "Date",
                    CASE
                        WHEN typeof("Amount") IN ('real', 'integer') OR "Amount" LIKE '%e%' OR "Amount" LIKE '%E%' THEN
                            CASE
                                WHEN ABS(CAST("Amount" AS REAL) - ROUND(CAST("Amount" AS REAL), 2)) < 0.00001
                                    THEN PRINTF('%.2f', CAST("Amount" AS REAL))
                                ELSE PRINTF('%.4f', CAST("Amount" AS REAL))
                            END
                        ELSE CAST("Amount" AS TEXT)
                    END,
                    "Note"
                FROM "DetailItem";

                DROP TABLE "DetailItem";
                ALTER TABLE "ef_temp_DetailItem" RENAME TO "DetailItem";

                PRAGMA foreign_keys = ON;
                """,
                suppressTransaction: true);

            migrationBuilder.CreateIndex(
                name: "IX_DetailItem_Date",
                table: "DetailItem",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_DetailItem_ParentID",
                table: "DetailItem",
                column: "ParentID");

            migrationBuilder.CreateIndex(
                name: "IX_DetailItem_Date_ParentID",
                table: "DetailItem",
                columns: new[] { "Date", "ParentID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DetailItem_Date",
                table: "DetailItem");

            migrationBuilder.DropIndex(
                name: "IX_DetailItem_ParentID",
                table: "DetailItem");

            migrationBuilder.DropIndex(
                name: "IX_DetailItem_Date_ParentID",
                table: "DetailItem");
        }
    }
}
