/* ========================================================================================================
 * FILE: UserProfile.cs (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة:
 * 1. POCO Pattern: كائن بيانات خفيف الوزن وسهل التسلسل (Serialization).
 * 2. Offline-Aware: إضافة توقيت آخر تحقق لدعم منطق العمل بدون إنترنت مؤقتاً.
 * 3. Immutable-Friendly: تحسين الـ Deep Copy لضمان استقرار لقطات الحالة (AddinState).
 * 4. Data Sanitization: تنظيف البيانات تلقائياً (Trim/Upper) لمنع أخطاء المقارنة.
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
        DateTime LastVerifiedUtc { get; set; } // جديد: لدعم منطق الـ Offline

        bool IsPremium { get; }
        bool IsAdmin { get; }
        bool IsActiveNow { get; } // جديد: اختصار سريع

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

        // --- خواص حسابية سريعة ---

        [JsonIgnore]
        public bool IsPremium => Tier >= LicenseTier.Premium;

        [JsonIgnore]
        public bool IsAdmin => Tier >= LicenseTier.Admin;

        [JsonIgnore]
        public bool IsActiveNow => IsActiveAt(DateTime.UtcNow);

        /// <summary>
        /// يتحقق مما إذا كانت الرخصة فعالة في تاريخ معين (يعتمد على اليوم فقط).
        /// </summary>
        public bool IsActiveAt(DateTime referenceDate)
        {
            if (Status != LicenseStatus.Active) return false;

            // إذا لم يكن هناك تاريخ انتهاء، فهي رخصة مدى الحياة
            if (!ExpiryDate.HasValue) return true;

            // المقارنة بالتاريخ فقط لتجنب مشاكل المناطق الزمنية والثواني
            return referenceDate.Date <= ExpiryDate.Value.Date;
        }

        /// <summary>
        /// نسخة عميقة (Deep Copy) لضمان عدم تداخل مراجع الكائنات في الـ State.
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