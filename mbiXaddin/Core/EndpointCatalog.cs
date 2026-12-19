/* ========================================================================================================
 * FILE: EndpointCatalog.cs
 * NAMESPACE: mbiXaddin.Core
 * --------------------------------------------------------------------------------------------------------
 * Resolves every remote endpoint from the embedded Core/endpoints.json, falling back per key to a compiled
 * literal. Backs the Endpoints facade.
 *
 * THE CONTRACT THAT MATTERS: THIS LOADER MUST NEVER THROW.
 *
 * Endpoints has no static constructor, so it is beforefieldinit and its initializers run lazily at first
 * field access - which happens inside HttpClientService's STATIC constructor (HttpClientService.cs:149,
 * :168-170). That constructor wraps everything in a catch that only Debug.WriteLines, and it assigns
 * _client AFTER those reads. So an exception escaping here becomes a TypeInitializationException, is
 * swallowed, leaves _client null, and every later request NREs with no explanatory log: the add-in boots
 * fully, looks healthy, and is permanently offline. A config typo must never be able to cause that.
 *
 * Hence: per-key validation with individual fallback, wrapped in a total try/catch. The worst outcome of a
 * broken endpoints.json is exactly today's behaviour - the compiled literals - plus a diagnostic.
 *
 * NOT built on ConfigResolver/JsonSafeParser deliberately. Those are for Google-Sheet cell bags and return
 * `new T()` on any failure (whole-and-silent), which here would mean EMPTY URLs - the worst of both worlds.
 *
 * Pure and dependency-light (string + Newtonsoft) so Parse is exhaustively unit-testable.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace mbiXaddin.Core
{
    internal sealed class EndpointCatalog
    {
        // ── Compiled last-resort baseline. These are the literals Endpoints shipped before the JSON
        //    existed; they are what makes the type-initializer trap above unreachable. Keep them.
        // Cutover in 1.0.1.72 moved this to mbiX-hub, and the old endpoint is no longer published to.
        // It is still SERVED, frozen at 1.0.1.77, because the URL below is compiled into an assembly and
        // cannot be changed remotely: a client older than 1.0.1.72 reads its own baked-in address and
        // nothing else, so the frozen manifest is the only thing that can still hand it the update that
        // brings it here. See .github/workflows/release.yml before deciding that endpoint is dead.
        private const string DefaultGithubRaw =
            "https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/main";

        private const string DefaultGoogleSheetPub =
            "https://docs.google.com/spreadsheets/d/e/2PACX-1vTg9_7sw453ZaaHA-56WxQKIXwmpOkryauPiz9dUK688dXhXIXskHzsadUoCy86kkikrFPdwybHYNf0/pub";

        private const string DefaultGoogleScriptExec =
            "https://script.google.com/macros/s/AKfycbw_21RKtbSCbWFK-5exIQYfFm9tKV0vTTFqg3JE_-Jrs2TmxKLwlA-CWqA8tR7ro7g/exec";

        private const string DefaultWebsite = "https://muhammadbayoumi.github.io/mbiXsite/";
        private const string DefaultSupportWhatsApp = "00201146712982";

        private static readonly Dictionary<string, string> DefaultSheetGids =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "sysDefinitions",    "1974308164" },
                { "sysSchemaRules",    "1666369555" },
                { "sysDataSources",    "434807667"  },
                { "sysDataMap",        "2085184385" },
                { "sysExportViews",    "756534895"  },
                { "sysRibbonControls", "1089316777" },
                { "sysRegions",        "1266685082" },
            };

        private static readonly Dictionary<string, string> DefaultPaths =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "versionCheck", "/Xadd-in/json/version.json"    },
                { "iconsMap",     "/Xadd-in/json/icons_map.json"  },
                { "iconsBase",    "/Xadd-in/icons/"               },
                { "assetsMap",    "/Xadd-in/json/assets_map.json" },
                { "assetsBase",   "/Xadd-in/assets/"              },
                { "plans",        "/Xadd-in/json/plans.json"      },
            };

        /// <summary>The embedded resource holding the authored values.</summary>
        internal const string ResourceName = "mbiXaddin.Core.endpoints.json";

        private readonly List<string> _diagnostics = new List<string>();

        private EndpointCatalog() { }

        // ── Resolved values ────────────────────────────────────────────────────────────────────────────
        public Uri VersionCheck { get; private set; }
        public Uri LicenseApi { get; private set; }
        public Uri SysDefinitions { get; private set; }
        public Uri SysSchemaRules { get; private set; }
        public Uri SysDataSources { get; private set; }
        public Uri SysDataMap { get; private set; }
        public Uri SysExportViews { get; private set; }
        public Uri SysRibbonControls { get; private set; }
        public Uri SysRegions { get; private set; }
        public Uri IconsMap { get; private set; }
        public string IconsBase { get; private set; }
        public Uri AssetsMap { get; private set; }
        public string AssetsBase { get; private set; }
        public Uri Plans { get; private set; }
        public Uri Website { get; private set; }
        public string SupportWhatsApp { get; private set; }

        /// <summary>
        /// One entry per value that failed validation and fell back to its compiled literal. Empty on a
        /// healthy load. Surface this after startup — a silent fallback is how the icons map drifted for
        /// a month without anyone noticing.
        /// </summary>
        public IReadOnlyList<string> Diagnostics => _diagnostics;

        // ── Singleton, resolved once ───────────────────────────────────────────────────────────────────
        private static readonly Lazy<EndpointCatalog> _current =
            new Lazy<EndpointCatalog>(LoadEmbedded, isThreadSafe: true);

        public static EndpointCatalog Current => _current.Value;

        private static EndpointCatalog LoadEmbedded()
        {
            try
            {
                return Parse(ReadEmbeddedResource());
            }
            catch (Exception ex)
            {
                // Belt and braces: Parse is already total, so reaching here means something exotic
                // (assembly load, resource table). Still must not escape — see the file header.
                var fallback = Defaults();
                fallback._diagnostics.Add("endpoints.json could not be read: " + ex.Message +
                                          " — every endpoint uses its compiled default.");
                return fallback;
            }
        }

        private static string ReadEmbeddedResource()
        {
            var assembly = typeof(EndpointCatalog).Assembly;

            // Tolerate a root-namespace change: fall back to any resource whose name ends the same way.
            string name = assembly.GetManifestResourceNames()
                                  .FirstOrDefault(n => string.Equals(n, ResourceName, StringComparison.Ordinal))
                          ?? assembly.GetManifestResourceNames()
                                     .FirstOrDefault(n => n.EndsWith(".endpoints.json", StringComparison.Ordinal));

            if (name == null) return null;

            using (var stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
        }

        /// <summary>The compiled baseline, with no JSON involved.</summary>
        public static EndpointCatalog Defaults()
        {
            var c = new EndpointCatalog();
            c.Resolve(DefaultGithubRaw, DefaultGoogleSheetPub, DefaultGoogleScriptExec,
                      DefaultSheetGids, DefaultPaths, DefaultWebsite, DefaultSupportWhatsApp);
            return c;
        }

        /// <summary>
        /// Parses authored JSON into a catalog. Pure and TOTAL: any input — null, empty, malformed,
        /// partially valid — yields a usable catalog, with every substitution recorded in Diagnostics.
        /// </summary>
        public static EndpointCatalog Parse(string json)
        {
            // Structural guarantee, not a promise about the readers below. Totality here is load-bearing
            // enough that it must not depend on every future reader being written perfectly: one shape of
            // malformed JSON already slipped past the per-key validation and threw from inside a reader.
            try
            {
                return ParseCore(json);
            }
            catch (Exception ex)
            {
                var fallback = Defaults();
                fallback._diagnostics.Add("endpoints.json could not be interpreted (" + ex.Message +
                                          ") — every endpoint uses its compiled default.");
                return fallback;
            }
        }

        private static EndpointCatalog ParseCore(string json)
        {
            var c = new EndpointCatalog();

            JObject root = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                c._diagnostics.Add("endpoints.json is missing or empty — every endpoint uses its compiled default.");
            }
            else
            {
                try { root = JObject.Parse(json); }
                catch (Exception ex)
                {
                    c._diagnostics.Add("endpoints.json is not valid JSON (" + ex.Message +
                                       ") — every endpoint uses its compiled default.");
                }
            }

            string githubRaw = c.ReadBase(root, "githubRaw", DefaultGithubRaw);
            string sheetPub = c.ReadBase(root, "googleSheetPub", DefaultGoogleSheetPub);
            string scriptExec = c.ReadBase(root, "googleScriptExec", DefaultGoogleScriptExec);

            var gids = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in DefaultSheetGids)
                gids[kv.Key] = c.ReadGid(root, kv.Key, kv.Value);

            var paths = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in DefaultPaths)
                paths[kv.Key] = c.ReadPath(root, kv.Key, kv.Value);

            string website = c.ReadLinkUrl(root, "website", DefaultWebsite);
            string whatsApp = c.ReadWhatsApp(root, DefaultSupportWhatsApp);

            c.Resolve(githubRaw, sheetPub, scriptExec, gids, paths, website, whatsApp);
            return c;
        }

        // ── Composition. Mirrors exactly how the literals were composed before. ────────────────────────
        private void Resolve(
            string githubRaw, string sheetPub, string scriptExec,
            IDictionary<string, string> gids, IDictionary<string, string> paths,
            string website, string whatsApp)
        {
            VersionCheck = new Uri(githubRaw + paths["versionCheck"]);
            IconsMap = new Uri(githubRaw + paths["iconsMap"]);
            IconsBase = githubRaw + paths["iconsBase"];
            AssetsMap = new Uri(githubRaw + paths["assetsMap"]);
            AssetsBase = githubRaw + paths["assetsBase"];
            Plans = new Uri(githubRaw + paths["plans"]);

            LicenseApi = new Uri(scriptExec);
            Website = new Uri(website);
            SupportWhatsApp = whatsApp;

            SysDefinitions = Sheet(sheetPub, gids["sysDefinitions"]);
            SysSchemaRules = Sheet(sheetPub, gids["sysSchemaRules"]);
            SysDataSources = Sheet(sheetPub, gids["sysDataSources"]);
            SysDataMap = Sheet(sheetPub, gids["sysDataMap"]);
            SysExportViews = Sheet(sheetPub, gids["sysExportViews"]);
            SysRibbonControls = Sheet(sheetPub, gids["sysRibbonControls"]);
            SysRegions = Sheet(sheetPub, gids["sysRegions"]);
        }

        private static Uri Sheet(string pubBase, string gid) =>
            new Uri(pubBase + "?gid=" + gid + "&single=true&output=tsv");

        // ── Per-key readers. Each records its own fallback rather than aborting the load. ─────────────
        private string ReadBase(JObject root, string key, string fallback)
        {
            string raw = ReadString(root, "bases", key);
            if (IsAbsoluteHttpUrl(raw)) return raw.TrimEnd('/');

            Note("bases." + key, raw, "an absolute http(s) URL");
            return fallback;
        }

        private string ReadGid(JObject root, string key, string fallback)
        {
            string raw = ReadString(root, "sheetGids", key);
            if (!string.IsNullOrWhiteSpace(raw) && raw.All(char.IsDigit)) return raw;

            Note("sheetGids." + key, raw, "a numeric sheet gid");
            return fallback;
        }

        private string ReadPath(JObject root, string key, string fallback)
        {
            string raw = ReadString(root, "paths", key);

            // Must be relative and rooted: "version.json" would concatenate into a broken URL, and an
            // absolute URL here would silently escape the githubRaw base.
            if (!string.IsNullOrWhiteSpace(raw) && raw.StartsWith("/", StringComparison.Ordinal) &&
                !raw.Contains("://"))
                return raw;

            Note("paths." + key, raw, "a rooted relative path such as \"/version.json\"");
            return fallback;
        }

        private string ReadLinkUrl(JObject root, string key, string fallback)
        {
            string raw = ReadString(root, "links", key);
            if (IsAbsoluteHttpUrl(raw)) return raw;

            Note("links." + key, raw, "an absolute http(s) URL");
            return fallback;
        }

        private string ReadWhatsApp(JObject root, string fallback)
        {
            string raw = ReadString(root, "links", "supportWhatsApp");

            // wa.me wants digits only. An empty value is legitimate — the dialog already degrades to
            // copying the Device ID — so it is accepted rather than replaced.
            if (raw != null && raw.All(char.IsDigit)) return raw;

            Note("links.supportWhatsApp", raw, "digits only, no '+' or spaces");
            return fallback;
        }

        private static string ReadString(JObject root, string section, string key)
        {
            // The section must be an OBJECT before it can be indexed. `"bases": null` parses to a JValue,
            // and JToken's string indexer throws InvalidOperationException on one — which escaped Parse and
            // broke the never-throws contract. Caught by test, not in production; see the file header for
            // what that would have cost.
            var sectionToken = root == null ? null : root[section];
            var sectionObject = sectionToken as JObject;
            if (sectionObject == null) return null;

            var token = sectionObject[key];
            if (token == null || token.Type == JTokenType.Null) return null;
            return token.Type == JTokenType.String ? token.Value<string>() : token.ToString();
        }

        private static bool IsAbsoluteHttpUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            return Uri.TryCreate(value, UriKind.Absolute, out Uri uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        private void Note(string key, string actual, string expected)
        {
            string shown = actual == null ? "(absent)" : "\"" + actual + "\"";
            _diagnostics.Add($"endpoints.json: {key} is {shown}, expected {expected} — using the compiled default.");
        }
    }
}
