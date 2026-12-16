using System;
using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

#nullable disable

namespace ExpenseApp.Migrations
{
    [DbContext(typeof(DBContext))]
    partial class DBContextModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder.HasAnnotation("ProductVersion", "10.0.16");

            modelBuilder.Entity("ExpenseApp.Models.DetailItem", b =>
                {
                    b.Property<int>("ID")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("INTEGER")
                        .HasColumnName("id");

                    b.Property<decimal>("Amount")
                        .HasColumnType("TEXT")
                        .HasColumnName("Amount");

                    b.Property<DateTime>("Date")
                        .HasColumnType("TEXT")
                        .HasColumnName("Date");

                    b.Property<string>("Note")
                        .HasMaxLength(100)
                        .HasColumnType("TEXT")
                        .HasColumnName("Note");

                    b.Property<int>("ParentID")
                        .HasColumnType("INTEGER")
                        .HasColumnName("ParentID");

                    b.HasKey("ID");

                    b.HasIndex("Date")
                        .HasDatabaseName("IX_DetailItem_Date");

                    b.HasIndex("ParentID")
                        .HasDatabaseName("IX_DetailItem_ParentID");

                    b.HasIndex("Date", "ParentID")
                        .HasDatabaseName("IX_DetailItem_Date_ParentID");

                    b.ToTable("DetailItem", (string)null);
                });

            modelBuilder.Entity("ExpenseApp.Models.TreeItem", b =>
                {
                    b.Property<int>("ID")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("INTEGER")
                        .HasColumnName("id");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("TEXT")
                        .HasColumnName("Title");

                    b.Property<string>("color")
                        .HasMaxLength(20)
                        .HasColumnType("TEXT")
                        .HasColumnName("color");

                    b.Property<string>("iconPath")
                        .HasMaxLength(100)
                        .HasColumnType("TEXT")
                        .HasColumnName("iconPath");

                    b.HasKey("ID");

                    b.ToTable("TreeItem", (string)null);

                    b.HasData(
                        new
                        {
                            ID = 1,
                            Title = "طعام",
                            color = "#00FFFF"
                        },
                        new
                        {
                            ID = 2,
                            Title = "مواصلات",
                            color = "#FFE4C4"
                        },
                        new
                        {
                            ID = 3,
                            Title = "صحة",
                            color = "#0000FF"
                        },
                        new
                        {
                            ID = 4,
                            Title = "رفاهية",
                            color = "#8A2BE2"
                        },
                        new
                        {
                            ID = 5,
                            Title = "فواتير",
                            color = "#A52A2A"
                        });
                });

            modelBuilder.Entity("ExpenseApp.Models.DetailItem", b =>
                {
                    b.HasOne("ExpenseApp.Models.TreeItem", null)
                        .WithMany("Details")
                        .HasForeignKey("ParentID")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("ExpenseApp.Models.TreeItem", b =>
                {
                    b.Navigation("Details");
                });
#pragma warning restore 612, 618
        }
    }
}
