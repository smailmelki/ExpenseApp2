using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ExpenseApp.Models;

public class DBContext : DbContext
{
    private readonly string? _customDatabasePath;

    public DBContext()
    {
    }

    public DBContext(DbContextOptions<DBContext> options) : base(options)
    {
    }

    public DBContext(string customDatabasePath)
    {
        _customDatabasePath = customDatabasePath;
    }

    public DbSet<TreeItem> TreeItems { get; set; }
    public DbSet<DetailItem> DetailItems { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        if (optionsBuilder.IsConfigured)
            return;

        string dbPath = string.IsNullOrWhiteSpace(_customDatabasePath)
            ? DatabasePathHelper.GetDatabasePath()
            : _customDatabasePath;

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();

        optionsBuilder.UseSqlite(connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DetailItem>(entity =>
        {
            entity.ToTable("DetailItem");
            entity.HasKey(e => e.ID);

            entity.Property(e => e.ID)
                  .IsRequired()
                  .HasColumnName("id");
            entity.Property(e => e.ParentID)
                  .IsRequired()
                  .HasColumnName("ParentID");
            entity.Property(e => e.Date)
                  .IsRequired()
                  .HasColumnName("Date");
            entity.Property(e => e.Amount)
                  .IsRequired()
                  .HasColumnType("TEXT")
                  .HasColumnName("Amount");
            entity.Property(e => e.Note)
                  .HasMaxLength(100)
                  .HasColumnName("Note");

            entity.HasIndex(e => e.Date)
                  .HasDatabaseName("IX_DetailItem_Date");
            entity.HasIndex(e => e.ParentID)
                  .HasDatabaseName("IX_DetailItem_ParentID");
            entity.HasIndex(e => new { e.Date, e.ParentID })
                  .HasDatabaseName("IX_DetailItem_Date_ParentID");
        });

        modelBuilder.Entity<TreeItem>(entity =>
        {
            entity.ToTable("TreeItem");
            entity.HasKey(e => e.ID);

            entity.HasMany(tree => tree.Details)
                  .WithOne()
                  .HasForeignKey(detail => detail.ParentID)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.Property(e => e.ID)
                  .IsRequired()
                  .HasColumnName("id");
            entity.Property(e => e.Title)
                  .IsRequired()
                  .HasMaxLength(20)
                  .HasColumnName("Title");
            entity.Property(e => e.color)
                  .HasMaxLength(20)
                  .HasColumnName("color");
            entity.Property(e => e.iconPath)
                  .HasMaxLength(100)
                  .HasColumnName("iconPath");

            entity.HasData(
                new TreeItem { ID = 1, Title = "طعام", color = "#00FFFF" },
                new TreeItem { ID = 2, Title = "مواصلات", color = "#FFE4C4" },
                new TreeItem { ID = 3, Title = "صحة", color = "#0000FF" },
                new TreeItem { ID = 4, Title = "فواتير", color = "#8A2BE2" },
                new TreeItem { ID = 5, Title = "أخرى", color = "#e81414ff" }
            );
        });
    }
}
