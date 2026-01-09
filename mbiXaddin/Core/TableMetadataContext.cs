using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Core.Entities
{
    /// <summary>
    /// [THE MASTER CONTEXT]: الحاوية الذكية التي تجمع تعريف الجدول، قواعده، مصادره، وخرائطه.
    /// تعمل بنظام الـ Lazy Loading لضمان استهلاك أدنى للذاكرة وأعلى سرعة في البحث.
    /// متوافق تماماً مع C# 7.3.
    /// </summary>
    public class TableMetadataContext
    {
        // ==============================================================================
        // SECTION 1: CORE DATA (القواعد والتعريفات)
        // ==============================================================================

        public TableDefinitionEntity Definition { get; private set; }

        // قوائم القراءة فقط (لضمان سلامة البيانات)
        public IReadOnlyList<SchemaRuleEntity> Columns { get; private set; }
        public IReadOnlyList<DataSourceEntity> AvailableSources { get; private set; }
        public IReadOnlyList<DataMapEntity> Mappings { get; private set; }

        // الخرائط السريعة (تُبنى عند الطلب فقط لتحسين الأداء)
        private readonly Lazy<Dictionary<string, SchemaRuleEntity>> _columnLookup;
        private readonly Lazy<Dictionary<string, DataMapEntity>> _mappingLookup;
        private readonly Lazy<List<DataMapEntity>> _headerMappings;

        // حالة الجدول في قاعدة البيانات المحلية
        public bool IsPhysicalTableCreated { get; set; }

        // ==============================================================================
        // SECTION 2: CONSTRUCTOR (بناء السياق المتكامل)
        // ==============================================================================

        public TableMetadataContext(
            TableDefinitionEntity definition,
            IEnumerable<SchemaRuleEntity> columns,
            IEnumerable<DataSourceEntity> sources,
            IEnumerable<DataMapEntity> mappings)
        {
            if (definition == null) throw new ArgumentNullException("definition");
            Definition = definition;

            // ترتيب الأعمدة بناءً على الحقل البرمجي ORDINAL_POS
            this.Columns = columns != null
                ? columns.OrderBy(c => c.OrdinalPosition).ToList()
                : new List<SchemaRuleEntity>();

            this.AvailableSources = sources != null
                ? sources.ToList()
                : new List<DataSourceEntity>();

            this.Mappings = mappings != null
                ? mappings.ToList()
                : new List<DataMapEntity>();

            // 1. خريطة الأعمدة (O(1) Access)
            _columnLookup = new Lazy<Dictionary<string, SchemaRuleEntity>>(() =>
                this.Columns.ToDictionary(c => c.AttributeKey, c => c, StringComparer.OrdinalIgnoreCase));

            // 2. خريطة الربط مع المصادر الخارجية (Header-to-Internal Mapping)
            _mappingLookup = new Lazy<Dictionary<string, DataMapEntity>>(() =>
            {
                Dictionary<string, DataMapEntity> dict = new Dictionary<string, DataMapEntity>(StringComparer.OrdinalIgnoreCase);
                foreach (DataMapEntity map in this.Mappings)
                {
                    if (map.SourceType == MapSourceType.Header && !string.IsNullOrWhiteSpace(map.SourceExpression))
                    {
                        string key = map.SourceExpression.Trim();
                        if (!dict.ContainsKey(key)) dict[key] = map;
                    }
                }
                return dict;
            });

            // 3. قائمة التحويلات الخاصة بالأعمدة (ETL Pipeline)
            _headerMappings = new Lazy<List<DataMapEntity>>(() =>
                this.Mappings.Where(m => m.SourceType == MapSourceType.Header).ToList());
        }

        // ==============================================================================
        // SECTION 3: SHORTCUTS (اختصارات الوصول السريع)
        // ==============================================================================

        public string EntityKey { get { return Definition.EntityKey; } }
        public string DisplayName { get { return Definition.DisplayName; } }
        public UpdateStrategy Strategy { get { return Definition.StorageStrategy; } }
        public bool IsActive { get { return Definition.IsActive; } }

        // ==============================================================================
        // SECTION 4: ENGINE LOGIC (العمليات الذكية للمحرك)
        // ==============================================================================

        public SchemaRuleEntity GetColumn(string attributeKey)
        {
            if (string.IsNullOrWhiteSpace(attributeKey)) return null;
            SchemaRuleEntity column;
            if (_columnLookup.Value.TryGetValue(attributeKey, out column))
            {
                return column;
            }
            return null;
        }

        public SchemaRuleEntity GetPrimaryKey()
        {
            return Columns.FirstOrDefault(c => c.IsPrimaryKey);
        }

        public DataMapEntity GetMappingByHeader(string fileHeader)
        {
            if (string.IsNullOrWhiteSpace(fileHeader)) return null;
            DataMapEntity map;
            if (_mappingLookup.Value.TryGetValue(fileHeader.Trim(), out map))
            {
                return map;
            }
            return null;
        }

        public DataSourceEntity GetBestSource()
        {
            return AvailableSources
                .Where(s => s.IsActive && SecurityContext.CanSyncSource(s.RequiredTier, s.RegionCode ?? "GLOBAL", s.IsActive))
                .OrderBy(s => s.Context.Priority)
                .FirstOrDefault();
        }

        // ==============================================================================
        // SECTION 5: INTEGRITY & HEALTH (فحص سلامة البيانات)
        // ==============================================================================

        public List<string> ValidateIntegrity()
        {
            List<string> errors = new List<string>();

            // 1. فحص تكرار الأعمدة
            var duplicateCols = Columns.GroupBy(c => c.AttributeKey).Where(g => g.Count() > 1);
            foreach (var dup in duplicateCols)
            {
                errors.Add(string.Format("FATAL: Duplicate AttributeKey '{0}' in table '{1}'.", dup.Key, EntityKey));
            }

            // 2. فحص الخرائط الضائعة
            foreach (DataMapEntity map in Mappings)
            {
                if (!_columnLookup.Value.ContainsKey(map.TargetAttributeKey))
                {
                    errors.Add(string.Format("ERROR: Mapping targets unknown column '{0}' in table '{1}'.", map.TargetAttributeKey, EntityKey));
                }
            }

            // 3. فحص استراتيجية التخزين
            if (Strategy == UpdateStrategy.MergeUpsert && GetPrimaryKey() == null)
            {
                errors.Add(string.Format("CRITICAL: Table '{0}' uses MergeUpsert but has NO Primary Key defined.", EntityKey));
            }

            return errors;
        }

        public override string ToString()
        {
            return string.Format("{0} [{1}] - {2} Columns", DisplayName, EntityKey, Columns.Count);
        }
    }
}