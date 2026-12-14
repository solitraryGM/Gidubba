using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TableForge;

/// <summary>The review before a Fantasy Grounds Unity module is saved (see <see cref="ViewModels.FguExportReviewViewModel"/>): <see cref="Saved"/> means Save Module…</summary>
public partial class FguExportReviewWindow : Window
{
    public FguExportReviewWindow() => InitializeComponent();

    /// <summary>True only when Save Module… was chosen and the review allows it.</summary>
    public bool Saved { get; private set; }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        // A setting still being typed is applied first (its box updates on losing focus), so the module saved is the one the review shows.
        if (sender is Button button) button.Focus();
        if (DataContext is not ViewModels.FguExportReviewViewModel { CanConfirmSave: true }) return;
        Saved = true;
        Close();
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        Saved = false;
        Close();
    }
}
