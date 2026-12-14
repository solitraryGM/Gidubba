using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TableForge;

/// <summary>A small message / question window, built in code. Stands in for WPF's MessageBox.</summary>
internal sealed class MessageWindow : Window
{
    /// <summary>True when the first (default) button was chosen.</summary>
    public bool Result { get; private set; }

    public MessageWindow(string title, string message, string primary, string? secondary, bool secondaryIsDefault = false)
    {
        Title = title;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = App.WindowIcon;

        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };

        var first = new Button { Content = primary, IsDefault = !secondaryIsDefault || secondary is null, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
        first.Click += (_, _) => { Result = true; Close(true); };
        buttons.Children.Add(first);

        if (secondary is not null)
        {
            var second = new Button { Content = secondary, IsCancel = true, IsDefault = secondaryIsDefault, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            second.Click += (_, _) => { Result = false; Close(false); };
            buttons.Children.Add(second);
            if (secondaryIsDefault) Opened += (_, _) => second.Focus();
        }

        Content = new StackPanel { Margin = new Thickness(18), Children = { text, buttons } };
    }
}

/// <summary>Message boxes and modal windows, in the synchronous shape the shared view models expect.</summary>
internal static class Dialogs
{
    /// <summary>A Yes/No (or OK/Cancel) question. Closing the window counts as the second answer.</summary>
    public static bool Confirm(string message, string title, string yes = "Yes", string no = "No", bool defaultNo = false)
    {
        var window = new MessageWindow(title, message, yes, no, defaultNo);
        ShowModal(window);
        return window.Result;
    }

    /// <summary>A message with one OK button.</summary>
    public static void Info(string message, string? title = null) =>
        ShowModal(new MessageWindow(title ?? AppInfo.Title, message, "OK", null));

    /// <summary>Shows a window modally over the main window and returns once it is closed.</summary>
    public static void ShowModal(Window dialog)
    {
        KeepRequestedSize(dialog);
        var owner = App.MainWindow;
        if (owner is { IsVisible: true })
        {
            UiSync.Wait(dialog.ShowDialog(owner));
            return;
        }

        // No visible owner (nothing is open yet): show it on its own and wait for it to close.
        var closed = new TaskCompletionSource();
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.Show();
        UiSync.Wait(closed.Task);
    }

    /// <summary>
    /// Some window managers (i3, for one) float a dialog at its minimum size, because Avalonia does not say which size it asked
    /// for. Once it is open, ask again for its own Width and Height, kept within the screen, so a review window is not squeezed.
    /// Windows that size to their content are left alone.
    /// </summary>
    private static void KeepRequestedSize(Window dialog)
    {
        if (dialog.SizeToContent != SizeToContent.Manual || double.IsNaN(dialog.Width) || double.IsNaN(dialog.Height)) return;
        var width = dialog.Width;
        var height = dialog.Height;
        dialog.Opened += (_, _) =>
        {
            var screen = dialog.Screens.ScreenFromWindow(dialog) ?? dialog.Screens.Primary;
            if (screen is not null)
            {
                var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
                width = Math.Max(dialog.MinWidth, Math.Min(width, screen.WorkingArea.Width / scale - 40));
                height = Math.Max(dialog.MinHeight, Math.Min(height, screen.WorkingArea.Height / scale - 40));
            }
            // Avalonia may already believe the window has this size (the window manager did not say otherwise), and Width and
            // Height still hold the requested values, so nudge them to make the request reach the window manager again.
            // Once now, and once more after the window manager has placed the window (it may size it after Opened).
            void Request()
            {
                dialog.Width = width - 1;
                dialog.Height = height - 1;
                dialog.Width = width;
                dialog.Height = height;
            }
            Request();
            Avalonia.Threading.DispatcherTimer.RunOnce(Request, TimeSpan.FromMilliseconds(150));
        };
    }
}
