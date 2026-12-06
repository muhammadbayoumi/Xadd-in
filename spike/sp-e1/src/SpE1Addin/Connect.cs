using System;
using System.Runtime.InteropServices;
using Extensibility;
using Office = Microsoft.Office.Core;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE1
{
    /// <summary>
    /// The spike's COM add-in. It does nothing on its own: it only stores Excel's Application, offers a
    /// ribbon button and hands Excel the <see cref="Harness"/> as its automation object, which the
    /// driver calls. Registered per user with LoadBehavior 0 and connected only in the spike's own
    /// Excel instance.
    /// </summary>
    [ComVisible(true)]
    [Guid("5E1C7A20-8B4D-4E3B-9C61-2D7F0A6B9E14")]
    [ProgId("mbiSpikeE1.Connect")]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public class Connect : IDTExtensibility2, Office.IRibbonExtensibility
    {
        internal Excel.Application App;
        internal Office.IRibbonUI Ribbon;
        private Harness _harness;

        public void OnConnection(object Application, ext_ConnectMode ConnectMode, object AddInInst, ref Array custom)
        {
            App = (Excel.Application)Application;
            _harness = new Harness(this);
            try { ((Office.COMAddIn)AddInInst).Object = _harness; } catch { }
        }

        public void OnDisconnection(ext_DisconnectMode RemoveMode, ref Array custom)
        {
            try { _harness?.Shutdown(); } catch { }
            _harness = null;
            Ribbon = null;
            App = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        public void OnAddInsUpdate(ref Array custom) { }
        public void OnStartupComplete(ref Array custom) { }
        public void OnBeginShutdown(ref Array custom) { try { _harness?.Shutdown(); } catch { } }

        public string GetCustomUI(string RibbonID)
        {
            return
@"<customUI xmlns=""http://schemas.microsoft.com/office/2009/07/customui"" onLoad=""OnRibbonLoad"">
  <ribbon>
    <tabs>
      <tab id=""spe1Tab"" label=""SP-E1 spike"">
        <group id=""spe1Group"" label=""SP-E1"">
          <button id=""spe1Run"" label=""Run armed operation"" size=""large"" imageMso=""HappyFace"" onAction=""OnRunArmed""/>
        </group>
      </tab>
    </tabs>
  </ribbon>
</customUI>";
        }

        public void OnRibbonLoad(Office.IRibbonUI ui) { Ribbon = ui; }

        public void OnRunArmed(Office.IRibbonControl control) { _harness?.RunArmed("ribbon"); }
    }
}
