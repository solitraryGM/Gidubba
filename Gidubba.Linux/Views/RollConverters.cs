using Avalonia.Data.Converters;

namespace TableForge.Views;

/// <summary>Small value converters for the Roll screen, standing in for the Windows build's data triggers.</summary>
public static class RollConverters
{
    /// <summary>True when a count is exactly 1 (a sequence of one step needs no step headings or current marker).</summary>
    public static readonly IValueConverter IsOne = new FuncValueConverter<int, bool>(count => count == 1);

    /// <summary>The opposite: several steps, so each is named.</summary>
    public static readonly IValueConverter IsNotOne = new FuncValueConverter<int, bool>(count => count != 1);

    /// <summary>A result line with a result-set heading sits in the second column, beside it; without one it starts in the first.</summary>
    public static readonly IValueConverter ColumnForHeading = new FuncValueConverter<bool, int>(hasHeading => hasHeading ? 1 : 0);

    /// <summary>…and then spans both columns.</summary>
    public static readonly IValueConverter SpanForHeading = new FuncValueConverter<bool, int>(hasHeading => hasHeading ? 1 : 2);
}
