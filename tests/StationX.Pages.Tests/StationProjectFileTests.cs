using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        [Fact]
        public async Task The_recovered_copy_saves_to_its_own_file_and_rebuilds_the_report()
        {
            Start();
            Add(1, "Straight", 80);
            string source = Path.Combine(_folder, "A.xlsx");
            string copy = Path.Combine(_folder, "B.xlsx");
            string recovery = Path.Combine(_folder, "Recovery");
            Assert.Equal(FileProblem.None, (await _projects.SaveAsAsync(_project, source, false)).Problem);
            var before = File.ReadAllBytes(source);
            Projects SessionWith(RecoveryFolder folder) => new Projects(new[] { _product }, new ProjectFiles(),
                this, this, this, () => DateTimeOffset.Now, TimeSpan.Zero, folder);

            using (var files = new RecoveryFolder(recovery, this))
            using (var first = SessionWith(files))
            {
                var open = (await first.OpenAsync(source)).Project;
                Assert.Equal(FileProblem.None, (await first.SaveAsAsync(open, copy, false)).Problem);
                Assert.Equal(copy, open.Path);
                var row = open.Edits.Current.Tables[T2].Rows.Single();
                var edit = new EditBatch("Extend the straight").Set(T2, new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(90));
                Assert.Equal(EditStatus.Written, open.Edits.Submit(edit).Status);
                Assert.True(open.HasUnsavedWork);
                await first.KeepUnsavedAsync();
            }
            using (var files = new RecoveryFolder(recovery, this))
            using (var second = SessionWith(files))
            {
                var back = Assert.Single(await second.BringBackAsync());
                Assert.NotNull(back.CameBackFrom);
                Assert.Equal(copy, back.Path);
                Assert.Equal(1090, ((StationProject)back.Work).Read.Alignment.EndStation);
                var saved = await second.SaveAsync(back);
                Assert.Equal(FileProblem.None, saved.Problem);
                Assert.Null(saved.ResultsReason);
                back.TakeIn();
                Assert.False(back.HasUnsavedWork);
                Assert.Equal(back.Edits.Current.Fingerprint, back.Results.InputFingerprint);
                await second.KeepUnsavedAsync();
                Assert.Empty(Directory.GetFiles(recovery, "*.copy", SearchOption.AllDirectories));
            }
            Directory.Delete(recovery);
            Assert.Equal(before, File.ReadAllBytes(source));
            var other = (await _projects.OpenAsync(copy)).Project;
            Assert.Equal(1090, ((StationProject)other.Work).Read.Alignment.EndStation);
            Assert.Equal(1080, Work.Read.Alignment.EndStation);
            Assert.Equal(2, _projects.All.Count);
        }
    }
}
