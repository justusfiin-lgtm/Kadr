using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Kadr;

/// <summary>
/// Окно «Все закладки»: закладки всех фильмов, сгруппированные по файлам (по алфавиту).
/// Щелчок по закладке — открыть фильм на этом месте; правый щелчок — переименовать или удалить.
/// Обновляется само, когда закладки меняются в этом плеере.
/// </summary>
public partial class BookmarksWindow : Window
{
    private readonly VideoWindow _host;

    internal BookmarksWindow(VideoWindow host)
    {
        InitializeComponent();
        _host = host;
        Owner = host;
        Storage.BookmarksChanged += Refresh;
        Closed += (_, _) => Storage.BookmarksChanged -= Refresh;
        Refresh();
    }

    private void Refresh()
    {
        Groups.Children.Clear();
        var files = Storage.AllBookmarks().Values
            .Where(file => file.Bookmarks.Count > 0)
            .OrderBy(file => Path.GetFileName(file.Path), NaturalComparer.Instance)
            .ToList();
        var total = files.Sum(file => file.Bookmarks.Count);
        SummaryText.Text = total == 0
            ? "пока нет"
            : $"{total} {Plural(total, "закладка", "закладки", "закладок")} в {files.Count} {Plural(files.Count, "файле", "файлах", "файлах")}";

        if (files.Count == 0)
        {
            Groups.Children.Add(new TextBlock
            {
                Text = "Закладок пока нет.\nAlt+I (в русской раскладке Alt+Ш) во время просмотра ставит закладку.",
                Margin = new Thickness(16, 16, 16, 0),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brush("SecondaryTextBrush"),
            });
            return;
        }

        foreach (var file in files)
        {
            // Пропавший файл (удалён, диск не подключён) — закладки серые, но их можно переименовать и удалить.
            var exists = File.Exists(file.Path);
            var header = new StackPanel { Margin = new Thickness(16, 12, 16, 4) };
            header.Children.Add(new TextBlock
            {
                Text = Path.GetFileName(file.Path),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Brush(exists ? "TextBrush" : "SecondaryTextBrush"),
            });
            header.Children.Add(new TextBlock
            {
                Text = exists ? Path.GetDirectoryName(file.Path) : $"{Path.GetDirectoryName(file.Path)} — файл не найден",
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Brush("SecondaryTextBrush"),
                ToolTip = file.Path,
            });
            Groups.Children.Add(header);

            foreach (var bookmark in file.Bookmarks.OrderBy(b => b.Position))
            {
                var row = new Button
                {
                    Style = (Style)FindResource("BookmarkRow"),
                    Content = new TextBlock { Text = bookmark.Label, TextTrimming = TextTrimming.CharacterEllipsis },
                    Opacity = exists ? 1 : 0.5,
                    ToolTip = exists
                        ? "Щелчок — открыть на этом месте, правый щелчок — переименовать или удалить"
                        : "Файл не найден. Правый щелчок — переименовать или удалить",
                };
                var path = file.Path;
                row.Click += (_, _) =>
                {
                    if (exists)
                        _host.OpenBookmark(path, bookmark);
                };
                row.PreviewMouseRightButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    _host.ShowBookmarkActions(this, path, bookmark);
                };
                Groups.Children.Add(row);
            }
        }
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    /// <summary>«1 закладка», «2 закладки», «5 закладок».</summary>
    private static string Plural(int count, string one, string few, string many)
    {
        var lastTwo = count % 100;
        if (lastTwo is >= 11 and <= 14)
            return many;
        return (count % 10) switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many,
        };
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
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
