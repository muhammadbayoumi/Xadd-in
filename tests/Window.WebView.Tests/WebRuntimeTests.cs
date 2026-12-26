using System;
using System.IO;
using mbi.window.webview;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace Window.WebView.Tests
{
    public class WebRuntimeTests
    {
        [Fact]
        public void A_missing_runtime_is_said_with_Microsofts_address()
        {
            Assert.Equal("This window needs Microsoft Edge WebView2 Runtime, and it is not on this computer. Install it from Microsoft, then open the window again:\n"
                + "https://developer.microsoft.com/microsoft-edge/webview2/consumer", WebRuntime.Problem(() => throw new WebView2RuntimeNotFoundException()));
        }

        [Theory]
        [InlineData("141.0.3537.49")]
        [InlineData("99.0.4000.0")] // older, though its text sorts after 141
        public void An_older_runtime_is_said_with_both_versions(string found)
        {
            Assert.Equal("This window needs Microsoft Edge WebView2 Runtime 141.0.3537.50 or later, and this computer has " + found + ". Install the new one from Microsoft, then open the window again:\n"
                + "https://developer.microsoft.com/microsoft-edge/webview2/consumer", WebRuntime.Problem(() => found));
        }

        [Theory]
        [InlineData("141.0.3537.50")]
        [InlineData("159.0.4402.78")]
        public void The_packages_own_runtime_and_a_newer_one_are_no_problem(string found) => Assert.Null(WebRuntime.Problem(() => found));

        [Fact]
        public void Another_failure_is_not_called_a_missing_runtime()
        {
            Assert.Throws<DllNotFoundException>(() => WebRuntime.Problem(() => throw new DllNotFoundException()));
            Assert.Throws<ArgumentNullException>(() => WebRuntime.UseLoader(null));

            // WebView2 is in use here from now on, so it refuses the folder: that shows it was given one.
            Assert.Null(WebRuntime.Problem(() => "159.0.4402.78"));
            Assert.Throws<InvalidOperationException>(() => WebRuntime.UseLoader("any"));
            Assert.Throws<InvalidOperationException>(() => WebRuntime.UseLoader("any"));
        }

        // In a domain of its own, because the other tests have used WebView2 in this one.
        [Fact]
        public void The_loaders_folder_is_said_once_and_a_second_time_does_nothing()
        {
            AppDomain domain = AppDomain.CreateDomain("loader", null, AppDomain.CurrentDomain.SetupInformation);
            try { domain.DoCallBack(SayItTwice); }
            finally { AppDomain.Unload(domain); }
        }

        private static void SayItTwice()
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtimes", IntPtr.Size == 8 ? "win-x64" : "win-x86", "native");
            WebRuntime.UseLoader(folder);
            WebRuntime.Problem();
            WebRuntime.UseLoader(folder);
        }
    }
}
