using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace StationX.Core.Tests.Harness
{
    /// <summary>
    /// One of the study's vector files (schema stationx-geometry-vectors/1, facts-geometry 9.2), copied next to the
    /// tests. Read with dates left as text and numbers as doubles, so nothing depends on the thread's culture.
    /// </summary>
    internal sealed class VectorFile
    {
        public const string Schema = "stationx-geometry-vectors/1";

        private static readonly ConcurrentDictionary<string, VectorFile> Cache =
            new ConcurrentDictionary<string, VectorFile>(StringComparer.Ordinal);

        private VectorFile(string name, JObject doc)
        {
            Name = name;
            Doc = doc;
        }

        public string Name { get; }

        public JObject Doc { get; }

        public IEnumerable<JObject> Cases
        {
            get { return ((JArray)Doc["cases"]).Cast<JObject>(); }
        }

        public IReadOnlyList<string> CaseIds
        {
            get { return Cases.Select(c => (string)c["id"]).ToList(); }
        }

        public static string Folder
        {
            get { return Path.Combine(AppContext.BaseDirectory, "vectors"); }
        }

        public static IReadOnlyList<string> AllNames
        {
            get
            {
                return Directory.GetFiles(Folder, "*.json")
                                .Select(Path.GetFileName)
                                .OrderBy(n => n, StringComparer.Ordinal)
                                .ToList();
            }
        }

        public static VectorFile Load(string name)
        {
            return Cache.GetOrAdd(name, n =>
            {
                string path = Path.Combine(Folder, n);
                using (var text = new StreamReader(path))
                using (var reader = new JsonTextReader(text)
                {
                    DateParseHandling = DateParseHandling.None,
                    FloatParseHandling = FloatParseHandling.Double,
                })
                {
                    return new VectorFile(n, JObject.Load(reader));
                }
            });
        }

        public JObject Case(string id)
        {
            JObject found = Cases.SingleOrDefault(c => (string)c["id"] == id);
            if (found == null) throw new ArgumentException("No case " + id + " in " + Name, nameof(id));
            return found;
        }

        /// <summary>The file's tolerances with the case's own replacing them (facts-geometry 9.2).</summary>
        public Tolerances TolerancesFor(JObject @case)
        {
            return new Tolerances((JObject)Doc["tolerances"], (JObject)@case["tolerance"]);
        }
    }
}
