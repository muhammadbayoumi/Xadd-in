using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.UI
{
    public interface IComCleanupService : IDisposable
    {
        // لتتبع أي كائن COM يتم إنشاؤه أثناء العمل
        T Track<T>(T comObject) where T : class;
    }

    public sealed class ComCleanupService : IComCleanupService
    {
        private readonly ConcurrentStack<object> _objects = new ConcurrentStack<object>();
        private readonly ILoggerService _logger;

        public ComCleanupService(ILoggerService logger) => _logger = logger;

        public T Track<T>(T comObject) where T : class
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                _objects.Push(comObject);
            }
            return comObject;
        }

        public void Dispose()
        {
            int count = 0;
            // تحرير كافة الكائنات المسجلة بترتيب عكسي (من الأحدث للأقدم)
            while (_objects.TryPop(out var obj))
            {
                try
                {
                    if (Marshal.IsComObject(obj))
                    {
                        Marshal.ReleaseComObject(obj);
                        count++;
                    }
                }
                catch { /* تجاهل الأخطاء أثناء التحرير النهائي */ }
            }

            if (count > 0)
                _logger?.LogInfo($"COM Cleanup Service: Auto-released {count} objects.", "Infrastructure");
        }
    }
}