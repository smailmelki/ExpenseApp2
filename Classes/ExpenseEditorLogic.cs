using ExpenseApp.Models;

namespace ExpenseApp.Classes;

/// <summary>
/// منطق إنشاء وتعديل المصروف مع الحفاظ على التاريخ الأصلي عند التعديل.
/// </summary>
public static class ExpenseEditorLogic
{
    public static void ApplyExpenseChanges(
        DetailItem target,
        int parentId,
        decimal amount,
        string? note,
        bool isEditMode,
        string? defaultNote = null,
        DateTime? nowOverride = null)
    {
        target.ParentID = parentId;
        if (!isEditMode && target.ID == 0)
        {
            target.Date = nowOverride ?? DateTime.Now;
        }
        target.Amount = amount;
        target.Note = !string.IsNullOrWhiteSpace(note)
            ? note.Trim()
            : (defaultNote ?? string.Empty);
    }
}
