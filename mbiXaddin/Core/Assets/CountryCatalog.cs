/* ========================================================================================================
 * FILE: CountryCatalog.cs
 * NAMESPACE: mbiXaddin.Core.Assets
 * --------------------------------------------------------------------------------------------------------
 * The countries asset ("countries" in assets_map.json, countriesV4.json today), read into the four facts
 * the add-in uses: the ISO two-letter code (cca2), the ISO three-letter key (cca3), the English name and
 * the Arabic name. The asset replaces the region table that came from the database sheet (#854): the
 * Region list's names and every table's country key come from here.
 *
 * Read one country at a time: the file is about 2 MB, and Office may be 32-bit, so the whole document is
 * never held as one tree. Pure: no Office, no I/O beyond the reader it is given, so the tests compile it.
 * ======================================================================================================== */

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace mbiXaddin.Core.Assets
{
    /// <summary>One country of the countries asset.</summary>
    public sealed class Country
    {
        /// <summary>ISO 3166-1 alpha-2, upper case: "AE". The Region list's code.</summary>
        public string Code { get; }

        /// <summary>ISO 3166-1 alpha-3, upper case: "ARE". The key a table's country column holds.</summary>
        public string Key { get; }

        /// <summary>The English common name: "United Arab Emirates". Never empty.</summary>
        public string Name { get; }

        /// <summary>The Arabic common name, or null when the asset has none.</summary>
        public string ArabicName { get; }

        public Country(string code, string key, string name, string arabicName)
        {
            Code = code;
            Key = key;
            Name = name;
            ArabicName = arabicName;
        }
    }

    /// <summary>The countries asset, found by two-letter code.</summary>
    public sealed class CountryCatalog
    {
        /// <summary>The asset's key in assets_map.json: the manifest decides which file that is.</summary>
        public const string AssetKey = "countries";

        // A Regions tab may still hold UNK, the key Kosovo used before countriesV4.json moved it to XKX;
        // neither code is an official ISO 3166 one.
        private const string KosovoLegacyKey = "UNK";
        private const string KosovoKey = "XKX";

        private readonly Dictionary<string, Country> _byCode;
        private readonly Dictionary<string, Country> _byKey;

        private CountryCatalog(Dictionary<string, Country> byCode)
        {
            _byCode = byCode;
            _byKey = new Dictionary<string, Country>(StringComparer.OrdinalIgnoreCase);
            foreach (Country c in byCode.Values)
                if (!_byKey.ContainsKey(c.Key)) _byKey.Add(c.Key, c);
        }

        /// <summary>A catalog that knows no country: the answer before the asset has been downloaded.</summary>
        public static CountryCatalog Empty { get; } =
            new CountryCatalog(new Dictionary<string, Country>(StringComparer.OrdinalIgnoreCase));

        /// <summary>How many countries the catalog holds.</summary>
        public int Count => _byCode.Count;

        /// <summary>The country with this two-letter code, ignoring case and surrounding spaces; null when unknown.</summary>
        public Country Find(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            return _byCode.TryGetValue(code.Trim(), out Country c) ? c : null;
        }

        /// <summary>
        /// The country with this ISO three-letter key ("ARE"), ignoring case and surrounding spaces; null when
        /// unknown. The Regions tab names countries by key (#854). Kosovo's older key, UNK, finds it too (#3215).
        /// </summary>
        public Country FindByKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            string k = key.Trim();
            if (_byKey.TryGetValue(k, out Country c)) return c;
            if (string.Equals(k, KosovoLegacyKey, StringComparison.OrdinalIgnoreCase)
                && _byKey.TryGetValue(KosovoKey, out c))
                return c;
            return null;
        }

        /// <summary>Reads the asset file. Throws when the file is missing or is not a JSON array.</summary>
        public static CountryCatalog FromFile(string path)
        {
            using (var reader = new StreamReader(path))
                return Read(reader);
        }

        /// <summary>
        /// Reads the asset: a JSON array of countries. A country without both codes is skipped; when two
        /// share a code, the first is kept. Throws JsonException when the text is not a JSON array, and
        /// ArgumentNullException (from the JSON reader) when text is null.
        /// </summary>
        public static CountryCatalog Read(TextReader text)
        {
            var byCode = new Dictionary<string, Country>(StringComparer.OrdinalIgnoreCase);
            using (var json = new JsonTextReader(text) { CloseInput = false })
            {
                if (!json.Read() || json.TokenType != JsonToken.StartArray)
                    throw new JsonException("The countries asset is not a JSON array.");

                while (json.Read() && json.TokenType != JsonToken.EndArray)
                {
                    if (json.TokenType != JsonToken.StartObject) { json.Skip(); continue; }

                    Country c = ToCountry(JObject.Load(json));
                    if (c != null && !byCode.ContainsKey(c.Code)) byCode.Add(c.Code, c);
                }
            }
            return new CountryCatalog(byCode);
        }

        private static Country ToCountry(JObject o)
        {
            string code = Clean((string)o["cca2"])?.ToUpperInvariant();
            string key = Clean((string)o["cca3"])?.ToUpperInvariant();
            if (code == null || key == null) return null;

            string name = Clean((string)o.SelectToken("name.common")) ?? code;

            string arabic = null;
            if (o["translations"] is JArray translations)
            {
                var ara = translations.OfType<JObject>().FirstOrDefault(
                    t => string.Equals((string)t["lang"], "ara", StringComparison.OrdinalIgnoreCase));
                arabic = Clean((string)ara?["common"]);
            }

            return new Country(code, key, name, arabic);
        }

        // Trims spaces and the direction marks some Arabic names carry (U+200E, U+200F, U+061C);
        // an empty result is null.
        private static string Clean(string s)
        {
            if (s == null) return null;
            string t = s.Trim(' ', '\t', '\r', '\n', '\u200E', '\u200F', '\u061C');
            return t.Length == 0 ? null : t;
        }
    }
}
