using System; using System.Linq; using mbi.window.core;
// Prints WidthShare's parts for each width: the page alone (side pane closed), and with the side pane open.
string Row(int w, bool pane) { var s = new WidthShare(w, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth); if (pane) s.OpenSidePane();
  return $"{{\"w\":{w},\"pane\":{(pane?"true":"false")},\"sidebar\":{s.SidebarWidth},\"page\":{s.PageWidth},\"paneWidth\":{s.SidePaneWidth}}}"; }
var rows = args.Select(int.Parse).SelectMany(w => new[] { Row(w, false), Row(w, true) });
Console.WriteLine("{\"rows\":[" + string.Join(",", rows) + "],\"sizes\":{\"TopRowHeight\":"+WindowSizes.TopRowHeight+",\"StatusLineHeight\":"+WindowSizes.StatusLineHeight+",\"PageFloor\":"+WindowSizes.PageFloor+"}}");
