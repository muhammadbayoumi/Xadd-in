using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// DownloadEngine carries Office and DB dependencies, so no net8 project compiles it. These guards read
    /// its source (scrubbed of comments and literals) to hold the #721 wiring: a download is checked before
    /// it is kept, and a cached file is checked before it is served. DownloadedFileCheck's own rules are
    /// tested directly in UI.Tests.DownloadedFileCheckTests. These guards cannot see a check that runs but
    /// whose answer is ignored; each one asserts the answer's use, not only the call.
    /// </summary>
    public class DownloadEngineFileCheckGuardTests
    {
        private static string Dense() => SourceTextGuard.Dense(
            SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Engines", "DownloadEngine.cs"));

        [Fact]
        public void A_download_is_checked_and_a_refused_one_is_deleted_and_reported()
        {
            string body = SourceTextGuard.Body(Dense(),
                "privateasyncTask<string>StreamToDiskAsync(stringurl,stringdestPath,IStatusScopescope)");

            Assert.Contains("stringproblem=DownloadedFileCheck.ProblemOnDisk(partPath,destPath);", body);
            Assert.Contains("if(problem!=null){", body);
            int refused = body.IndexOf("if(problem!=null){", System.StringComparison.Ordinal);
            int moved = body.IndexOf("File.Move(partPath,destPath);", System.StringComparison.Ordinal);
            Assert.True(moved > refused, "The check must run before the .part file becomes the file.");
            string branch = body.Substring(refused, moved - refused);
            Assert.Contains("TryDelete(partPath);", branch);
            Assert.Contains("returnproblem;", branch);
        }

        [Fact]
        public void Both_cache_hits_require_a_usable_cached_file()
        {
            var hits = Regex.Matches(Dense(),
                @"if\(!forceRefresh&&File\.Exists\(cachedPath\)&&!IsCacheStale\(cachedPath,url\)&&CachedFileUsable\(sheetKey,cachedPath\)\)");
            Assert.Equal(2, hits.Count);
            Assert.DoesNotMatch(@"!IsCacheStale\(cachedPath,url\)\)", Dense());
        }

        [Fact]
        public void A_cached_file_is_usable_only_when_the_check_finds_no_problem()
        {
            string body = SourceTextGuard.Body(Dense(),
                "privateboolCachedFileUsable(stringsheetKey,stringcachedPath)");
            Assert.Contains("stringproblem=DownloadedFileCheck.ProblemOnDisk(cachedPath);", body);
            Assert.Contains("if(problem==null)returntrue;", body);
            Assert.EndsWith("returnfalse;}", body);
        }

        [Fact]
        public void Every_caller_takes_the_reason_and_none_negates_it()
        {
            string dense = Dense();
            Assert.Equal(4, Regex.Matches(dense, @"StreamToDiskAsync\(url,").Count);
            Assert.DoesNotMatch(@"!await StreamToDiskAsync|!awaitStreamToDiskAsync", dense);
            Assert.Contains("if(directError!=null)returnDownloadResult.Fail(", dense);
        }

        [Fact]
        public void The_open_path_reports_the_check_s_reason_to_the_user()
        {
            string dense = Dense();
            Assert.Contains("if(cachedError!=null)returnDownloadResult.Fail(sheetKey,cachedError);", dense);
            Assert.Contains("if(streamError!=null)returnDownloadResult.Fail(sheetKey,streamError);", dense);
        }
    }
}
