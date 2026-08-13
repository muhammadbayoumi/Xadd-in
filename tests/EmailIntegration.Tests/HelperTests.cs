using System;
using System.IO;
using System.Text;
using System.Threading;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Infrastructure;
using Xunit;

namespace EmailIntegration.Tests
{
    public class HelperTests
    {
        [Fact]
        public void FileCopyHelper_CopiesFileContent()
        {
            string source = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
            string dest = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllText(source, "hello identity");
                var logger = new FakeLogger();

                bool ok = FileCopyHelper.Clone(source, dest, logger, "HelperTests");

                Assert.True(ok);
                Assert.True(File.Exists(dest));
                Assert.Equal("hello identity", File.ReadAllText(dest));
            }
            finally
            {
                try { File.Delete(source); } catch { }
                try { File.Delete(dest); } catch { }
            }
        }

        [Fact]
        public void BinaryStringExtractor_ExtractsReadableStringsFromBinary()
        {
            string text = "contact@example.com";
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            byte[] uni = Encoding.Unicode.GetBytes(text);
            byte[] mixed = new byte[utf8.Length + uni.Length + 8];
            Buffer.BlockCopy(utf8, 0, mixed, 0, utf8.Length);
            Buffer.BlockCopy(uni, 0, mixed, utf8.Length + 4, uni.Length);

            string extracted = BinaryStringExtractor.FromBytes(mixed);

            Assert.Contains("contact@example.com", extracted);
        }

        [Fact]
        public void StaTaskScheduler_RunsOnStaThread()
        {
            ApartmentState state = ApartmentState.Unknown;
            StaTaskScheduler.RunSta(() => state = Thread.CurrentThread.GetApartmentState());

            Assert.Equal(ApartmentState.STA, state);
        }

        [Fact]
        public void StaTaskScheduler_RunSta_Timeout_ReturnsWithoutWaitingForever()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            StaTaskScheduler.RunSta(() => Thread.Sleep(10000), timeoutMs: 100);
            sw.Stop();

            Assert.True(sw.ElapsedMilliseconds < 1000, "Expected STA scheduler to return after timeout.");
        }
    }
}
