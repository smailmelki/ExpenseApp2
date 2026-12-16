using ExpenseApp.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseApp.Classes;

public record CategoryDeleteResult(bool Success, int LinkedExpenseCount, string? ErrorMessage = null);

public record CategoryValidationResult(bool IsValid, string NormalizedTitle, string? ErrorMessage = null);

/// <summary>
/// قواعد التحقق وحماية حذف التصنيفات لمنع حذف المصروفات المرتبطة.
/// </summary>
public static class CategoryLogic
{
    public const int MaxTitleLength = 20;

    public static CategoryValidationResult ValidateTitle(DBContext db, string? title, int editingCategoryId = 0)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return new CategoryValidationResult(false, string.Empty, "empty");

        if (normalized.Length > MaxTitleLength)
            return new CategoryValidationResult(false, normalized, "too_long");

        bool duplicateExists = db.TreeItems
            .AsNoTracking()
            .Where(t => t.ID != editingCategoryId)
            .AsEnumerable()
            .Any(t => string.Equals(t.Title?.Trim(), normalized, StringComparison.OrdinalIgnoreCase));

        if (duplicateExists)
            return new CategoryValidationResult(false, normalized, "duplicate");

        return new CategoryValidationResult(true, normalized);
    }

    public static int GetLinkedExpenseCount(DBContext db, int categoryId)
    {
        return db.DetailItems.Count(d => d.ParentID == categoryId);
    }

    public static CategoryDeleteResult TryDeleteCategory(DBContext db, int categoryId)
    {
        var entity = db.TreeItems.Find(categoryId);
        if (entity == null)
            return new CategoryDeleteResult(false, 0, "Category not found.");

        int linkedCount = GetLinkedExpenseCount(db, categoryId);
        if (linkedCount > 0)
        {
            return new CategoryDeleteResult(
                false,
                linkedCount,
                $"Cannot delete category '{entity.Title}' because it has {linkedCount} linked expense(s).");
        }

        db.TreeItems.Remove(entity);
        db.SaveChanges();
        return new CategoryDeleteResult(true, 0);
    }
}
