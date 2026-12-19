using System.Windows;
using System.Windows.Input;

namespace Kadr;

/// <summary>Маленькое тёмное окно: подтверждение («Удалить все закладки?») или ввод текста (название закладки).</summary>
public partial class DialogWindow : Window
{
    private DialogWindow(Window owner, string header, string message, string okText)
    {
        InitializeComponent();
        Owner = owner;
        HeaderText.Text = header;
        MessageText.Text = message;
        MessageText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        OkButton.Content = okText;
    }

    /// <summary>Спросить «да / нет»; true — пользователь нажал кнопку действия.</summary>
    public static bool Confirm(Window owner, string header, string message, string okText) =>
        new DialogWindow(owner, header, message, okText).ShowDialog() == true;

    /// <summary>Попросить ввести текст; null — отмена.</summary>
    public static string? AskText(Window owner, string header, string message, string initial, string okText)
    {
        var dialog = new DialogWindow(owner, header, message, okText);
        dialog.Input.Visibility = Visibility.Visible;
        dialog.Input.Text = initial;
        dialog.Loaded += (_, _) =>
        {
            dialog.Input.Focus();
            dialog.Input.SelectAll();
        };
        return dialog.ShowDialog() == true ? dialog.Input.Text : null;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Enter)
        {
            DialogResult = true;
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
