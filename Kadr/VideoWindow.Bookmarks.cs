using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Kadr;

// Закладки (пожелание пользователя 2026-12-19): Alt+I ставит закладку в текущем файле, меню «Закладки ▸»
// в контекстном меню окна видео — закладки этого файла, «Все закладки…» — окно со всеми фильмами.
// Хранение — Storage.*Bookmark* (bookmarks.json).
public partial class VideoWindow
{
    private BookmarksWindow? _bookmarksWindow;

    /// <summary>Alt+I (Alt+Ш): закладка на текущей секунде (если на этой секунде уже есть — новая не ставится).</summary>
    internal void AddBookmark()
    {
        if (_actions is null || !_fileLoaded || _playlist.Current is not { } item || IsUrl(item.Path)
            || _actions.CurrentTime is not { } position)
            return;
        var time = ControlPanelWindow.FormatTime(position);
        _actions.Osd(Storage.AddBookmark(item.Path, position) ? $"Закладка: {time}" : $"Закладка уже есть: {time}");
    }

    /// <summary>
    /// Пункты подменю «Закладки»: закладки текущего файла по времени (щелчок — перейти, правый щелчок —
    /// переименовать или удалить), «Все закладки…», «Удалить все закладки этого файла…».
    /// </summary>
    private List<Control> BookmarkItems()
    {
        List<Control> items = [];
        var path = _playlist.Current is { } item && !IsUrl(item.Path) ? item.Path : null;
        if (path is not null)
        {
            var bookmarks = Storage.BookmarksOf(path);
            if (bookmarks.Count == 0)
                items.Add(new MenuItem { Header = "Закладок нет — Alt+I (Alt+Ш) ставит закладку", IsEnabled = false });
            foreach (var bookmark in bookmarks)
            {
                var row = TrackItem(bookmark.Label, false, () => SeekToBookmark(bookmark));
                row.ToolTip = "Щелчок — перейти, правый щелчок — переименовать или удалить";
                // Правый щелчок по пункту меню WPF считает обычным щелчком — перехватываем его раньше.
                row.PreviewMouseRightButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    ShowBookmarkActions(this, path, bookmark);
                };
                items.Add(row);
            }
            items.Add(new Separator());
            items.Add(Item("Все закладки…", ShowAllBookmarks));
            items.Add(Item("Удалить все закладки этого файла…", () => RemoveAllBookmarks(path),
                enabled: bookmarks.Count > 0));
        }
        else
        {
            items.Add(Item("Все закладки…", ShowAllBookmarks));
        }
        return items;
    }

    /// <summary>Перейти к закладке в текущем файле; пауза или воспроизведение не меняются.</summary>
    private void SeekToBookmark(Bookmark bookmark) => _actions?.SeekTo(bookmark.Position, BookmarkCaption(bookmark));

    private static string BookmarkCaption(Bookmark bookmark) =>
        string.IsNullOrWhiteSpace(bookmark.Name) ? "Закладка" : $"Закладка: {bookmark.Name}";

    /// <summary>
    /// Из окна «Все закладки»: если это текущий файл — просто перейти; иначе открыть фильм, как двойным
    /// щелчком в проводнике (плейлист — его папка), на месте закладки и на паузе.
    /// </summary>
    internal void OpenBookmark(string path, Bookmark bookmark)
    {
        if (_fileLoaded && _playlist.Current is { } item
            && string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))
        {
            SeekToBookmark(bookmark);
            return;
        }
        if (!File.Exists(path))
            return;
        OpenFile(path, new StartAt(bookmark.Position, BookmarkCaption(bookmark)));
    }

    /// <summary>Маленькое меню по правому щелчку на закладке: «Переименовать…», «Удалить».</summary>
    internal void ShowBookmarkActions(Window owner, string path, Bookmark bookmark)
    {
        var menu = new ContextMenu { PlacementTarget = owner, Placement = PlacementMode.MousePoint };
        menu.Items.Add(Item("Переименовать…", () => RenameBookmark(owner, path, bookmark)));
        menu.Items.Add(Item("Удалить", () =>
        {
            Storage.RemoveBookmark(path, bookmark.Position);
            _actions?.Osd($"Закладка удалена: {ControlPanelWindow.FormatTime(bookmark.Position)}");
        }));
        menu.IsOpen = true;
    }

    private static void RenameBookmark(Window owner, string path, Bookmark bookmark)
    {
        var name = DialogWindow.AskText(owner, "Название закладки",
            $"{ControlPanelWindow.FormatTime(bookmark.Position)} · {Path.GetFileName(path)}",
            bookmark.Name ?? "", "Сохранить");
        if (name is not null)
            Storage.RenameBookmark(path, bookmark.Position, name);
    }

    private void RemoveAllBookmarks(string path)
    {
        var count = Storage.BookmarksOf(path).Count;
        if (count == 0)
            return;
        if (!DialogWindow.Confirm(this, "Удалить все закладки этого файла?",
                $"{Path.GetFileName(path)} — закладок: {count}. Вернуть их будет нельзя.", "Удалить"))
            return;
        Storage.RemoveAllBookmarks(path);
        _actions?.Osd("Закладки этого файла удалены");
    }

    /// <summary>Окно «Все закладки» — одно на плеер: если уже открыто, просто выходит вперёд.</summary>
    private void ShowAllBookmarks()
    {
        if (_bookmarksWindow is not null)
        {
            _bookmarksWindow.Activate();
            return;
        }
        _bookmarksWindow = new BookmarksWindow(this);
        _bookmarksWindow.Closed += (_, _) => _bookmarksWindow = null;
        _bookmarksWindow.Show();
    }
}
