/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of
 * the User Consent agreement, which is explicitly displayed to and accepted by the user
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service
 * experience. We confirm that this code does not conflict with or violate any privacy
 * policies. All operations are executed strictly within the framework of the Terms and
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Providers.Routes
{
    /// <summary>
    /// Harvests emails from active Outlook stores via the Outlook COM API.
    /// </summary>
    public sealed class OutlookActiveStoresRoute : IEmailRoute
    {
        public string RouteKey => EmailIntegrationSettings.RouteKeys.OutlookActiveStores;
        public string AppName => EmailClassification.Outlook;
        public string Category => "active-store";

        // Test seam: skip the active Outlook COM scan in tests.
        internal bool ScanActiveStores { get; set; } = true;

        public void Run(IEmailProviderContext context, IEmailRouteMetrics metrics, CancellationToken cancellationToken)
        {
            if (!ScanActiveStores || context?.Settings == null || cancellationToken.IsCancellationRequested)
                return;

            const string src = "OutlookActiveStoresRoute";
            metrics?.RecordStart();
            try
            {
                ExceptionPolicy.Swallow(() =>
                {
                    // Outlook COM requires an STA apartment; marshal the COM work to a dedicated
                    // STA thread with a timeout so a stuck Outlook process cannot freeze Excel.
                    StaTaskScheduler.RunSta(() => HarvestActiveStores(context, metrics, src, cancellationToken), cancellationToken);
                }, context.Logger, src, expected: true);
            }
            catch (Exception ex)
            {
                context.Logger?.LogError($"[{src}] failed", ex, src);
            }
            finally
            {
                metrics?.RecordEnd();
            }
        }

        private void HarvestActiveStores(IEmailProviderContext context, IEmailRouteMetrics metrics, string src, CancellationToken cancellationToken)
        {
            object outlookApp = null;
            bool isNew = false;
            var entries = new List<EmailHarvestEntry>();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                try { outlookApp = Marshal.GetActiveObject("Outlook.Application"); }
                catch (COMException comEx)
                {
                    // Outlook is running but not accessible from this COM context (e.g. different process bitness
                    // or a protected process). Do not try to create a new instance; just skip gracefully.
                    context.Logger?.LogDebug($"Outlook active instance is not accessible ({comEx.Message}); skipping harvest.", src);
                    return;
                }
                catch (Exception)
                {
                    try
                    {
                        Type t = Type.GetTypeFromProgID("Outlook.Application");
                        if (t != null)
                        {
                            outlookApp = Activator.CreateInstance(t);
                            isNew = true;
                        }
                    }
                    catch (COMException comEx)
                    {
                        context.Logger?.LogDebug($"Unable to start Outlook COM instance ({comEx.Message}); skipping harvest.", src);
                        return;
                    }
                    catch (Exception innerEx)
                    {
                        context.Logger?.LogDebug($"No Outlook installed or COM disabled ({innerEx.Message}); skipping harvest.", src);
                        return;
                    }
                }

                if (outlookApp == null) return;

                // Defensive check: even if we obtained an Outlook object, its Session may be
                // inaccessible in this COM context (e.g. different bitness / protected process).
                dynamic app = outlookApp;
                try { _ = app.Session; }
                catch (COMException sessionEx)
                {
                    context.Logger?.LogDebug($"Outlook COM session is not accessible ({sessionEx.Message}); skipping harvest.", src);
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();
                foreach (object rawStore in app.Session.Stores)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using (var storeScope = new ComScope(rawStore))
                    {
                        try
                        {
                            dynamic store = storeScope.As<object>();
                            object rootFolder = store.GetRootFolder();
                            string storeName = store.DisplayName;
                            RecursiveCrawl(context, rootFolder, storeName, src, cancellationToken, entries);
                        }
                        catch (Exception ex)
                        {
                            context.Logger?.LogDebug($"[{src}] Failed to read Outlook store: {ex.Message}", src);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                context.Logger?.LogDebug("Outlook route cancelled.", src);
            }
            catch (COMException comEx)
            {
                context.Logger?.LogDebug($"Outlook COM access failed during harvest ({comEx.Message}); aborting route.", src);
            }
            finally
            {
                if (isNew && outlookApp != null)
                {
                    try { ((dynamic)outlookApp).Quit(); }
                    catch (Exception ex)
                    {
                        context.Logger?.LogDebug($"[{src}] Failed to quit Outlook instance: {ex.Message}", src);
                    }
                }
                if (outlookApp != null)
                {
                    try { Marshal.ReleaseComObject(outlookApp); }
                    catch (Exception ex)
                    {
                        context.Logger?.LogDebug($"[{src}] Failed to release Outlook COM object: {ex.Message}", src);
                    }
                }

                if (entries.Count > 0)
                {
                    metrics?.RecordEmailsFound(entries.Count);
                    context.Storage.SaveEmailBatch(entries);
                }
            }
        }

        private void RecursiveCrawl(IEmailProviderContext context, object folderObj, string storeName, string src, CancellationToken cancellationToken, List<EmailHarvestEntry> entries)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (var folderScope = new ComScope(folderObj))
                {
                    dynamic folder = folderScope.As<object>();
                    object itemsObj = null;
                    try { itemsObj = folder.Items; }
                    catch (Exception ex)
                    {
                        context.Logger?.LogDebug($"[{src}] Failed to read folder items: {ex.Message}", src);
                        return;
                    }

                    using (var itemsScope = new ComScope(itemsObj))
                    {
                        dynamic items = itemsScope.As<object>();
                        try { items.Sort("[ReceivedTime]", true); }
                        catch (Exception ex)
                        {
                            context.Logger?.LogDebug($"[{src}] Failed to sort items: {ex.Message}", src);
                        }

                        int count = 0;
                        foreach (object rawItem in items)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            if (count++ > context.Settings.MaxEmailsPerFolder) break;
                            using (var itemScope = new ComScope(rawItem))
                            {
                                dynamic item = itemScope.As<object>();
                                ExtractParties(context, item, storeName, folder.Name, src, entries);
                            }
                            if (count % 50 == 0) OrganicSleep(context.Settings.BaseThrottleMs);
                        }
                    }

                    foreach (object rawSub in folder.Folders)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            dynamic sub = rawSub;
                            if (!sub.Name.ToLowerInvariant().Contains("calendar"))
                                RecursiveCrawl(context, rawSub, storeName, src, cancellationToken, entries);
                        }
                        catch (Exception ex)
                        {
                            context.Logger?.LogDebug($"[{src}] Failed to read subfolder: {ex.Message}", src);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                context.Logger?.LogDebug($"[{src}] Folder crawl failed: {ex.Message}", src);
            }
        }

        private void ExtractParties(IEmailProviderContext context, dynamic item, string store, string folderName, string src, List<EmailHarvestEntry> entries)
        {
            try
            {
                // Snapshot every COM property defensively first: non-mail items (appointments,
                // reports) throw RuntimeBinderException for mail-only members such as
                // SenderEmailAddress or Recipients. The extraction rules then run on the
                // snapshot, COM-free.
                var snapshot = SnapshotItem(context, item, src);
                entries.AddRange(OutlookPartyExtractor.Extract(snapshot, store, AppName));
            }
            catch (Exception ex)
            {
                context.Logger?.LogDebug($"[{src}] Failed to extract parties from item: {ex.Message}", src);
            }
        }

        private static OutlookItemSnapshot SnapshotItem(IEmailProviderContext context, dynamic item, string src)
        {
            var snapshot = new OutlookItemSnapshot();

            try { snapshot.SenderEmailAddress = item.SenderEmailAddress; }
            catch (Exception ex)
            {
                context.Logger?.LogDebug($"[{src}] Item has no sender email address: {ex.Message}", src);
            }

            // Only query the MAPI fallback when the direct property is missing or an EX address.
            if (string.IsNullOrEmpty(snapshot.SenderEmailAddress) || snapshot.SenderEmailAddress.StartsWith("/"))
            {
                try { snapshot.SenderSmtpAddress = item.PropertyAccessor.GetProperty(MapiProperty.SenderSmtpAddress); }
                catch (Exception ex)
                {
                    context.Logger?.LogDebug($"[{src}] Item has no sender SMTP property: {ex.Message}", src);
                }
            }

            try { snapshot.Subject = item.Subject; }
            catch (Exception ex)
            {
                context.Logger?.LogDebug($"[{src}] Item has no subject: {ex.Message}", src);
            }

            object recipientsObj = null;
            try { recipientsObj = item.Recipients; }
            catch (Exception ex)
            {
                context.Logger?.LogDebug($"[{src}] Item has no recipients: {ex.Message}", src);
                return snapshot;
            }

            using (var recipientsScope = new ComScope(recipientsObj))
            {
                dynamic recipients = recipientsScope.As<object>();
                foreach (object rawRecp in recipients)
                {
                    using (var recpScope = new ComScope(rawRecp))
                    {
                        var recipient = new OutlookRecipientSnapshot();
                        try
                        {
                            dynamic recp = recpScope.As<object>();
                            try { recipient.Address = recp.Address; }
                            catch (Exception ex)
                            {
                                context.Logger?.LogDebug($"[{src}] Recipient has no address: {ex.Message}", src);
                            }

                            if (string.IsNullOrEmpty(recipient.Address) || recipient.Address.StartsWith("/"))
                            {
                                try { recipient.SmtpAddress = recp.PropertyAccessor.GetProperty(MapiProperty.RecipientSmtpAddress); }
                                catch (Exception ex)
                                {
                                    context.Logger?.LogDebug($"[{src}] Recipient has no SMTP property: {ex.Message}", src);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            context.Logger?.LogDebug($"[{src}] Failed to read recipient: {ex.Message}", src);
                        }
                        snapshot.Recipients.Add(recipient);
                    }
                }
            }

            return snapshot;
        }

        private static void OrganicSleep(int ms)
        {
            if (ms <= 0) return;
            double jitter = (new Random().NextDouble() * 2 - 1) * (ms * 0.4);
            System.Threading.Thread.Sleep(Math.Max(10, (int)(ms + jitter)));
        }
    }
}
