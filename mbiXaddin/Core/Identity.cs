using System;
using System.Reflection;

namespace mbiXaddin.Core
{
    /// <summary>
    /// الهوية المركزية للأداة: الاسم، الشركة، والإصدار.
    /// </summary>
    public static class Identity
    {
        // الاسم الذي يظهر للمستخدم في الواجهة
        public const string ToolName = "MBI Add-in";

        // الاسم التقني (يستخدم للمجلدات، الكاش، والريجستري) لضمان عدم حدوث أخطاء
        public const string ToolNameSafe = "mbiXaddin";

        public const string CompanyName = "MBI Corp";

        // تخزين الإصدار لمرة واحدة لتجنب تكرار استخدام Reflection
        public static readonly string Version = GetVersion();

        private static string GetVersion()
        {
            try
            {
                // محاولة جلب إصدار المشروع الرئيسي (Add-in) 
                // إذا لم ينجح، يعود لإصدار الـ Assembly الحالي
                var assembly = Assembly.GetEntryAssembly() ?? typeof(Identity).Assembly;
                var v = assembly.GetName().Version;

                return v != null ? v.ToString() : "1.0.0.0";
            }
            catch
            {
                return "1.0.0.0";
            }
        }
    }
}