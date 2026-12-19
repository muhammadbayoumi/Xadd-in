/* ========================================================================================================
 * FILE: RegionEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * One row of the config sheet's Regions tab: a country the Region dropdown of the RateX tab offers (#854).
 * The owner's decision, 2026-12-19: «تبويب Regions (موصى به)», one row per country, three columns.
 *
 *   CountryKey : ISO alpha-3 key, as every table's country column holds it (SAU, ARE). The names, English
 *                and Arabic, and the two-letter code come from the countries asset, never from the sheet.
 *   ORDER      : the list's order; Global is always first and is not a row.
 *   IS_ACTIVE  : FALSE hides the country without deleting its row.
 * ======================================================================================================== */

using System.Collections.Generic;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;

namespace mbiXaddin.Core.Entities
{
    public class RegionEntity : IValidatableEntity
    {
        /// <summary>ISO 3166-1 alpha-3 key: "ARE". Required.</summary>
        [ConfigKey]
        [JsonProperty("CountryKey")]
        public string CountryKey { get; set; }

        /// <summary>Lower appears first, after Global.</summary>
        [JsonProperty("ORDER")]
        public int ORDER { get; set; }

        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        public IEnumerable<ValidationResult> Validate()
        {
            if (string.IsNullOrWhiteSpace(CountryKey))
            {
                yield return ValidationResult.Critical(
                    nameof(CountryKey),
                    "CountryKey is mandatory: the country's ISO three-letter key, such as SAU or ARE.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            string key = CountryKey.Trim();
            if (key.Length != 3 || !char.IsLetter(key[0]) || !char.IsLetter(key[1]) || !char.IsLetter(key[2]))
                yield return ValidationResult.Warn(
                    nameof(CountryKey),
                    $"CountryKey '{key}' is not an ISO three-letter key, such as SAU or ARE.",
                    SystemConstants.ErrorCodes.InvalidFormat);

            if (ORDER < 0)
                yield return ValidationResult.Warn(
                    nameof(ORDER),
                    $"Region '{key}' has a negative ORDER ({ORDER}).",
                    SystemConstants.ErrorCodes.InvalidFormat);
        }
    }
}
