using System.Windows;

namespace FiveStack.wpf;

// The console's two dialogs, styled like the rest of the screen.
public partial class DialogWindow : Window
{
    private DialogWindow(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        Loaded += (_, _) => CancelButton.Focus();
    }

    private void Primary_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    // No title bar, so the dialog can be moved by dragging anywhere on its panel.
    private void Header_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
            DragMove();
    }

    // REQ-USE-004: names the device and action. Cancel is the default, so Enter or Esc never activates.
    public static bool ConfirmActivation(Window owner, string device)
    {
        var dialog = new DialogWindow(owner) { Title = $"Activate {device}" };
        dialog.Heading.Text = $"Activate {device}?";
        dialog.DeviceText.Text = device;
        dialog.ActionText.Text = "Activate";
        dialog.Message.Text = "Releases suppressant. This cannot be undone.";
        dialog.PrimaryButton.Content = "Activate";
        dialog.CancelButton.Content = "Cancel";
        return dialog.ShowDialog() == true;
    }

    // Closing is blocked while logging has failed and messages are unsaved.
    public static void UnsavedMessages(Window owner, int count)
    {
        var dialog = new DialogWindow(owner) { Title = "Unsaved messages" };
        dialog.Heading.Text = "Unsaved messages";
        dialog.Details.Visibility = Visibility.Collapsed;
        dialog.Message.Text = (count == 1 ? "1 message hasn't" : $"{count} messages haven't")
            + " been saved. Use Retry logging, then close.";
        dialog.PrimaryButton.Visibility = Visibility.Collapsed;
        dialog.CancelButton.Content = "OK";
        dialog.ShowDialog();
    }
}
