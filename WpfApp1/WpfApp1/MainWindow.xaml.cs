using Core.Interfaces;
using Core.Model;
using Core.Utils;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Core
{
    public partial class MainWindow : Window
    {
        private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private readonly ResourcePool _pool = new();
        private readonly ViewerControl _viewer;
        private readonly WebViewer _webViewer;
        private readonly Dictionary<IDisplayResource, Border> _thumbnails = new();

        // Serialises display updates so fast key-repeat cannot interleave async WebView2 navigation.
        private readonly SemaphoreSlim _displayGate = new(1, 1);

        public MainWindow()
        {
            InitializeComponent();
            ApplySystemTheme();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _webViewer = new WebViewer(PdfViewer);
            _webViewer.ExternalFileDropped += path => Dispatcher.InvokeAsync(() => OpenPathsAsync(new[] { path }));

            _viewer = new ViewerControl(
                _webViewer,
                new ImageViewer(ImageDisplay, ImageViewbox),
                new BookletViewer(BookletHost, BookletLeft, BookletRight));

            ImageViewbox.Visibility = Visibility.Collapsed;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Supports "Open with HR-Viewer" and dropping files onto the .exe.
            // Keep the "Open with" registration pointing at this exe (cheap, per-user).
            _ = Task.Run(Core.Utils.FileAssociation.Register);

            var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
            if (args.Length > 0)
                await OpenPathsAsync(args);
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        #region Theme Handling
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General)
                Dispatcher.Invoke(ApplySystemTheme);
        }

        private void ApplySystemTheme()
        {
            bool isLightTheme = true;
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryPath);
                if (key?.GetValue("AppsUseLightTheme") is int value)
                    isLightTheme = value == 1;
            }
            catch { }

            if (isLightTheme)
                ApplyLightTheme();
            else
                ApplyDarkTheme();
        }

        private void ApplyLightTheme()
        {
            Resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            Resources["TextColorBrush"] = new SolidColorBrush(Color.FromRgb(0, 0, 0));
            Resources["PanelBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(238, 238, 238));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(200, 200, 200));
        }

        private void ApplyDarkTheme()
        {
            Resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(18, 18, 18));
            Resources["TextColorBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            Resources["PanelBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(34, 34, 34));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(64, 64, 64));
        }
        #endregion

        #region Drag & drop (whole window)
        private void Window_DragOver(object sender, DragEventArgs e)
        {
            var isFileDrop = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = isFileDrop ? DragDropEffects.Copy : DragDropEffects.None;
            DropOverlay.Visibility = isFileDrop ? Visibility.Visible : Visibility.Collapsed;
            e.Handled = true;
        }

        private void Window_DragLeave(object sender, DragEventArgs e)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
        }

        private async void Window_Drop(object sender, DragEventArgs e)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;

            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
                await OpenPathsAsync(paths);
        }
        #endregion

        #region Opening
        private async void OpenFiles_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = SupportedFormats.DialogFilter
            };

            if (dialog.ShowDialog(this) == true)
                await OpenPathsAsync(dialog.FileNames);
        }

        private async void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog { Multiselect = true };

            if (dialog.ShowDialog(this) == true)
                await OpenPathsAsync(dialog.FolderNames);
        }

        private async Task OpenPathsAsync(IEnumerable<string> paths)
        {
            OpenResult result;
            try
            {
                result = _pool.Open(paths);
            }
            catch (Exception ex)
            {
                // ResourcePool is designed not to throw; this is a last line of defence.
                UpdateInfo($"Could not open: {ex.Message}");
                return;
            }

            RefreshThumbnails();

            if (result.FirstOpened is null)
            {
                UpdateInfo(_pool.HasResource ? "No supported images or PDFs found" : null,
                           emptyMessage: "No supported images or PDFs found");
                return;
            }

            var problems = result.SkippedCount + result.FailedCount;
            await ShowAsync(v => v.ShowAsync(_pool.Current),
                            problems > 0 ? $"Skipped {problems} unsupported item(s)" : null);
        }
        #endregion

        #region Thumbnails
        private void RefreshThumbnails()
        {
            foreach (var stale in _thumbnails.Keys.Except(_pool.Items).ToList())
            {
                _thumbnails[stale].MouseLeftButtonUp -= OnThumbnailClicked;
                _thumbnails.Remove(stale);
            }

            ThumbnailPanel.Children.Clear();
            foreach (var resource in _pool.Items)
            {
                if (!_thumbnails.TryGetValue(resource, out var border))
                {
                    border = CreateThumbnail(resource);
                    _thumbnails[resource] = border;
                }
                ThumbnailPanel.Children.Add(border);
            }

            HighlightSelectedThumbnail();
        }

        private Border CreateThumbnail(IDisplayResource resource)
        {
            // Use the preferred page, falling back to the next few if it is corrupt or undecodable (e.g. WebM).
            var candidates = resource.ThumbnailPath is null
                ? Enumerable.Empty<string>()
                : resource.Pages.SkipWhile(p => p != resource.ThumbnailPath).Concat(resource.Pages).Take(5);
            var bitmap = candidates.Select(p => ImageLoader.TryLoad(p, 100)).FirstOrDefault(b => b is not null);

            UIElement content = bitmap is not null
                ? new Image { Width = 50, Height = 50, Stretch = Stretch.UniformToFill, Source = bitmap }
                : new Grid
                {
                    Width = 50,
                    Height = 50,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = resource is PdfResource ? "PDF" : "?",
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = (Brush)FindResource("TextColorBrush")
                        }
                    }
                };

            var border = new Border
            {
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = resource.ThumbnailPath is null
                    ? $"{resource.DisplayName} ({resource.Pages.Count} page(s))"
                    : $"{resource.DisplayName} · opened at {Path.GetFileName(resource.ThumbnailPath)} ({resource.Pages.Count} page(s))",
                Tag = resource,
                Child = content
            };
            border.MouseLeftButtonUp += OnThumbnailClicked;
            return border;
        }

        private async void OnThumbnailClicked(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement { Tag: IDisplayResource resource } && _pool.Select(resource))
                await ShowAsync(v => v.ShowAsync(_pool.Current));
        }

        private void HighlightSelectedThumbnail()
        {
            var selectedBrush = (Brush)FindResource("AccentBrush");
            foreach (var (resource, border) in _thumbnails)
                border.BorderBrush = ReferenceEquals(resource, _pool.Current) ? selectedBrush : Brushes.Transparent;

            if (_pool.Current is { } current && _thumbnails.TryGetValue(current, out var selected))
                selected.BringIntoView();
        }
        #endregion

        #region Display
        private async Task ShowAsync(Func<ViewerControl, Task<bool>> action, string? message = null)
        {
            await _displayGate.WaitAsync();
            try
            {
                var ok = await action(_viewer);
                if (!ok && _viewer.FailedPages.Count > 0)
                {
                    var names = string.Join(", ", _viewer.FailedPages.Select(Path.GetFileName));
                    message = $"Could not display {names}";
                }
            }
            catch (Exception ex)
            {
                message = $"Display error: {ex.Message}";
            }
            finally
            {
                _displayGate.Release();
            }

            HighlightSelectedThumbnail();
            UpdateInfo(message);
        }

        private void UpdateInfo(string? message = null, string? emptyMessage = null)
        {
            var current = _pool.Current;
            EmptyHint.Visibility = current is null ? Visibility.Visible : Visibility.Collapsed;
            EmptyHint.Text = emptyMessage ?? "Drop images, folders or PDFs here\nor use 📄 / 📁 in the side panel";

            if (current is null)
            {
                InfoBar.Visibility = Visibility.Collapsed;
                Title = "HR-Viewer";
                return;
            }

            string info;
            if (current is PdfResource)
            {
                info = current.DisplayName;
            }
            else
            {
                var visible = current.Navigator.VisiblePages;
                var pages = visible.Count > 1 ? $"{visible[0] + 1}–{visible[^1] + 1}" : $"{current.Navigator.Position + 1}";
                info = $"{current.DisplayName}  ·  {pages} / {current.Pages.Count}";
            }

            InfoText.Text = message is null ? info : $"{info}\n{message}";
            InfoBar.Visibility = Visibility.Visible;
            Title = $"HR-Viewer - {current.DisplayName}";
        }

        private void Zoom()
        {
            if (ImageDisplay.Source == null)
                return;

            if (ImageDisplay.LayoutTransform is not ScaleTransform transform)
            {
                transform = new ScaleTransform(1.0, 1.0);
                ImageDisplay.LayoutTransform = transform;
            }

            transform.ScaleX *= 5;
            transform.ScaleY *= 5;
        }
        #endregion

        #region View switches
        private async void ViewSwitch_Changed(object sender, RoutedEventArgs e)
        {
            // Raised during InitializeComponent before _viewer exists.
            if (_viewer is null)
                return;

            _viewer.IsBooklet = BookletSwitch.IsChecked == true;
            _viewer.IsRightToLeft = RtlSwitch.IsChecked == true;

            if (_pool.HasResource)
                await ShowAsync(v => v.ShowAsync(_pool.Current));
        }
        #endregion

        #region Keyboard
        private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            var rtl = _viewer.IsRightToLeft;

            // Keys that work without anything open.
            switch (e.Key)
            {
                case Key.B:
                    BookletSwitch.IsChecked = BookletSwitch.IsChecked != true;
                    e.Handled = true;
                    return;
                case Key.R:
                    RtlSwitch.IsChecked = RtlSwitch.IsChecked != true;
                    e.Handled = true;
                    return;
            }

            if (!_pool.HasResource)
                return;

            var current = _pool.Current;
            Func<ViewerControl, Task<bool>>? action = e.Key switch
            {
                // In right-to-left mode the Left arrow moves forward, like turning a manga page.
                Key.Right when shift => v => v.StepAsync(current, rtl ? -1 : +1),
                Key.Left when shift => v => v.StepAsync(current, rtl ? +1 : -1),
                Key.Right => v => rtl ? v.PrevAsync(current) : v.NextAsync(current),
                Key.Left => v => rtl ? v.NextAsync(current) : v.PrevAsync(current),
                Key.Space or Key.PageDown => v => v.NextAsync(current),
                Key.PageUp => v => v.PrevAsync(current),
                Key.Home => v => v.FirstAsync(current),
                Key.End => v => v.LastAsync(current),
                _ => null
            };

            if (action is not null)
            {
                e.Handled = true;
                await ShowAsync(action);
                return;
            }

            switch (e.Key)
            {
                case Key.Down:
                    e.Handled = true;
                    _pool.Next();
                    await ShowAsync(v => v.ShowAsync(_pool.Current));
                    break;
                case Key.Up:
                    e.Handled = true;
                    _pool.Prev();
                    await ShowAsync(v => v.ShowAsync(_pool.Current));
                    break;
                case Key.Delete:
                    e.Handled = true;
                    _pool.RemoveCurrent();
                    RefreshThumbnails();
                    await ShowAsync(v => v.ShowAsync(_pool.Current));
                    break;
                case Key.RightCtrl:
                    Zoom();
                    break;
            }
        }
        #endregion
    }
}
