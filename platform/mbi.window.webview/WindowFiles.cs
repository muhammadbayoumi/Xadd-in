using System;
using System.IO;
using System.Windows.Forms;
using mbi.platform.modules;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>The web window's own workbook dialogs and minimize command.</summary>
    internal sealed class WindowFiles : IWindowHost
    {
        private readonly WebWindow _window;
        private readonly IModuleLog _log;
        private readonly Func<FileDialog, IWin32Window, DialogResult> _show;

        internal WindowFiles(WebWindow window, IModuleLog log, Func<FileDialog, IWin32Window, DialogResult> show = null)
        {
            _window = window;
            _log = log;
            _show = show ?? ((dialog, owner) => dialog.ShowDialog(owner));
        }

        /// <inheritdoc/>
        public void AskWhere(string name, string path, Action<string, bool> chosen)
        {
            string file = Ask(() => new SaveFileDialog
            {
                FileName = name + ".xlsx",
                InitialDirectory = path == null ? "" : Path.GetDirectoryName(path),
                OverwritePrompt = true
            });
            chosen(file, File.Exists(file));
        }

        /// <inheritdoc/>
        public void AskWhatToOpen(Action<string> chosen) => chosen(Ask(() => new OpenFileDialog { CheckFileExists = true }));

        /// <inheritdoc/>
        public void Minimize() => _window.WindowState = FormWindowState.Minimized;

        /// <inheritdoc/>
        public void ComeInSight() => _window.ComeInSight();

        private string Ask(Func<FileDialog> make)
        {
            if (_window.IsDisposed) return null;
            string file = null;
            ModuleGuard.Run(_log, "Choosing a workbook", () =>
            {
                using (_window.Block())
                using (FileDialog dialog = make())
                {
                    dialog.Filter = "Excel workbook (*.xlsx)|*.xlsx";
                    dialog.DefaultExt = "xlsx";
                    dialog.AddExtension = true;
                    dialog.RestoreDirectory = true;
                    if (_show(dialog, _window) == DialogResult.OK) file = dialog.FileName;
                }
            });
            return _window.IsDisposed ? null : file;
        }
    }
}
