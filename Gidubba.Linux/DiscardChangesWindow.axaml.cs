using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TableForge;

/// <summary>Asked before leaving unsaved table work. <see cref="Discarded"/> is true only for Discard changes.</summary>
public partial class DiscardChangesWindow : Window
{
    public DiscardChangesWindow()
    {
        InitializeComponent();
        Opened += (_, _) => KeepEditing.Focus();
    }

    public bool Discarded { get; private set; }

    private void Discard_Click(object? sender, RoutedEventArgs e)
    {
        Discarded = true;
        Close();
    }

    private void Keep_Click(object? sender, RoutedEventArgs e) => Close();
}
