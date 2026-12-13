using Core.Enums;
using Core.Interfaces;
using Core.Model;
using Core.Utils;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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

        private readonly ZoomController _zoom;

        // Sign (edit) mode
        private bool _isEditing;
        private string? _editPage;
        private bool _restoreBookletAfterEdit;
        private bool _suppressViewSwitch;

        // Edit tools: what Undo removes next (strokes and text boxes, newest last).
        private readonly List<object> _editHistory = new();
        private double _penWidth = 3;
        private double _textSize = 18;
        private bool _suppressSlider;

        // Moving a text box by dragging it (click without moving = edit its text).
        private TextBox? _dragText;
        private Point _dragStart, _dragOrigin;
        private bool _dragMoved;

        private bool IsTextTool => _toolbox?.TextToolButton.IsChecked == true;

        // Pen / text toolbox. Built on first edit so the app starts without it.
        private EditToolbox? _toolbox;

        private EditToolbox Toolbox => _toolbox ??= CreateToolbox();

        private EditToolbox CreateToolbox()
        {
            var toolbox = new EditToolbox { Visibility = Visibility.Collapsed };
            toolbox.PenToolButton.Checked += EditTool_Checked;
            toolbox.TextToolButton.Checked += EditTool_Checked;
            foreach (var swatch in toolbox.Swatches)
                swatch.Checked += PenColor_Checked;
            toolbox.PenWidthSlider.ValueChanged += PenWidthSlider_ValueChanged;
            toolbox.UndoStrokeButton.Click += UndoStroke_Click;
            toolbox.ClearStrokesButton.Click += ClearStrokes_Click;
            ViewerArea.Children.Insert(ViewerArea.Children.IndexOf(ToolboxSlot), toolbox);
            return toolbox;
        }

        // Ink layer for edit mode. Built on first use so the app starts without it.
        private InkCanvas? _signCanvas;

        private InkCanvas SignCanvas => _signCanvas ??= CreateSignCanvas();

        private InkCanvas CreateSignCanvas()
        {
            var canvas = new InkCanvas
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed,
                Cursor = Cursors.Pen,
                EditingMode = InkCanvasEditingMode.Ink,
                DefaultDrawingAttributes = new System.Windows.Ink.DrawingAttributes
                {
                    Color = Toolbox.SelectedBrush.Color,
                    FitToCurve = true,
                    IgnorePressure = true,
                    StylusTip = System.Windows.Ink.StylusTip.Ellipse
                }
            };
            canvas.PreviewMouseLeftButtonDown += SignCanvas_PreviewMouseLeftButtonDown;
            canvas.PreviewStylusDown += (_, _) => ApplyPenWidth();
            canvas.StrokeCollected += (_, e) =>
            {
                _editHistory.Add(e.Stroke);
                UpdateToolboxState();
            };
            PageLayer.Children.Add(canvas);
            return canvas;
        }


        public MainWindow()
        {
            InitializeComponent();
            ApplySystemTheme();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _webViewer = new WebViewer(CreateWebView);
            _webViewer.ExternalFileDropped += path => Dispatcher.InvokeAsync(() => OpenPathsAsync(new[] { path }));

            _viewer = new ViewerControl(
                _webViewer,
                new ImageViewer(ImageDisplay, ImageViewbox),
                new BookletViewer(BookletHost, BookletLeft, BookletRight));

            ImageViewbox.Visibility = Visibility.Collapsed;

            _zoom = new ZoomController(ViewerArea, ZoomSurface);
        }

        /// <summary>Creates the WebView2 on first use, in the viewer area where the XAML reserves its slot.</summary>
        private Microsoft.Web.WebView2.Wpf.WebView2 CreateWebView()
        {
            var view = new Microsoft.Web.WebView2.Wpf.WebView2
            {
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            ViewerArea.Children.Insert(ViewerArea.Children.IndexOf(WebViewSlot), view);
            return view;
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
            if (BlockedByEditing())
                return;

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

            if (bitmap is null && resource is PdfResource pdf)
                _ = LoadPdfThumbnailAsync(pdf, border);

            return border;
        }

        private static async Task LoadPdfThumbnailAsync(PdfResource pdf, Border border)
        {
            var bitmap = await PdfRenderer.RenderAsync(pdf.SourcePath, 0, scale: 0.4);
            if (bitmap is not null)
                border.Child = new Image { Width = 50, Height = 50, Stretch = Stretch.UniformToFill, Source = bitmap };
        }

        private async void OnThumbnailClicked(object sender, MouseButtonEventArgs e)
        {
            if (BlockedByEditing())
                return;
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
                    var names = string.Join(", ", _viewer.FailedPages.Select(PdfPageRef.DisplayName));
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

            _zoom.Reset();
            _zoom.IsEnabled = _viewer.Current is ViewEnum.Image or ViewEnum.Booklet;
            UpdateEditButtons();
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

            var visible = current.Navigator.VisiblePages;
            var pages = visible.Count > 1 ? $"{visible[0] + 1}–{visible[^1] + 1}" : $"{current.Navigator.Position + 1}";
            var info = $"{current.DisplayName}  ·  {pages} / {current.Pages.Count}";

            InfoText.Text = message is null ? info : $"{info}\n{message}";
            InfoBar.Visibility = Visibility.Visible;
            Title = $"HR-Viewer - {current.DisplayName}";
        }

        #endregion

        #region View switches
        private async void ViewSwitch_Changed(object sender, RoutedEventArgs e)
        {
            // Raised during InitializeComponent before _viewer exists.
            if (_viewer is null || _suppressViewSwitch)
                return;

            _viewer.IsBooklet = BookletSwitch.IsChecked == true;
            _viewer.IsRightToLeft = RtlSwitch.IsChecked == true;

            if (_pool.HasResource)
                await ShowAsync(v => v.ShowAsync(_pool.Current));
        }
        #endregion

        #region Sign (edit) mode
        private bool BlockedByEditing()
        {
            if (!_isEditing)
                return false;
            UpdateInfo("Save or cancel the signature first");
            return true;
        }

        /// <summary>The pencil is offered for still pages shown in the WPF view (not for WebView2 media).</summary>
        private void UpdateEditButtons()
        {
            var page = _pool.Current?.VisiblePages.FirstOrDefault();
            var signable = page is not null
                && _viewer.Current is ViewEnum.Image or ViewEnum.Booklet
                && !SupportedFormats.RequiresWebView(page)
                && !SupportedFormats.IsGif(page); // animated: only one frame could be saved

            EditButtons.Visibility = _isEditing || signable ? Visibility.Visible : Visibility.Collapsed;
            PencilButton.Visibility = _isEditing ? Visibility.Collapsed : Visibility.Visible;
            SaveAsButton.Visibility = CancelEditButton.Visibility = _isEditing ? Visibility.Visible : Visibility.Collapsed;
            if (_isEditing)
                Toolbox.Visibility = Visibility.Visible;
            else if (_toolbox is not null)
                _toolbox.Visibility = Visibility.Collapsed;
        }

        private async void PencilButton_Click(object sender, RoutedEventArgs e) => await EnterEditModeAsync();

        private async Task EnterEditModeAsync()
        {
            if (_isEditing || _pool.Current is null)
                return;

            // Signing works on one page at a time.
            if (BookletSwitch.IsChecked == true)
            {
                _restoreBookletAfterEdit = true;
                SetBookletSwitch(false);
                await ShowAsync(v => v.ShowAsync(_pool.Current));
            }

            if (_viewer.Current != ViewEnum.Image || ImageDisplay.Source is not BitmapSource)
            {
                RestoreBookletIfNeeded();
                UpdateInfo("This page can't be signed");
                return;
            }

            _isEditing = true;
            _editPage = _pool.Current.VisiblePages[0];
            _zoom.LeftButtonGestures = false;
            ClearEdits();
            SignCanvas.Visibility = Visibility.Visible;
            SidePanel.IsEnabled = false;
            ApplyTool();
            UpdateToolboxState();
            UpdateEditButtons();
            UpdateInfo("Editing: pen or text box · scroll to zoom, right-drag to pan");
        }

        private void ExitEditMode(string? message = null)
        {
            EndTextEditing();
            _isEditing = false;
            _editPage = null;
            _zoom.LeftButtonGestures = true;
            ClearEdits();
            SignCanvas.Visibility = Visibility.Collapsed;
            SidePanel.IsEnabled = true;
            UpdateEditButtons();
            UpdateInfo(message);
            RestoreBookletIfNeeded();
        }

        private void RestoreBookletIfNeeded()
        {
            if (!_restoreBookletAfterEdit)
                return;
            _restoreBookletAfterEdit = false;
            BookletSwitch.IsChecked = true; // re-shows the spread via ViewSwitch_Changed
        }

        private void SetBookletSwitch(bool on)
        {
            _suppressViewSwitch = true;
            BookletSwitch.IsChecked = on;
            _suppressViewSwitch = false;
            _viewer.IsBooklet = on;
        }

        private void CancelEditButton_Click(object sender, RoutedEventArgs e) => CancelEdit();

        private void CancelEdit()
        {
            if (HasEdits() &&
                MessageBox.Show(this, "Discard your changes to this page?", "HR-Viewer",
                                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
                return;

            ExitEditMode();
        }

        private void SaveAsButton_Click(object sender, RoutedEventArgs e) => SaveSignedCopy();

        private void SaveSignedCopy()
        {
            if (_editPage is null || ImageDisplay.Source is not BitmapSource source)
                return;

            EndTextEditing();
            if (!HasEdits())
            {
                UpdateInfo("Nothing added yet");
                return;
            }

            var isPdf = PdfPageRef.TryParse(_editPage, out var pdfPath, out var pageIndex);
            var original = isPdf ? pdfPath : _editPage;
            var ext = Path.GetExtension(original).ToLowerInvariant();
            // WPF can't write WebP/AVIF/GIF; offer PNG for those.
            var saveExt = isPdf ? ".pdf" : ext is ".jpg" or ".jpeg" or ".jfif" or ".png" or ".bmp" or ".tif" or ".tiff" ? ext : ".png";

            var dialog = new SaveFileDialog
            {
                Title = "Save signed copy",
                InitialDirectory = Path.GetDirectoryName(original),
                FileName = Path.GetFileNameWithoutExtension(original) + "-signed" + saveExt,
                DefaultExt = saveExt,
                Filter = isPdf
                    ? "PDF document|*.pdf"
                    : "PNG image|*.png|JPEG image|*.jpg;*.jpeg|Bitmap|*.bmp|TIFF image|*.tif;*.tiff",
                FilterIndex = isPdf ? 1 : saveExt switch { ".jpg" or ".jpeg" or ".jfif" => 2, ".bmp" => 3, ".tif" or ".tiff" => 4, _ => 1 },
                OverwritePrompt = true,
                AddExtension = true
            };

            if (dialog.ShowDialog(this) != true)
                return;

            var displaySize = new Size(ImageDisplay.ActualWidth, ImageDisplay.ActualHeight);
            var texts = CollectTexts();
            try
            {
                if (isPdf)
                    SignatureExporter.SavePdf(pdfPath, pageIndex, displaySize, SignCanvas.Strokes, texts, dialog.FileName);
                else
                    SignatureExporter.SaveImage(source, displaySize, SignCanvas.Strokes, texts, dialog.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not save the signed copy:\n{ex.Message}", "HR-Viewer",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            ExitEditMode($"Saved {Path.GetFileName(dialog.FileName)}");
        }

        private void HandleEditKey(KeyEventArgs e)
        {
            var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

            // Typing in a text box: let it have the keys, except to finish or save.
            if (Keyboard.FocusedElement is TextBox box && SignCanvas.Children.Contains(box))
            {
                if (e.Key == Key.Escape)
                {
                    EndTextEditing();
                    e.Handled = true;
                }
                else if (e.Key == Key.S && ctrl)
                {
                    SaveSignedCopy();
                    e.Handled = true;
                }
                return;
            }

            switch (e.Key)
            {
                case Key.Escape:
                    CancelEdit();
                    break;
                case Key.S when ctrl:
                    SaveSignedCopy();
                    break;
                case Key.Z when ctrl:
                    Undo();
                    break;
                case Key.P:
                    Toolbox.PenToolButton.IsChecked = true;
                    break;
                case Key.T:
                    Toolbox.TextToolButton.IsChecked = true;
                    break;
            }
            // Navigation and view keys are disabled while editing.
            e.Handled = true;
        }

        // ---- Edits (strokes + text boxes) ----

        private bool HasEdits() =>
            SignCanvas.Strokes.Count > 0 || TextBoxes().Any(t => !string.IsNullOrWhiteSpace(t.Text));

        private IEnumerable<TextBox> TextBoxes() => SignCanvas.Children.OfType<TextBox>();

        private void ClearEdits()
        {
            SignCanvas.Strokes.Clear();
            SignCanvas.Children.Clear();
            _editHistory.Clear();
            UpdateToolboxState();
        }

        private void UndoStroke_Click(object sender, RoutedEventArgs e) => Undo();

        private void Undo()
        {
            EndTextEditing();
            if (_editHistory.Count == 0)
                return;

            var last = _editHistory[^1];
            _editHistory.RemoveAt(_editHistory.Count - 1);
            if (last is System.Windows.Ink.Stroke stroke)
                SignCanvas.Strokes.Remove(stroke);
            else if (last is TextBox box)
                SignCanvas.Children.Remove(box);
            UpdateToolboxState();
        }

        private void ClearStrokes_Click(object sender, RoutedEventArgs e)
        {
            EndTextEditing();
            ClearEdits();
        }

        private void UpdateToolboxState()
        {
            var any = HasEdits();
            Toolbox.UndoStrokeButton.IsEnabled = Toolbox.ClearStrokesButton.IsEnabled = _editHistory.Count > 0;
            SaveAsButton.IsEnabled = any;
        }

        /// <summary>Text box positions for export: the top-left of the first line, in page display units.</summary>
        private List<TextAnnotation> CollectTexts()
        {
            var result = new List<TextAnnotation>();
            foreach (var box in TextBoxes())
            {
                if (string.IsNullOrWhiteSpace(box.Text))
                    continue;

                var first = box.GetRectFromCharacterIndex(0);
                var inset = first.IsEmpty ? new Vector(0, 0) : new Vector(first.X, first.Y);
                var origin = new Point(InkCanvas.GetLeft(box), InkCanvas.GetTop(box)) + inset;
                var color = (box.Foreground as SolidColorBrush)?.Color ?? Colors.Black;
                result.Add(new TextAnnotation(box.Text, origin, box.FontSize, color, box.FontFamily.Source));
            }
            return result;
        }

        // ---- Tools ----

        private void EditTool_Checked(object sender, RoutedEventArgs e)
        {
            if (_signCanvas is null)
                return; // not editing yet; ApplyTool runs on entry
            ApplyTool();
        }

        private void ApplyTool()
        {
            var text = IsTextTool;
            if (!text)
                EndTextEditing();

            SignCanvas.EditingMode = text ? InkCanvasEditingMode.None : InkCanvasEditingMode.Ink;
            SignCanvas.Cursor = text ? Cursors.IBeam : Cursors.Pen;
            foreach (var box in TextBoxes())
                box.IsHitTestVisible = text;

            Toolbox.PenPreview.Visibility = text ? Visibility.Collapsed : Visibility.Visible;
            Toolbox.TextPreview.Visibility = text ? Visibility.Visible : Visibility.Collapsed;

            _suppressSlider = true;
            Toolbox.PenWidthSlider.Minimum = text ? 8 : 1;
            Toolbox.PenWidthSlider.Maximum = text ? 48 : 12;
            Toolbox.PenWidthSlider.TickFrequency = text ? 1 : 0.5;
            Toolbox.PenWidthSlider.Value = text ? _textSize : _penWidth;
            _suppressSlider = false;

            Toolbox.PenPreview.Width = Toolbox.PenPreview.Height = _penWidth;
            Toolbox.TextPreview.FontSize = _textSize;
            ApplyPenWidth();
        }

        private void PenColor_Checked(object sender, RoutedEventArgs e)
        {
            // The canvas may not exist yet; it picks up the selected colour when it is created.
            if (sender is not RadioButton { Background: SolidColorBrush brush })
                return;

            Toolbox.PenPreview.Fill = brush;
            if (_signCanvas is null)
                return; // the canvas picks the selected colour up when it is created
            _signCanvas.DefaultDrawingAttributes.Color = brush.Color;
            Toolbox.TextPreview.Foreground = brush;
            if (FocusedTextBox() is { } box)
                box.Foreground = box.CaretBrush = brush;
        }

        private void PenWidthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressSlider || _signCanvas is null)
                return;

            if (IsTextTool)
            {
                _textSize = e.NewValue;
                Toolbox.TextPreview.FontSize = e.NewValue;
                if (FocusedTextBox() is { } box && CanvasScale() is > 0 and var scale)
                    box.FontSize = _textSize / scale;
            }
            else
            {
                _penWidth = e.NewValue;
                Toolbox.PenPreview.Width = Toolbox.PenPreview.Height = e.NewValue;
                ApplyPenWidth();
            }
        }

        /// <summary>
        /// How many screen pixels one page unit currently takes (Viewbox fit × zoom). Tool sizes are in
        /// screen pixels, so they're divided by this to look the same at any zoom.
        /// </summary>
        private double CanvasScale()
        {
            if (_signCanvas is null || !_signCanvas.IsVisible)
                return 0;
            var t = SignCanvas.TransformToAncestor(ViewerArea);
            var scale = (t.Transform(new Point(1, 0)) - t.Transform(new Point(0, 0))).Length;
            return scale > 0 && !double.IsNaN(scale) ? scale : 0;
        }

        private void ApplyPenWidth()
        {
            var scale = CanvasScale();
            if (scale <= 0)
                return;

            var width = _penWidth / scale;
            SignCanvas.DefaultDrawingAttributes.Width = width;
            SignCanvas.DefaultDrawingAttributes.Height = width;
        }

        // ---- Text boxes ----

        private void SignCanvas_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!IsTextTool)
            {
                ApplyPenWidth();
                return;
            }

            // Clicks on an existing box are handled by the box (edit or drag).
            if (FindTextBox(e.OriginalSource as DependencyObject) is not null)
                return;

            EndTextEditing();
            AddTextBox(e.GetPosition(SignCanvas));
            e.Handled = true;
        }

        private void AddTextBox(Point at)
        {
            var scale = CanvasScale();
            if (scale <= 0)
                return;

            var brush = new SolidColorBrush(SignCanvas.DefaultDrawingAttributes.Color);
            var box = new TextBox
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = _textSize / scale,
                Foreground = brush,
                CaretBrush = brush,
                Background = Brushes.Transparent,
                BorderBrush = (Brush)FindResource("AccentBrush"),
                BorderThickness = new Thickness(1 / scale),
                Padding = new Thickness(0),
                MinWidth = 24 / scale,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                Cursor = Cursors.IBeam
            };
            InkCanvas.SetLeft(box, at.X);
            InkCanvas.SetTop(box, at.Y);

            box.GotKeyboardFocus += (_, _) => box.BorderBrush = (Brush)FindResource("AccentBrush");
            box.LostKeyboardFocus += (_, _) => OnTextBoxLostFocus(box);
            box.TextChanged += (_, _) => UpdateToolboxState();
            box.PreviewMouseLeftButtonDown += TextBox_PreviewMouseLeftButtonDown;
            box.PreviewMouseMove += TextBox_PreviewMouseMove;
            box.PreviewMouseLeftButtonUp += TextBox_PreviewMouseLeftButtonUp;

            SignCanvas.Children.Add(box);
            _editHistory.Add(box);
            Dispatcher.BeginInvoke(() => box.Focus(), System.Windows.Threading.DispatcherPriority.Input);
            UpdateToolboxState();
        }

        private void OnTextBoxLostFocus(TextBox box)
        {
            if (string.IsNullOrWhiteSpace(box.Text))
            {
                SignCanvas.Children.Remove(box);
                _editHistory.Remove(box);
            }
            else
            {
                box.BorderBrush = Brushes.Transparent;
            }
            UpdateToolboxState();
        }

        /// <summary>Leaves the text box being typed in (empty ones disappear).</summary>
        private void EndTextEditing()
        {
            if (FocusedTextBox() is not null)
                Focus(); // the window takes keyboard focus, so shortcuts keep working
        }

        private TextBox? FocusedTextBox() =>
            _signCanvas is not null && Keyboard.FocusedElement is TextBox box && _signCanvas.Children.Contains(box) ? box : null;

        private TextBox? FindTextBox(DependencyObject? from)
        {
            for (var node = from; node is not null; node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
            {
                if (node is TextBox box && SignCanvas.Children.Contains(box))
                    return box;
                if (ReferenceEquals(node, SignCanvas))
                    return null;
            }
            return null;
        }

        private void TextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var box = (TextBox)sender;
            if (box.IsKeyboardFocusWithin)
                return; // normal caret placement / selection

            // Not being edited: start a possible drag; a plain click edits it on mouse up.
            _dragText = box;
            _dragStart = e.GetPosition(SignCanvas);
            _dragOrigin = new Point(InkCanvas.GetLeft(box), InkCanvas.GetTop(box));
            _dragMoved = false;
            box.CaptureMouse();
            e.Handled = true;
        }

        private void TextBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragText != sender)
                return;

            var delta = e.GetPosition(SignCanvas) - _dragStart;
            if (!_dragMoved && delta.Length * CanvasScale() < 3)
                return;

            _dragMoved = true;
            _dragText.Cursor = Cursors.SizeAll;
            InkCanvas.SetLeft(_dragText, _dragOrigin.X + delta.X);
            InkCanvas.SetTop(_dragText, _dragOrigin.Y + delta.Y);
            e.Handled = true;
        }

        private void TextBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragText != sender)
                return;

            var box = _dragText;
            _dragText = null;
            box.ReleaseMouseCapture();
            box.Cursor = Cursors.IBeam;
            if (!_dragMoved)
            {
                box.Focus();
                box.CaretIndex = box.Text.Length;
            }
            e.Handled = true;
        }
        #endregion

        #region Keyboard
        private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_isEditing)
            {
                HandleEditKey(e);
                return;
            }

            var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            var rtl = _viewer.IsRightToLeft;

            // Keys that work without anything open.
            switch (e.Key)
            {
                case Key.B:
                    BookletSwitch.IsChecked = BookletSwitch.IsChecked != true;
                    e.Handled = true;
                    return;
                case Key.L:
                    RtlSwitch.IsChecked = RtlSwitch.IsChecked != true;
                    e.Handled = true;
                    return;
                case Key.R:
                    e.Handled = true;
                    await ReloadCurrentAsync();
                    return;
                case Key.E when PencilButton.IsVisible:
                    e.Handled = true;
                    await EnterEditModeAsync();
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
                case Key.Delete when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                    e.Handled = true;
                    await DeleteCurrentFileAsync();
                    break;
                case Key.Delete:
                    e.Handled = true;
                    _pool.RemoveCurrent();
                    RefreshThumbnails();
                    await ShowAsync(v => v.ShowAsync(_pool.Current));
                    break;
            }
        }
        #endregion

        #region Reload
        /// <summary>Rescans the selected folder (or PDF) from disk, staying on the same file when it still exists.</summary>
        private async Task ReloadCurrentAsync()
        {
            if (_pool.Current is not { } current)
                return;

            IDisplayResource? fresh;
            try
            {
                if (current is PdfResource)
                {
                    PdfRenderer.Forget(current.SourcePath);
                    fresh = new PdfResource(current.SourcePath);
                    fresh.Navigator.GoTo(current.Navigator.Position);
                }
                else
                {
                    var position = current.Navigator.Position;
                    var start = current.Pages.Count > 0 ? current.Pages[position] : null;
                    fresh = new ImageResource(current.SourcePath, start);
                    if (start is not null && !fresh.TryGoTo(start))
                        fresh.Navigator.GoTo(position);
                }
            }
            catch (Exception)
            {
                fresh = null; // Folder or PDF is gone or unreadable.
            }

            if (fresh is null || fresh.Pages.Count == 0)
            {
                _pool.RemoveCurrent();
                RefreshThumbnails();
                await ShowAsync(v => v.ShowAsync(_pool.Current), "The folder no longer has any supported files");
                return;
            }

            _pool.ReplaceCurrent(fresh);
            RefreshThumbnails();
            await ShowAsync(v => v.ShowAsync(fresh));
        }
        #endregion

        #region Delete file
        /// <summary>
        /// Sends the file on screen to the Recycle Bin after confirming: the PDF itself, or the first
        /// visible image of a folder. The folder entry is rescanned so the next image takes its place.
        /// </summary>
        private async Task DeleteCurrentFileAsync()
        {
            if (_pool.Current is not { } current)
                return;

            var file = current is PdfResource
                ? current.SourcePath
                : current.Pages[current.Navigator.Position];

            if (MessageBox.Show(this, $"Move \"{System.IO.Path.GetFileName(file)}\" to the Recycle Bin?",
                    "HR-Viewer", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            // Let go of anything that might hold the file open before deleting it.
            _viewer.Clear();
            if (current is PdfResource)
                PdfRenderer.Forget(file);

            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
                                           or OperationCanceledException)
            {
                if (ex is not OperationCanceledException)
                    MessageBox.Show(this, $"Could not delete the file:\n{ex.Message}", "HR-Viewer",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                await ShowAsync(v => v.ShowAsync(current));
                return;
            }

            var position = current.Navigator.Position;
            var remaining = current.Pages.Where(p => !Core.Utils.PathHelper.PathsEqual(p, file)).ToList();
            if (current is PdfResource || remaining.Count == 0)
                _pool.RemoveCurrent();
            else
                _pool.ReplaceCurrent(new ImageResource(current.SourcePath,
                    remaining[Math.Min(position, remaining.Count - 1)]));

            RefreshThumbnails();
            await ShowAsync(v => v.ShowAsync(_pool.Current));
        }
        #endregion
    }
}
