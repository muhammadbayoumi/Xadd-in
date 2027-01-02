using System;
using System.IO;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    [Collection(ActiveWindowTests.Name)]
    public sealed class WindowFilesTests
    {
        [Theory]
        [InlineData("Tower A", @"D:\Jobs\Tower A.xlsx", @"D:\Jobs", true)]
        [InlineData("Project 1", null, "", false)]
        public void Save_starts_at_the_project_and_checks_the_returned_file(string name, string path, string folder, bool exists)
        {
            var api = new FakeWindows();
            using var window = WebWindowTests.Create(api);
            var log = new RecordingLog();
            string file = exists ? typeof(WindowFilesTests).Assembly.Location : Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
            var files = new WindowFiles(window, log, (dialog, owner) =>
            {
                Assert.Same(window, owner);
                Assert.Equal(DpiAwareness.PerMonitorV2, api.Thread);
                Assert.True(Assert.IsType<SaveFileDialog>(dialog).OverwritePrompt);
                Assert.Equal(name + ".xlsx", dialog.FileName);
                Assert.Equal(folder, dialog.InitialDirectory);
                Assert.True(dialog.RestoreDirectory && dialog.AddExtension);
                Assert.Equal("xlsx", dialog.DefaultExt);
                Assert.Equal("Excel workbook (*.xlsx)|*.xlsx", dialog.Filter);
                dialog.FileName = file;
                return DialogResult.OK;
            });
            int calls = 0;
            files.AskWhere(name, path, (answer, over) =>
            {
                calls++;
                Assert.Equal(file, answer);
                Assert.Equal(exists, over);
            });
            Assert.Equal(1, calls);
            Assert.Empty(log.Errors);
        }

        [Theory]
        [InlineData("open")]
        [InlineData("cancel")]
        [InlineData("closed")]
        [InlineData("throw")]
        public void Open_belongs_to_the_window_and_answers_once(string outcome)
        {
            var api = new FakeWindows();
            using var window = WebWindowTests.Create(api);
            window.Open();
            var log = new RecordingLog();
            string file = typeof(WindowFilesTests).Assembly.Location;
            var files = new WindowFiles(window, log, (dialog, owner) =>
            {
                Assert.Same(window, owner);
                Assert.Equal(DpiAwareness.PerMonitorV2, api.Thread);
                Assert.True(Assert.IsType<OpenFileDialog>(dialog).CheckFileExists);
                Assert.True(dialog.RestoreDirectory);
                Assert.Equal("Excel workbook (*.xlsx)|*.xlsx", dialog.Filter);
                dialog.FileName = file;
                if (outcome == "throw") throw new IOException("Dialog failed");
                if (outcome == "closed") window.Close();
                return outcome == "cancel" ? DialogResult.Cancel : DialogResult.OK;
            });
            int calls = 0;
            files.AskWhatToOpen(answer =>
            {
                calls++;
                Assert.Equal(outcome == "open" ? file : null, answer);
            });
            Assert.Equal(1, calls);
            if (outcome == "throw") Assert.Contains("Dialog failed", Assert.Single(log.Errors));
            else Assert.Empty(log.Errors);
        }

        [Fact]
        public void Cancel_save_and_minimize()
        {
            using var window = WebWindowTests.Create(new FakeWindows());
            window.Open();
            var files = new WindowFiles(window, new RecordingLog(), (_, _) => DialogResult.Cancel);
            int calls = 0;
            files.AskWhere("Project 1", null, (path, over) => { calls++; Assert.Null(path); Assert.False(over); });
            Assert.Equal(1, calls);
            files.Minimize();
            Assert.Equal(FormWindowState.Minimized, window.WindowState);
        }
    }
}
