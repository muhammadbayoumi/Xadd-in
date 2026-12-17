using System;
using System.Threading;
using mbi.platform.hosting;

namespace mbi.platform.modules
{
    /// <summary>
    /// What the host gives a module (design 2.2.3), as far as piece M1. Later pieces add members (SH-1: settings, the
    /// background runner, the shell); that is safe while host and module are built together (design 2.2.6).
    /// </summary>
    public interface IModuleHost
    {
        /// <summary>The module's log. Every Error leaves the machine as telemetry, so a message carries no path, name or cell value.</summary>
        IModuleLog Log { get; }

        /// <summary>Dialogs owned by Excel.</summary>
        IDialogs Dialogs { get; }

        /// <summary>Excel's UI thread, only for work that touches no shell control (design 3.3).</summary>
        IUiDispatcher Ui { get; }

        /// <summary>Cancelled when Excel closes or the module is switched off.</summary>
        CancellationToken ShutdownToken { get; }

        /// <summary>The add-in's version.</summary>
        Version HostVersion { get; }

        /// <summary>
        /// An optional service, for what a later minor version of the contract adds (design 2.2.6). Answers false, with a
        /// null service, when the host has none of that type.
        /// </summary>
        bool TryGetService<T>(out T service) where T : class;

        /// <summary>
        /// The module's shell (design 2.2.3, 3.5.1; H1 task 8, #303): <see cref="IShell.OpenOrActivate"/> opens the module's
        /// window for the press's <see cref="EntryContext.Workbook"/>, or activates the one already open. The per-module
        /// facade only, never the host's <see cref="IShellHost"/>. UI thread only.
        /// </summary>
        IShell Shell { get; }
    }
}
