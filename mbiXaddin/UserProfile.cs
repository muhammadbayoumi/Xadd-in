/* ========================================================================================================
 * FILE: UserProfile.cs (Core.Licensing)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. POCO Pattern: كائن بيانات صرف خفيف الوزن لضمان سرعة التحميل والمعالجة.
 * 2. Immutable-Friendly: دعم عملية النسخ (Cloning) لدعم نظام لقطات الحالة (State Snapshots).
 * 3. Robust Logic: منطق داخلي للتحقق من صلاحية الرخصة يعتمد على التاريخ فقط (Date-based) لتجنب تعقيدات الثواني.
 * 4. Human-Readable Serialization: تخزين الحالات بنصوص (Strings) بدلاً من أرقام لجعل ملفات الكاش واللوجر قابلة للقراءة.
 * ======================================================================================================== */

using System;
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
        string RegionCode { get; set; }
        LicenseTier Tier { get; set; }
        LicenseStatus Status { get; set; }
        DateTime? ExpiryDate { get; set; }

        bool IsPremium { get; }
        bool IsAdmin { get; }

        bool IsActiveAt(DateTime referenceDate);
        UserProfile Clone(); // ضروري جداً لانسجام بنية الحالة (AddinState)
    }

    // ==============================================================================
    // SECTION 2: ENUMS (بقيم ثابتة ومعرفة)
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
    // SECTION 3: IMPLEMENTATION
    // ==============================================================================
    public sealed class UserProfile : IUserProfile
    {
        private string _registeredName = "Guest User";
        private string _regionCode = "GLOBAL";

        // --- الهوية والجهاز ---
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

        // --- تفاصيل الرخصة ---
        [JsonProperty("tier")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier Tier { get; set; } = LicenseTier.Free;

        [JsonProperty("status")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseStatus Status { get; set; } = LicenseStatus.None;

        [JsonProperty("expiry")]
        public DateTime? ExpiryDate { get; set; }

        // --- خواص حسابية سريعة (Computed Properties) ---
        [JsonIgnore]
        public bool IsPremium => Tier >= LicenseTier.Premium;

        [JsonIgnore]
        public bool IsAdmin => Tier >= LicenseTier.Admin;

        /// <summary>
        /// يتحقق مما إذا كانت الرخصة فعالة في تاريخ معين.
        /// المعيار العالمي: المقارنة بالتاريخ فقط (Date) دون اعتبار للوقت لضمان استقرار الرخصة طوال يوم الانتهاء.
        /// </summary>
        public bool IsActiveAt(DateTime referenceDate)
        {
            if (Status != LicenseStatus.Active) return false;
            if (!ExpiryDate.HasValue) return true;

            // الرخصة صالحة حتى نهاية يوم الانتهاء (Inclusive)
            return referenceDate.Date <= ExpiryDate.Value.Date;
        }

        /// <summary>
        /// ينشئ نسخة عميقة (Deep Copy) من الملف. 
        /// يستخدم عند تحديث AddinState لضمان عدم حدوث تضارب في المراجع (Reference Conflict).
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
                ExpiryDate = this.ExpiryDate
            };
        }
    }
}