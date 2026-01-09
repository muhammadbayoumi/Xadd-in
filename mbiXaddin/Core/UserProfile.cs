/* ========================================================================================================
 * FILE: UserProfile.cs (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * التعديلات الجديدة:
 * 1. توافق الرتب: تم توحيد قيم LicenseTier لتطابق نظام (0, 10, 20, 30, 100).
 * 2. إضافة Enterprise: لدعم المشاريع الكبرى كما في SchemaRules.
 * 3. تحسين المقارنات: إضافة دوال فحص مباشرة للباقات.
 * ======================================================================================================== */

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace mbiXaddin.Core.Licensing
{
    // الرتب الموحدة للنظام بالكامل
    public enum LicenseTier
    {
        Free = 0,
        Standard = 10,
        Premium = 20,
        Enterprise = 30,
        Admin = 100
    }

    public enum LicenseStatus
    {
        None,
        Active,
        Expired,
        Suspended
    }

    public interface IUserProfile
    {
        string HardwareID { get; set; }
        string RegisteredName { get; set; }
        string RegionCode { get; set; }
        LicenseTier Tier { get; set; }
        LicenseStatus Status { get; set; }
        DateTime? ExpiryDate { get; set; }
        DateTime LastVerifiedUtc { get; set; }

        bool IsPremium { get; }
        bool IsEnterprise { get; } // جديد
        bool IsAdmin { get; }
        bool IsActiveNow { get; }

        bool IsActiveAt(DateTime referenceDate);
        UserProfile Clone();
    }

    public sealed class UserProfile : IUserProfile
    {
        private string _registeredName = "Guest User";
        private string _regionCode = "GLOBAL";

        [JsonProperty("hwid")]
        public string HardwareID { get; set; } = string.Empty;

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

        // --- خواص حسابية سريعة مطورة ---

        [JsonIgnore]
        public bool IsPremium => Tier >= LicenseTier.Premium;

        [JsonIgnore]
        public bool IsEnterprise => Tier >= LicenseTier.Enterprise; // جديد

        [JsonIgnore]
        public bool IsAdmin => Tier >= LicenseTier.Admin;

        [JsonIgnore]
        public bool IsActiveNow => IsActiveAt(DateTime.UtcNow);

        public bool IsActiveAt(DateTime referenceDate)
        {
            if (Status != LicenseStatus.Active) return false;
            if (!ExpiryDate.HasValue) return true;
            return referenceDate.Date <= ExpiryDate.Value.Date;
        }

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