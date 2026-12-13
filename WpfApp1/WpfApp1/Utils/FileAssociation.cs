using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Core.Utils
{
    /// <summary>
    /// Registers HR-Viewer with Windows (per user, no admin rights needed) as a handler for the
    /// supported image and PDF types, so it shows up under "Open with" and in Default apps.
    /// Windows does not let an app make itself the default silently; the user picks it once
    /// ("Open with → HR-Viewer → Always") and from then on double-clicking opens it here.
    /// </summary>
    public static class FileAssociation
    {
        private const string ProgId = "HRViewer.File";
        private const string AppName = "HR-Viewer";
        private const string ClassesRoot = @"Software\Classes\";

        /// <summary>Writes (or refreshes) the registration for the running executable. Never throws.</summary>
        public static void Register()
        {
            try
            {
                var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exe))
                    return;

                var command = $"\"{exe}\" \"%1\"";
                var exeName = Path.GetFileName(exe);
                var extensions = SupportedFormats.ImageExtensions.Concat(SupportedFormats.DocumentExtensions).ToArray();

                // ProgID: how files opened by HR-Viewer are described and launched.
                using (var prog = Registry.CurrentUser.CreateSubKey(ClassesRoot + ProgId))
                {
                    prog.SetValue("", $"{AppName} file");
                    using (var icon = prog.CreateSubKey("DefaultIcon"))
                        icon.SetValue("", $"\"{exe}\",0");
                    using (var cmd = prog.CreateSubKey(@"shell\open\command"))
                        cmd.SetValue("", command);
                }

                // Application entry: the "Open with" list and its friendly name.
                using (var app = Registry.CurrentUser.CreateSubKey(ClassesRoot + @"Applications\" + exeName))
                {
                    app.SetValue("FriendlyAppName", AppName);
                    using (var cmd = app.CreateSubKey(@"shell\open\command"))
                        cmd.SetValue("", command);
                    using (var types = app.CreateSubKey("SupportedTypes"))
                        foreach (var ext in extensions)
                            types.SetValue(ext, "");
                }

                // Offer HR-Viewer for each extension without taking over the current default.
                foreach (var ext in extensions)
                {
                    using var openWith = Registry.CurrentUser.CreateSubKey(ClassesRoot + ext + @"\OpenWithProgids");
                    openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
                }

                // Tell Explorer the associations changed.
                SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
                // Registration is a convenience; the viewer works without it.
            }
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
    }
}
