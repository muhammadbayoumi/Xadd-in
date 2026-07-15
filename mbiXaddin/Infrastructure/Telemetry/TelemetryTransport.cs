using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using Newtonsoft.Json;
using System;
using System.Data;
using System.Data.SQLite;
using System.Threading;
using System.Threading.Tasks;

// TelemetryTransport.cs — the telemetry "how to send/persist" layer, consolidated for cohesion:
// TelemetryClient (online gate + fire-and-forget POST + payload facts) and TelemetryOutbox (durable
// SQLite store-and-forward queue). The "what/when to report" layer lives in TelemetryService.cs.

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Shared transport for all telemetry channels (DRY). Owns the online gate, the device id, the
    /// endpoint, JSON serialization, and fire-and-forget POST with swallow-and-log error handling.
    /// Each channel builds its own payload and calls <see cref="Post"/>.
    /// </summary>
    internal sealed class TelemetryClient
    {
        private const string Src = "Telemetry";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;
        private readonly string _endpointUrl = Endpoints.LicenseApiUri.AbsoluteUri;
        private readonly TelemetryOutbox _outbox;

        public TelemetryClient(IHttpClientService http, IDeviceFingerprintService device,
            IAddinState state, ILoggerService logger, LocalDbManager db)
        {
            _http = http;
            _device = device;
            _state = state;
            _logger = logger;
            _outbox = new TelemetryOutbox(db, http, state, logger, _endpointUrl);
        }

        /// <summary>True only when the add-in has confirmed connectivity.</summary>
        public bool IsOnline => _state?.Snapshot?.IsOnline == true;

        /// <summary>Anonymous, stable device identifier (hardware fingerprint hash).</summary>
        public string DeviceId => _device?.GetDeviceID();

        /// <summary>Current license tier as a string, or "Unknown".</summary>
        public string Tier => _state?.Snapshot?.User?.Tier.ToString() ?? "Unknown";

        /// <summary>Recent log lines (breadcrumb trail) for attaching to an error report.</summary>
        public string Breadcrumbs => _logger?.GetBreadcrumbs() ?? string.Empty;

        /// <summary>
        /// Fire-and-forget POST of a payload object. No-ops when offline. Never propagates an
        /// exception to the caller. The send OUTCOME is logged so it is verifiable:
        ///   - success           → Debug ("... sent OK (HTTP n)")
        ///   - server rejection  → Warning (non-2xx; PostAsync returns Fail, it does NOT throw)
        ///   - transport failure → Warning (exception)
        /// </summary>
        public void Post(object payload, string label)
        {
            if (!IsOnline) return;
            Task.Run(async () =>
            {
                try
                {
                    var resp = await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload))
                        .ConfigureAwait(false);

                    if (resp != null && resp.Success)
                        _logger?.LogDebug($"{label}: sent OK (HTTP {resp.StatusCode}).", Src);
                    else
                        _logger?.LogWarning(
                            $"{label}: server rejected the report (HTTP {resp?.StatusCode}): {resp?.ErrorMessage}",
                            Src);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"{label}: send failed: {ex.Message}", Src);
                }
            });
        }

        /// <summary>
        /// Durable send (step 2): persists the payload to the SQLite outbox first, then drains it in
        /// the background. Used by the error channel so a report survives offline/crash and is sent
        /// on a later run. The send outcome is logged per row by the outbox.
        /// </summary>
        public void PostDurable(object payload)
        {
            if (payload == null) return;
            _outbox.Enqueue(JsonConvert.SerializeObject(payload));
        }

        /// <summary>Kicks a background drain of the outbox (e.g. when connectivity returns).</summary>
        public void FlushOutbox() => _outbox.TriggerDrain();
    }

    /// <summary>
    /// Durable store-and-forward queue for telemetry (step 2). A report is persisted to SQLite
    /// FIRST, then a background drain POSTs it and deletes it on success. This is what lets an error
    /// that happened OFFLINE (or just before a crash) survive and reach the server on a later run —
    /// plain fire-and-forget HTTP would lose it. Bounded (newest N kept) and best-effort (never throws).
    /// Only the error channel uses this; usage/identity stay best-effort direct posts so high-volume
    /// usage events can never evict pending error reports.
    /// </summary>
    internal sealed class TelemetryOutbox
    {
        private const string Src = "Telemetry";
        private const string Table = "_SYS_TELEMETRY_OUTBOX";
        private const int MaxRows = 500;     // cap — drop the oldest beyond this on enqueue
        private const int MaxAttempts = 5;   // drop a row after this many server rejections
        private const int BatchSize = 20;

        private static readonly string CreateSql =
            "CREATE TABLE IF NOT EXISTS [" + Table + "] (" +
            "  ID         INTEGER PRIMARY KEY AUTOINCREMENT," +
            "  CREATED_AT TEXT NOT NULL," +
            "  PAYLOAD    TEXT NOT NULL," +
            "  ATTEMPTS   INTEGER NOT NULL DEFAULT 0" +
            ");";

        private readonly LocalDbManager _db;
        private readonly IHttpClientService _http;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;
        private readonly string _endpointUrl;

        private volatile bool _tableReady;
        private int _draining;

        public TelemetryOutbox(LocalDbManager db, IHttpClientService http, IAddinState state,
            ILoggerService logger, string endpointUrl)
        {
            _db = db;
            _http = http;
            _state = state;
            _logger = logger;
            _endpointUrl = endpointUrl;
        }

        private bool IsOnline => _state?.Snapshot?.IsOnline == true;

        /// <summary>Persists a serialized payload, trims to the cap, and kicks a drain when online.</summary>
        public void Enqueue(string payloadJson)
        {
            if (string.IsNullOrEmpty(payloadJson) || _db == null) return;
            try
            {
                EnsureTable();
                _db.ExecuteNonQuery(
                    "INSERT INTO [" + Table + "] (CREATED_AT, PAYLOAD) VALUES (@c, @p);",
                    new SQLiteParameter("@c", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
                    new SQLiteParameter("@p", payloadJson));

                // Bound growth: keep only the newest MaxRows.
                _db.ExecuteNonQuery(
                    "DELETE FROM [" + Table + "] WHERE ID NOT IN " +
                    "(SELECT ID FROM [" + Table + "] ORDER BY ID DESC LIMIT " + MaxRows + ");");
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Telemetry outbox enqueue failed: " + ex.Message, Src);
            }

            TriggerDrain();
        }

        /// <summary>Fire-and-forget drain trigger; no-ops when offline or already draining.</summary>
        public void TriggerDrain()
        {
            if (!IsOnline) return;
            if (Interlocked.CompareExchange(ref _draining, 1, 0) != 0) return;
            Task.Run(DrainAsync);
        }

        private async Task DrainAsync()
        {
            try
            {
                EnsureTable();
                while (IsOnline)
                {
                    DataTable dt = _db.ExecuteDataTable(
                        "SELECT ID, PAYLOAD, ATTEMPTS FROM [" + Table + "] ORDER BY ID ASC LIMIT " + BatchSize + ";");
                    if (dt == null || dt.Rows.Count == 0) break;

                    int sent = 0;
                    bool stop = false;

                    foreach (DataRow row in dt.Rows)
                    {
                        if (!IsOnline) { stop = true; break; }

                        long id = Convert.ToInt64(row["ID"]);
                        string payload = row["PAYLOAD"]?.ToString();
                        int attempts = Convert.ToInt32(row["ATTEMPTS"]);

                        ApiResponse resp = null;
                        try
                        {
                            resp = await _http.PostAsync(_endpointUrl, payload).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning("Telemetry outbox send failed (id " + id + "): " + ex.Message, Src);
                            stop = true;   // transport down — keep the row, retry on the next trigger
                            break;
                        }

                        if (resp != null && resp.Success)
                        {
                            Delete(id);
                            sent++;
                            _logger?.LogDebug("Telemetry outbox: sent OK (id " + id + ", HTTP " + resp.StatusCode + ").", Src);
                        }
                        else if (attempts + 1 >= MaxAttempts)
                        {
                            Delete(id);
                            _logger?.LogWarning("Telemetry outbox: dropping id " + id + " after " + MaxAttempts +
                                " attempts (HTTP " + resp?.StatusCode + ").", Src);
                        }
                        else
                        {
                            _db.ExecuteNonQuery(
                                "UPDATE [" + Table + "] SET ATTEMPTS = @a WHERE ID = @id;",
                                new SQLiteParameter("@a", attempts + 1),
                                new SQLiteParameter("@id", id));
                            _logger?.LogWarning("Telemetry outbox: server rejected id " + id +
                                " (HTTP " + resp?.StatusCode + "); attempt " + (attempts + 1) + "/" + MaxAttempts + ".", Src);
                        }
                    }

                    // Stop if transport failed or the queue head is stuck (nothing sent this batch),
                    // so we don't spin re-selecting the same rejected rows.
                    if (stop || sent == 0) break;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Telemetry outbox drain error: " + ex.Message, Src);
            }
            finally
            {
                Interlocked.Exchange(ref _draining, 0);
            }
        }

        private void Delete(long id)
            => _db.ExecuteNonQuery("DELETE FROM [" + Table + "] WHERE ID = @id;", new SQLiteParameter("@id", id));

        private void EnsureTable()
        {
            if (_tableReady) return;
            _db.ExecuteNonQuery(CreateSql);
            _tableReady = true;
        }
    }
}
