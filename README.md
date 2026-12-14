# HR-Viewer

A lightweight Windows image and PDF viewer built with WPF (.NET 8), with a booklet (two-page) mode and right-to-left reading order for manga.

## Features

- Opens images (`.jpg .jpeg .jfif .png .bmp .tif .tiff .avif .webp .gif`), `.webm` video and PDFs
- Open single files or whole folders; drag and drop onto the window or the `.exe`
- Thumbnail side panel
- **Booklet view** – two pages side by side (toolbar icon: single page ↔ open book)
- **Right-to-left** reading order – first page on the right, Left arrow moves forward
- **Zoom** – mouse wheel zooms at the cursor, double-click zooms into a spot (double-click again to fit), drag to pan; works for images, PDF pages, booklet spreads and GIF/WebP/WebM
- **Sign** – the round pencil button (bottom left) lets you draw a signature on the current page, then **Save as** a signed copy. PDFs stay PDFs (ink is added as vectors, original text stays selectable); images are saved at full resolution
- Follows the Windows light/dark theme
- Registers itself under **Open with** for supported file types

## Keyboard shortcuts

| Key | Action |
| --- | --- |
| `→` / `←` | Next / previous page (reversed in right-to-left mode) |
| `Shift` + `→` / `←` | Step a single page (useful in booklet view) |
| `Space` / `PageDown` | Next page |
| `PageUp` | Previous page |
| `Home` / `End` | First / last page |
| `↓` / `↑` | Next / previous opened file or folder |
| `Delete` | Remove the current item from the list (does not delete the file) |
| `Ctrl+Delete` | Move the file on screen to the Recycle Bin (asks first) |
| Mouse wheel / double-click | Zoom at the cursor / zoom in–fit |
| Drag (right or middle drag while signing) | Pan when zoomed |
| `E` | Start signing the current page |
| `B` | Toggle booklet view |
| `L` | Toggle right-to-left |
| `R` | Reload the current folder from disk |

### While signing

The pen toolbox on the right sets colour and thickness, with undo and clear. Booklet view switches to single page while signing and comes back afterwards. Page navigation is paused until you save or cancel.

| Key | Action |
| --- | --- |
| `Ctrl+S` | Save as… |
| `Ctrl+Z` | Undo last stroke |
| `Esc` | Cancel (asks before discarding ink) |

## Requirements

- Windows 10 version 2004 or later / Windows 11 (x64)
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) – used for GIF, WebP and WebM; preinstalled on most Windows 10/11 machines. PDFs are rendered by Windows itself
- .NET 8 SDK to build from source (the installer bundles the runtime)

## Build and run

```powershell
dotnet build WpfApp1/HRLiteViewer.sln
dotnet run --project WpfApp1/WpfApp1/Core.csproj
dotnet test WpfApp1/HRLiteViewer.sln
```

## Installer

The installer is built with [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```powershell
winget install JRSoftware.InnoSetup
./installer/build-installer.ps1
```

This publishes a self-contained build to `publish/` and writes `installer/output/HR-Viewer-Setup-<version>.exe`.
The installer installs per user (no admin prompt), adds Start menu / optional desktop shortcuts, and registers the supported file types under **Open with**; uninstalling removes them.

### Opening images by double-click

Windows doesn't allow apps to make themselves the default viewer. After installing, right-click an image → **Open with → Choose another app → HR-Viewer**, tick **Always**. Repeat per file type, or set it in **Settings → Default apps**.

When adding a format to `Utils/SupportedFormats.cs`, also add it to the `#emit Ext(...)` list in `installer/HRViewer.iss`.

## Third-party libraries

- [PDFsharp](https://github.com/empira/PDFsharp) 6.2.3 (MIT), used to write signed PDFs. Versions 6.3 and later are AGPL-3.0, so don't upgrade it without checking the license.
- [AnimatedImage.Wpf](https://github.com/whistyun/AnimatedImage.Wpf), [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2), Microsoft-WindowsAPICodePack-Shell
