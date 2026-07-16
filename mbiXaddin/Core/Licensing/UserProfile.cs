/* ========================================================================================================
 * FILE: UserProfile.cs (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * Updated design philosophy:
 * 1. POCO Pattern: A lightweight data object that is easy to serialize (Serialization).
 * 2. Offline-Aware: Adds the timestamp of the last verification to support working temporarily without internet.
 * 3. Immutable-Friendly: Improves the Deep Copy to ensure the stability of state snapshots (AddinState).
 * 4. Data Sanitization: Automatically cleans the data (Trim/Upper) to prevent comparison errors.
 * ======================================================================================================== */

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace mbiXaddin.Core.Licensing
{
    public interface IUserProfile
    {
        string HardwareID { get; set; }
        string RegisteredName { get; set; }
        string RegionCode { get; set; }
        LicenseTier Tier { get; set; }
        LicenseStatus Status { get; set; }
        DateTime? ExpiryDate { get; set; }
        DateTime LastVerifiedUtc { get; set; } // New: to support the Offline logic

        bool IsPremium { get; }
        bool IsAdmin { get; }
        bool IsActiveNow { get; } // New: quick shortcut

        bool IsActiveAt(DateTime referenceDate);
        UserProfile Clone();
    }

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

    public sealed class UserProfile : IUserProfile
    {
        private string _registeredName = "Guest User";
        private string _regionCode = "GLOBAL";

        [JsonProperty("hwid")]
        public string HardwareID { get; set; }

        [JsonProperty("user")]
        public string RegisteredName
        {
            get => _registeredName;
            set => _registeredName = string.IsNullOrWhiteSpace(value) ? "Guest User" : value.Trim();
        }

        [JsonProperty("region")]
        public string RegionCode
        {
            get => _regionCode;
            set => _regionCode = string.IsNullOrWhiteSpace(value) ? "GLOBAL" : value.Trim().ToUpperInvariant();
        }

        [JsonProperty("tier")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier Tier { get; set; } = LicenseTier.Free;

        [JsonProperty("status")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseStatus Status { get; set; } = LicenseStatus.None;

        [JsonProperty("expiry")]
        public DateTime? ExpiryDate { get; set; }

        [JsonProperty("last_verified")]
        public DateTime LastVerifiedUtc { get; set; } = DateTime.MinValue;

        // --- Fast computed properties ---

        [JsonIgnore]
        public bool IsPremium => Tier >= LicenseTier.Premium;

        [JsonIgnore]
        public bool IsAdmin => Tier >= LicenseTier.Admin;

        [JsonIgnore]
        public bool IsActiveNow => IsActiveAt(DateTime.UtcNow);

        /// <summary>
        /// Checks whether the license is active on a given date (day-based only).
        /// </summary>
        public bool IsActiveAt(DateTime referenceDate)
        {
            if (Status != LicenseStatus.Active) return false;

            // If there is no expiry date, it is a lifetime license
            if (!ExpiryDate.HasValue) return true;

            // Compare by date only to avoid time-zone and seconds issues
            return referenceDate.Date <= ExpiryDate.Value.Date;
        }

        /// <summary>
        /// A deep copy (Deep Copy) to ensure object references do not overlap within the State.
        /// </summary>
        public UserProfile Clone()
        {
            return new UserProfile
            {
                HardwareID = this.HardwareID,
                RegisteredName = this.RegisteredName,
                RegionCode = this.RegionCode,
                Tier = this.Tier,
                Status = this.Status,
                ExpiryDate = this.ExpiryDate,
                LastVerifiedUtc = this.LastVerifiedUtc
            };
        }
    }
}