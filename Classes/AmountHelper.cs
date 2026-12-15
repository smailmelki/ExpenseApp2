using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ExpenseApp.Classes;

/// <summary>
/// أدوات مساعدة دقيقة للحسابات المالية وتحليل المبالغ المدخلة بشكل مستقل عن لغة الجهاز.
/// </summary>
public static partial class AmountHelper
{
    [GeneratedRegex(@"^\d+([.]\d{1,4})?$")]
    private static partial Regex ValidAmountPattern();

    /// <summary>
    /// يحوّل النص المدخل إلى decimal بدقة مالية مع دعم النقطة والفاصلة العشرية والأرقام العربية.
    /// </summary>
    public static bool TryParseAmount(string? input, out decimal amount, bool allowZero = false)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        string normalized = NormalizeDigits(input.Trim()).Replace(',', '.');

        if (!ValidAmountPattern().IsMatch(normalized))
            return false;

        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal parsed))
            return false;

        if (parsed < 0m || (!allowZero && parsed == 0m))
            return false;

        amount = parsed;
        return true;
    }

    public static decimal ParseBudget(string? input)
    {
        return TryParseAmount(input, out decimal budget, allowZero: true) ? budget : 0m;
    }

    public static decimal RoundForCurrency(decimal amount, CultureInfo? culture = null)
    {
        int digits = culture?.NumberFormat.CurrencyDecimalDigits ?? 2;
        return Math.Round(amount, digits, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateRemaining(decimal budget, decimal spent)
    {
        return budget - spent;
    }

    public static string FormatInputAmount(decimal amount)
    {
        return amount.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string NormalizeDigits(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (c >= '\u0660' && c <= '\u0669')
                sb.Append((char)('0' + (c - '\u0660')));
            else if (c >= '\u06F0' && c <= '\u06F9')
                sb.Append((char)('0' + (c - '\u06F0')));
            else
                sb.Append(c);
        }
        return sb.ToString();
    }
}
