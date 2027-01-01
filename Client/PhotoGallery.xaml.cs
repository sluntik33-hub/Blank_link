using Microsoft.Win32;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BlankLink.Client;

public partial class PhotoGallery : UserControl
{
    const string Settings = @"HKEY_CURRENT_USER\Software\Rezon";
    const string FavoriteKey = "FavoritePhotos";
    const int Columns = 3;
    readonly PhotoTile[] catalog;
    PhotoTile[] filtered = [];
    PhotoTile? selected;
    Window? owner;
    bool resetting, released;

    internal event Action<WallpaperInfo>? Chosen;

    public PhotoGallery()
    {
        InitializeComponent();
        Resources["PhotoHeight"] = 72d;
        var saved = ReadFavorites();
        catalog = WallpaperCatalog.All.Select(photo => new PhotoTile(photo, saved.Contains(photo.Id))).ToArray();
        Categories.ItemsSource = catalog.Select(t => t.Photo.Category).Distinct().Order().Prepend("Все фоны").ToArray();
        Categories.SelectedIndex = 0;
        Categories.SelectionChanged += (_, _) => Filter();
        Query.TextChanged += (_, _) => Filter();
        Favorites.Checked += (_, _) => Filter();
        Favorites.Unchecked += (_, _) => Filter();
        Filter();
        IsVisibleChanged += (_, _) => SyncTiles();
        Loaded += (_, _) =>
        {
            owner = Window.GetWindow(this);
            if (owner != null) owner.StateChanged += WindowStateChanged;
            SyncTiles();
        };
        Unloaded += (_, _) =>
        {
            if (owner != null) owner.StateChanged -= WindowStateChanged;
            owner = null;
            ReleaseTiles();
        };
    }

    // Minimising a WPF window does not always change its children's IsVisible.
    void WindowStateChanged(object? sender, EventArgs args) => SyncTiles();

    void SyncTiles()
    {
        if (!IsVisible || owner?.WindowState == WindowState.Minimized) ReleaseTiles();
        else if (released)
        {
            released = false;
            PhotoRows.ItemsSource = filtered.Chunk(Columns).ToArray();
            ScrollToSelection();
        }
    }

    internal void ReleaseTiles()
    {
        ClearHover();
        if (released) return;
        released = true;
        // Discard the recycled visuals and their ImageBrush references. Keep
        // selection, search and favourites in the much smaller metadata list.
        PhotoRows.ItemsSource = null;
    }

    internal void SelectPhoto(WallpaperInfo item)
    {
        if (selected?.Photo.Id == item.Id) return;
        var tile = catalog.FirstOrDefault(t => t.Photo.Id == item.Id);
        if (tile == null) return;
        selected?.MarkSelected(false);
        selected = tile;
        tile.MarkSelected(true);
        ScrollToSelection();
    }

    void ScrollToSelection()
    {
        if (released || selected == null) return;
        int index = Array.IndexOf(filtered, selected);
        if (index >= 0) PhotoRows.ScrollIntoView(PhotoRows.Items[index / Columns]);
    }

    internal void FocusSelection()
    {
        if (released) return;
        if (filtered.Length == 0) Query.Focus();
        else FocusTile(Math.Max(0, Array.IndexOf(filtered, selected)));
    }

