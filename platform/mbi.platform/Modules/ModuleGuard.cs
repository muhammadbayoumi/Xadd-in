using System;
using System.Threading.Tasks;

namespace mbi.platform.modules
{
    /// <summary>
    /// Guard ring 3 (design 2.6.1). Every WinForms event handler in a module's controls runs its body through
    /// <see cref="Run"/>, or through <see cref="Fire"/> when the body awaits. A throw from the body is logged as an Error
    /// against the module and goes no further, because an exception that leaves a WinForms handler inside Excel can end
    /// Excel. Guard G13 allows no other "async void" in module code.
    /// </summary>
    public static class ModuleGuard
    {
        /// <summary>Runs a handler's body. A throw from it is logged against the operation and goes no further.</summary>
        public static void Run(IModuleLog log, string operation, Action body)
        {
            if (body == null)
            {
                LogInGuard(log, operation, new ArgumentNullException(nameof(body)));
                return;
            }

            try
            {
                body();
            }
            catch (Exception exception)
            {
                LogInGuard(log, operation, exception);
            }
        }

        /// <summary>
        /// Starts a handler's body that awaits, for an event that cannot wait for it. A throw from the body, before or after
        /// its first await, is logged against the operation and goes no further. This is the module's only "async void"
        /// (guard G13): where nothing can await the work, this is what catches it.
        /// </summary>
        public static async void Fire(IModuleLog log, string operation, Func<Task> body)
        {
            if (body == null)
            {
                LogInGuard(log, operation, new ArgumentNullException(nameof(body)));
                return;
            }

            try
            {
                await body();
            }
            catch (Exception exception)
            {
                LogInGuard(log, operation, exception);
            }
        }

        private static void LogInGuard(IModuleLog log, string operation, Exception exception)
        {
            try
            {
                log?.Error(operation + " failed.", exception);
            }
            catch (Exception)
            {
                // Deliberately dropped. The log is the last place a handler's failure can go, so one that throws leaves
                // nowhere to send it, and letting its exception out of a WinForms handler can end Excel (design 2.6.1).
            }
        }
    }
}
