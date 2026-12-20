using System; using System.Linq; using mbi.window.core;
// Prints WidthShare's parts for each window width given, side pane open, sidebar on (today's rule).
var rows = args.Select(int.Parse).Select(w => {
  var s = new WidthShare(w, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth); s.OpenSidePane();
  return $"{{\"w\":{w},\"sidebar\":{s.SidebarWidth},\"compact\":{(s.SidebarCompact?"true":"false")},\"page\":{s.PageWidth},\"pane\":{s.SidePaneWidth}}}"; });
Console.WriteLine("{\"rows\":[" + string.Join(",", rows) + "],\"sizes\":{\"SidebarWidth\":"+WindowSizes.SidebarWidth+",\"SidebarCompactWidth\":"+WindowSizes.SidebarCompactWidth+",\"SidePaneWidth\":"+WindowSizes.SidePaneWidth+",\"SidePaneNarrowest\":"+WindowSizes.SidePaneNarrowest+",\"PageFloor\":"+WindowSizes.PageFloor+",\"MinimumWidth\":"+WindowSizes.MinimumWidth+",\"MinimumHeight\":"+WindowSizes.MinimumHeight+",\"TopRowHeight\":"+WindowSizes.TopRowHeight+",\"StatusLineHeight\":"+WindowSizes.StatusLineHeight+"}}");