    void Choose(object sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: PhotoTile tile })
            Apply(tile);
    }

    void Apply(PhotoTile tile)
    {
        SelectPhoto(tile.Photo);
        Chosen?.Invoke(tile.Photo);
    }

    void ToggleFavorite(object sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: PhotoTile tile })
            ChangeFavorite(tile);
    }

    void ChangeFavorite(PhotoTile tile)
    {
        tile.ToggleFavorite();
        SaveWarning.Visibility = SaveFavorites() ? Visibility.Collapsed : Visibility.Visible;
        if (Favorites.IsChecked != true) return;

        int index = Array.IndexOf(filtered, tile);
        bool restoreFocus = PhotoRows.IsKeyboardFocusWithin;
        Filter();
        if (filtered.Length == 0) Favorites.Focus();
        else if (restoreFocus) FocusTile(Math.Clamp(index, 0, filtered.Length - 1));
    }

    static HashSet<int> ReadFavorites()
    {
        var saved = new HashSet<int>();
        try
        {
            if (Registry.GetValue(Settings, FavoriteKey, null) is string[] ids)
                foreach (string id in ids)
                    if (int.TryParse(id, CultureInfo.InvariantCulture, out int number)) saved.Add(number);
        }
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException) { }
        return saved;
    }

    bool SaveFavorites()
    {
        try
        {
            var ids = catalog.Where(t => t.Favorite).Select(t => t.Photo.Id.ToString(CultureInfo.InvariantCulture));
            Registry.SetValue(Settings, FavoriteKey, ids.ToArray(), RegistryValueKind.MultiString);
            return true;
        }
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Virtualize rows rather than realizing 111 visual trees in a WrapPanel.
    void Filter()
    {
        if (resetting) return;
        ClearHover();
        string query = Normalize(Query.Text);
        bool favorites = Favorites.IsChecked == true;
        string? category = Categories.SelectedIndex > 0 ? Categories.SelectedItem as string : null;
        filtered = catalog.Where(t => (!favorites || t.Favorite) &&
            (category == null || category == t.Photo.Category) && t.SearchText.Contains(query, StringComparison.Ordinal)).ToArray();
        if (!released) PhotoRows.ItemsSource = filtered.Chunk(Columns).ToArray();
        Categories.Tag = filtered.Length.ToString(CultureInfo.CurrentCulture);
        Prompt.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        Clear.Visibility = Query.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = filtered.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (filtered.Length > 0)
        {
            if (!released) PhotoRows.ScrollIntoView(PhotoRows.Items[0]);
            return;
        }

        bool noFavorites = favorites && !catalog.Any(t => t.Favorite);
        EmptyTitle.Text = noFavorites ? "В избранном пока пусто" : "Фоны не найдены";
        EmptyHint.Text = noFavorites ? "Нажмите на сердце в углу фотографии." : "Измените запрос или выберите другую категорию.";
    }

    static string Normalize(string value) => value.Trim().ToLowerInvariant().Replace('ё', 'е');

    void ClearQuery(object sender, RoutedEventArgs args)
    {
        Query.Clear();
        Query.Focus();
    }

    void Reset(object sender, RoutedEventArgs args)
    {
        resetting = true;
        Query.Clear();
        Categories.SelectedIndex = 0;
        Favorites.IsChecked = false;
        resetting = false;
        Filter();
        FocusSelection();
    }

    void GridResized(object sender, SizeChangedEventArgs args)
    {
        // Fit complete rows so the last captions clear the action bar. Keep
        // the 16:9 default where fitting a row would crop too much of a photo.
        double width = (args.NewSize.Width - 10) / Columns - 6;
        double height = Math.Max(56d, Math.Round(width * 9 / 16));
        double dpi = VisualTreeHelper.GetDpi(PhotoRows).DpiScaleY;
        double gap = Math.Round(7 * dpi);
        double space = (args.NewSize.Height - 4) * dpi + gap;
        double rows = Math.Max(1, Math.Round(space / (height * dpi + gap)));
        double fit = (Math.Floor(space / rows) - gap) / dpi;
        if (fit >= 56 && Math.Abs(fit - height) <= height * .14) height = fit;
        if ((double)Resources["PhotoHeight"] != height) Resources["PhotoHeight"] = height;
    }

    void GalleryKey(object sender, KeyEventArgs e)
    {
        if (Categories.IsDropDownOpen) return;
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Query.Focus();
            Query.SelectAll();
            e.Handled = true;
            return;
        }
        if (filtered.Length == 0) return;
        if (Query.IsKeyboardFocused && e.Key is Key.Enter or Key.Down)
        {
            FocusTile(0);
            if (e.Key == Key.Enter) Apply(filtered[0]);
            e.Handled = true;
            return;
        }
        if (e.OriginalSource is not Button { DataContext: PhotoTile current }) return;
        if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control)
        {
            ChangeFavorite(current);
            e.Handled = true;
            return;
        }
        int index = Array.IndexOf(filtered, current);
        int page = Columns * Math.Max(1, (int)(PhotoRows.ActualHeight / ((double)Resources["PhotoHeight"] + 7)));
        int target = e.Key switch
        {
            Key.Left => index - 1,
            Key.Right => index + 1,
            Key.Up => index - Columns,
            Key.Down => index + Columns,
            Key.Home => 0,
            Key.End => filtered.Length - 1,
            Key.PageUp => index - page,
            Key.PageDown => index + page,
            _ => index
        };
        if (target == index) return;
        e.Handled = true;
        target = Math.Clamp(target, 0, filtered.Length - 1);
        if (target == index) return;
        FocusTile(target);
        Apply(filtered[target]);
    }

    void FocusTile(int index)
    {
        if (released) return;
        int row = index / Columns;
        PhotoRows.ScrollIntoView(PhotoRows.Items[row]);
        PhotoRows.UpdateLayout();
        if (PhotoRows.ItemContainerGenerator.ContainerFromIndex(row) is ListBoxItem container)
            FindButton(container, filtered[index].Photo)?.Focus();
    }

    static Button? FindButton(DependencyObject parent, WallpaperInfo photo)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button { Tag: WallpaperInfo item } button && item.Id == photo.Id) return button;
            if (FindButton(child, photo) is { } nested) return nested;
        }
        return null;
    }

    sealed class PhotoTile(WallpaperInfo photo, bool favorite) : INotifyPropertyChanged
    {
        public WallpaperInfo Photo => photo;
        public ImageSource Cover => preview ?? photo.Thumbnail;
        ImageSource? preview;
        internal void SetPreview(ImageSource? value)
        {
            if (ReferenceEquals(value, preview)) return;
            preview = value;
            PropertyChanged?.Invoke(this, new(nameof(Cover)));
        }
        public string SearchText { get; } = Normalize($"{photo.Title} {photo.Category} IMG_{photo.Id}.JPG");
        public string Hint => $"{photo.Title} · {photo.Category}\nIMG_{photo.Id}";
        public string FavoriteHint => Favorite ? "Убрать из избранного (Ctrl+D)" : "Добавить в избранное (Ctrl+D)";
        public bool Favorite { get; private set; } = favorite;
        public bool Selected { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public void MarkSelected(bool state)
        {
            Selected = state;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }

        public void ToggleFavorite()
        {
            Favorite = !Favorite;
            PropertyChanged?.Invoke(this, new(nameof(Favorite)));
            PropertyChanged?.Invoke(this, new(nameof(FavoriteHint)));
        }
    }
}
