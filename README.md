# HR-Viewer

A lightweight Windows image and PDF viewer built with WPF (.NET 8), with a booklet (two-page) mode and right-to-left reading order for manga.

## Features

- Opens images (`.jpg .jpeg .jfif .png .bmp .tif .tiff .avif .webp .gif`), `.webm` video and PDFs
- Open single files or whole folders; drag and drop onto the window or the `.exe`
- Thumbnail side panel
- **Booklet view** – two pages side by side (toolbar icon: single page ↔ open book)
- **Right-to-left** reading order – first page on the right, Left arrow moves forward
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
| `Right Ctrl` | Zoom |
| `B` | Toggle booklet view |
| `R` | Toggle right-to-left |

## Requirements

- Windows 10/11 (x64)
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) – used for PDF, GIF, WebP and WebM; preinstalled on most Windows 10/11 machines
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
