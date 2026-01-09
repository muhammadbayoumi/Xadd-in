using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core.Registry
{
    /// <summary>
    /// واجهة السجل المركزي لبيانات المنظومة.
    /// </summary>
    public interface IMetadataRegistry
    {
        void Register(TableMetadataContext context);
        void RegisterRange(IEnumerable<TableMetadataContext> contexts);
        TableMetadataContext GetRequired(string entityKey);
        bool TryGet(string entityKey, out TableMetadataContext context);
        IReadOnlyList<TableMetadataContext> GetAll();
        void Clear();
        event EventHandler RegistryChanged;
    }

    /// <summary>
    /// [THE VAULT]: المستودع المركزي الآمن لجميع سياقات الجداول في الذاكرة.
    /// يتميز بالأداء العالي جداً في القراءة (O(1)) مع حماية كاملة ضد تضارب البيانات.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public sealed class MetadataRegistry : IMetadataRegistry, IDisposable
    {
        private readonly Dictionary<string, TableMetadataContext> _storage;
        private readonly ILoggerService _logger;
        private readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();

        // ذاكرة مؤقتة للقوائم المرتبة لضمان سرعة استجابة واجهة المستخدم (UI)
        private IReadOnlyList<TableMetadataContext> _cachedSortedList;

        public event EventHandler RegistryChanged;
        private const string SourceName = "MetadataRegistry";

        public MetadataRegistry(ILoggerService logger)
        {
            if (logger == null) throw new ArgumentNullException("logger");
            _logger = logger;
            _storage = new Dictionary<string, TableMetadataContext>(StringComparer.OrdinalIgnoreCase);
        }

        // ==============================================================================
        // SECTION 1: READ OPERATIONS (سرعة قصوى في الوصول للبيانات)
        // ==============================================================================

        public bool TryGet(string entityKey, out TableMetadataContext context)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
            {
                context = null;
                return false;
            }

            _lock.EnterReadLock();
            try
            {
                return _storage.TryGetValue(entityKey, out context);
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        public TableMetadataContext GetRequired(string entityKey)
        {
            TableMetadataContext context;
            if (TryGet(entityKey, out context) && context != null)
            {
                return context;
            }

            string msg = string.Format("Critical Metadata Missing: '{0}'. System integrity might be compromised.", entityKey);
            _logger.LogCritical(msg, null, SourceName);
            throw new KeyNotFoundException(msg);
        }

        public IReadOnlyList<TableMetadataContext> GetAll()
        {
            _lock.EnterUpgradeableReadLock();
            try
            {
                if (_cachedSortedList != null) return _cachedSortedList;

                _lock.EnterWriteLock();
                try
                {
                    if (_cachedSortedList != null) return _cachedSortedList;

                    // الترتيب بناءً على الـ UI_ORDER المحدد في الجداول
                    _cachedSortedList = _storage.Values
                        .Where(ctx => ctx != null && ctx.Definition != null)
                        .OrderBy(ctx => ctx.Definition.UiOrder)
                        .ThenBy(ctx => ctx.DisplayName)
                        .ToList();

                    return _cachedSortedList;
                }
                finally
                {
                    _lock.ExitWriteLock();
                }
            }
            finally
            {
                _lock.ExitUpgradeableReadLock();
            }
        }

        // ==============================================================================
        // SECTION 2: WRITE OPERATIONS (إدارة التحديثات)
        // ==============================================================================

        public void Register(TableMetadataContext context)
        {
            if (context == null || string.IsNullOrWhiteSpace(context.EntityKey))
            {
                _logger.LogWarning("Attempted to register an invalid or null MetadataContext.", SourceName);
                return;
            }

            _lock.EnterWriteLock();
            try
            {
                _storage[context.EntityKey] = context;
                _cachedSortedList = null; // إفراغ الكاش
            }
            finally
            {
                _lock.ExitWriteLock();
            }

            RaiseRegistryChanged();
        }

        public void RegisterRange(IEnumerable<TableMetadataContext> contexts)
        {
            if (contexts == null) return;

            List<TableMetadataContext> list = contexts.ToList();
            if (list.Count == 0) return;

            bool isUpdated = false;
            _lock.EnterWriteLock();
            try
            {
                foreach (TableMetadataContext ctx in list)
                {
                    if (ctx != null && !string.IsNullOrWhiteSpace(ctx.EntityKey))
                    {
                        _storage[ctx.EntityKey] = ctx;
                        isUpdated = true;
                    }
                }

                if (isUpdated) _cachedSortedList = null;
            }
            finally
            {
                _lock.ExitWriteLock();
            }

            if (isUpdated) RaiseRegistryChanged();
        }

        public void Clear()
        {
            _lock.EnterWriteLock();
            try
            {
                _storage.Clear();
                _cachedSortedList = null;
            }
            finally
            {
                _lock.ExitWriteLock();
            }

            RaiseRegistryChanged();
        }

        // ==============================================================================
        // SECTION 3: NOTIFICATIONS & DISPOSAL
        // ==============================================================================

        private void RaiseRegistryChanged()
        {
            EventHandler handler = RegistryChanged;
            if (handler == null) return;

            // تنفيذ الحدث في خيط منفصل (ThreadPool) لضمان عدم تعطيل المحرك الأساسي
            ThreadPool.QueueUserWorkItem(new WaitCallback(delegate
            {
                try { handler(this, EventArgs.Empty); }
                catch (Exception ex) { _logger.LogError("Registry event subscriber failed.", ex, SourceName); }
            }));
        }

        public void Dispose()
        {
            if (_lock != null)
            {
                _lock.Dispose();
            }
        }
    }
}