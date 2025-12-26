/* ========================================================================================================
 * FILE: UserProfile.cs (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * NOTE:
 *   - Temporary version WITHOUT validation (no IValidatableEntity / ValidationContext / ValidationResult).
 *   - Interface is placed at the top of the file (per your rule).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace mbiXaddin.Core.Licensing
{
    // ==============================================================================
    // SECTION 1: INTERFACE
    // ==============================================================================

    public interface IUserProfile
    {
        string HardwareID { get; set; }
        string RegisteredName { get; set; }
        string Email { get; set; }

        LicenseTier Tier { get; set; }
        LicenseStatus Status { get; set; }
        DateTime? ExpiryDate { get; set; }

        string RegionCode { get; set; }
        UserSettingsConfig Settings { get; set; }

        bool IsPremium { get; }
        bool IsAdmin { get; }

        bool IsActiveAt(DateTime referenceDate);
    }

    // ==============================================================================
    // SECTION 2: ENUMS
    // ==============================================================================

    public enum LicenseTier
    {
        Free = 0,
        Standard = 1,
        Premium = 2,
        Admin = 99
    }

    public enum LicenseStatus
    {
        None,
        Active,
        Expired,
        Suspended
    }

    // ==============================================================================
    // SECTION 3: MAIN ENTITY
    // ==============================================================================

    /// <summary>
    /// Represents user identity and license state (no validation in this version).
    /// </summary>
    public sealed class UserProfile : IUserProfile
    {
        // --- 1) Identity & Hardware ---

        [JsonProperty("HARDWARE_ID")]
        public string HardwareID { get; set; }

        [JsonProperty("REGISTERED_NAME")]
        public string RegisteredName { get; set; }

        [JsonProperty("EMAIL")]
        public string Email { get; set; }

        // --- 2) Licensing ---

        [JsonProperty("LICENSE_TIER")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier Tier { get; set; } = LicenseTier.Free;

        [JsonProperty("LICENSE_STATUS")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseStatus Status { get; set; } = LicenseStatus.None;

        [JsonProperty("EXPIRY_DATE")]
        public DateTime? ExpiryDate { get; set; }

        // --- 3) Context & Settings ---

        [JsonProperty("REGION_CODE")]
        public string RegionCode { get; set; } = "GLOBAL";

        [JsonProperty("USER_SETTINGS")]
        public UserSettingsConfig Settings { get; set; } = new UserSettingsConfig();

        // --- Computed ---

        [JsonIgnore]
        public bool IsPremium => Tier >= LicenseTier.Premium;

        [JsonIgnore]
        public bool IsAdmin => Tier == LicenseTier.Admin;

        /// <summary>
        /// Checks if the license is valid at the given time.
        /// </summary>
        public bool IsActiveAt(DateTime referenceDate)
        {
            if (Status != LicenseStatus.Active) return false;
            if (!ExpiryDate.HasValue) return true;

            // Expired if reference is on/after expiry moment
            return referenceDate < ExpiryDate.Value;
        }
    }

    // ==============================================================================
    // SECTION 4: SUB-ENTITY
    // ==============================================================================

    public sealed class UserSettingsConfig
    {
        [JsonProperty("Language")]
        public string Language { get; set; } = "en";

        [JsonProperty("Theme")]
        public string Theme { get; set; } = "Light";

        [JsonProperty("LastViewed")]
        public string LastViewedTable { get; set; }

        [JsonExtensionData]
        public Dictionary<string, object> ExtraSettings { get; set; } = new Dictionary<string, object>();
    }
}
