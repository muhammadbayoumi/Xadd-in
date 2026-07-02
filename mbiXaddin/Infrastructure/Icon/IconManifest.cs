using System.Collections.Generic;
using Newtonsoft.Json;

namespace mbiXaddin.Infrastructure.Icon
{
    // Icon manifest models (icons_map.json), extracted from IconService.cs.
    //
    // Kept in their own dependency-free file (Newtonsoft + BCL collections only) so the pure
    // download-set planner (IconSyncPlanner) that consumes them can be <Compile Include>-linked into
    // the net8 test projects — IconService itself pulls in VSTO/GDI+ and is not linkable.

    /// <summary>The whole remote/local icon manifest.</summary>
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

        [JsonProperty("PreloadAssets")] public List<string> PreloadAssets { get; set; } = new List<string>();
    }

    /// <summary>A single manifest entry: a control binding and/or a downloadable asset.</summary>
    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; }
        [JsonProperty("FileName")] public string FileName { get; set; }
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }
        [JsonProperty("StateIcons")] public Dictionary<string, string> StateIcons { get; set; }
    }
}
