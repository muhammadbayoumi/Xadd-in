using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Office = Microsoft.Office.Core;

namespace MbiWebWindowTest
{
    public partial class ThisAddIn
    {
        internal RebarXProduct RebarX { get; private set; }
        internal SampleProduct Sample { get; private set; }

        private void InternalStartup()
        {
            Startup += (s, e) => { TestLog.Write("startup"); ShellForm.LeftFront = Native.KeyboardToExcel; Native.WatchClicks(); RebarX = new RebarXProduct(Application); Sample = new SampleProduct(); };
            Shutdown += (s, e) => { TestLog.Write("shutdown"); Native.StopWatching(); RebarX?.ExcelIsQuitting(); Sample?.ExcelIsQuitting(); TestLog.Write("shutdown-done"); };
        }

        protected override Office.IRibbonExtensibility CreateRibbonExtensibilityObject() => new TestRibbon();
    }

    [ComVisible(true)]
    public sealed class TestRibbon : Office.IRibbonExtensibility
    {
        public string GetCustomUI(string id)
        {
            using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Ribbon.xml"))) return r.ReadToEnd();
        }

        public void OnRebarX(Office.IRibbonControl control) => Run("rebarx", () => Globals.ThisAddIn.RebarX.Pressed());
        public void OnSample(Office.IRibbonControl control) => Run("sample", () => Globals.ThisAddIn.Sample.Pressed());

        private static void Run(string name, Action action)
        {
            TestLog.Write("button", new { name, args = ShellForm.Args() });
            Dictionary<string, object> hooks = TestLog.Hooks();
            // Stands in for Office, which was seen setting this variable inside its own process (WebView2Feedback #5770).
            if (hooks.TryGetValue("setArgs", out object args)) Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", (string)args);
            try { action(); }
            catch (Exception e) { TestLog.Write("button-failed", e.ToString()); throw; }
        }
    }

    /// <summary>The made-up product: the same window, no Excel tables, no RebarX.</summary>
    internal sealed class SampleProduct : IProduct
    {
        private ShellForm _window;
        public string Id => "sample";
        public string Title => "Paint planner (sample)";

        internal void Pressed()
        {
            if (_window == null) { _window = new ShellForm(this); _window.Show(); }
            _window.TakeKeyboard();
        }

        public void Message(ShellForm window, Dictionary<string, object> m)
        {
            string t = (string)m["t"];
            if (t == "usable") { TestLog.Write("sample-usable"); window.TakeKeyboard(); }
        }

        public bool Closing(ShellForm window) => true;
        public void Closed() => _window = null;
        public void PageStopped(string kind) { }
        internal void ExcelIsQuitting() => _window?.Close();
    }
}
