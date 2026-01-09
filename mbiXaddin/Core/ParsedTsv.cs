using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using mbiXaddin.Core.Utils; // للوصول إلى SmartConverter و DataSanitizer

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// [DATA CONTAINER]: حاوية البيانات الناتجة عن تحليل ملفات TSV.
    /// تدعم التحويل الذكي للـ Objects والقواميس مع أداء عالٍ جداً.
    /// </summary>
    public class ParsedTsv
    {
        // -----------------------------------------------------------------------------------------------
        // 1.1 Core Data
        // -----------------------------------------------------------------------------------------------
        public List<string> Headers { get; set; }
        public List<string[]> Rows { get; set; }
        public int RowCount { get { return Rows != null ? Rows.Count : 0; } }

        // -----------------------------------------------------------------------------------------------
        // 1.2 Reflection Caches (لضمان سرعة التحويل)
        // -----------------------------------------------------------------------------------------------
        private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> _reflectionCache
            = new ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>>();

        private readonly Dictionary<Type, Dictionary<int, PropertyInfo>> _indexMapCache
            = new Dictionary<Type, Dictionary<int, PropertyInfo>>();

        public ParsedTsv()
        {
            Headers = new List<string>();
            Rows = new List<string[]>();
        }

        // =================================================================================================
        // SECTION 2: STRONGLY-TYPED MAPPING (التحويل إلى كائنات)
        // =================================================================================================

        public List<T> ConvertToList<T>() where T : new()
        {
            int count = RowCount;
            List<T> list = new List<T>(count);

            if (count == 0 || Headers == null || Headers.Count == 0)
                return list;

            Type type = typeof(T);

            // 1) بناء خريطة الخصائص (تُخزن عالمياً للأداء)
            Dictionary<string, PropertyInfo> propMap;
            if (!_reflectionCache.TryGetValue(type, out propMap))
            {
                propMap = BuildPropertyMap(type);
                _reflectionCache.TryAdd(type, propMap);
            }

            // 2) بناء خريطة الفهرس (Index) لهذا الملف تحديداً
            Dictionary<int, PropertyInfo> indexToProp;
            if (!_indexMapCache.TryGetValue(type, out indexToProp))
            {
                indexToProp = new Dictionary<int, PropertyInfo>();
                for (int i = 0; i < Headers.Count; i++)
                {
                    string header = DataSanitizer.Clean(Headers[i]);
                    PropertyInfo prop;
                    if (!string.IsNullOrEmpty(header) && propMap.TryGetValue(header, out prop))
                    {
                        indexToProp[i] = prop;
                    }
                }
                _indexMapCache[type] = indexToProp;
            }

            if (indexToProp.Count == 0) return list;

            // 3) تعبئة البيانات بسرعة
            foreach (string[] row in Rows)
            {
                if (row == null || row.Length == 0) continue;

                T item = new T();

                foreach (KeyValuePair<int, PropertyInfo> kvp in indexToProp)
                {
                    int idx = kvp.Key;
                    if (idx < row.Length)
                    {
                        SetPropertyValue(item, kvp.Value, row[idx]);
                    }
                }
                list.Add(item);
            }

            return list;
        }

        private static Dictionary<string, PropertyInfo> BuildPropertyMap(Type type)
        {
            Dictionary<string, PropertyInfo> map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);

            PropertyInfo[] props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (PropertyInfo p in props)
            {
                if (!p.CanWrite) continue;

                // دعم سمة [JsonProperty] للمطابقة مع أسماء الجداول
                object[] attributes = p.GetCustomAttributes(typeof(JsonPropertyAttribute), true);
                if (attributes.Length > 0)
                {
                    JsonPropertyAttribute attr = (JsonPropertyAttribute)attributes[0];
                    if (!string.IsNullOrWhiteSpace(attr.PropertyName))
                    {
                        map[attr.PropertyName.Trim()] = p;
                    }
                }

                // دعم الاسم البرمجي للخاصية كخيار بديل
                if (!map.ContainsKey(p.Name))
                {
                    map[p.Name] = p;
                }
            }

            return map;
        }

        private void SetPropertyValue(object item, PropertyInfo prop, string value)
        {
            string cleanValue = DataSanitizer.Clean(value);
            if (cleanValue == null) return;

            // الحصول على النوع الحقيقي (Unwrap Nullable<T>)
            Type tempType = Nullable.GetUnderlyingType(prop.PropertyType);
            Type targetType = tempType != null ? tempType : prop.PropertyType;

            // 1. المسار السريع للنصوص
            if (targetType == typeof(string))
            {
                prop.SetValue(item, cleanValue, null);
                return;
            }

            // 2. استخدام المترجم الذكي للتحويل الآمن (SmartConverter)
            object convertedValue = SmartConverter.ChangeType(cleanValue, targetType);

            if (convertedValue != null)
            {
                try { prop.SetValue(item, convertedValue, null); }
                catch { /* تجاهل أخطاء التعيين النادرة */ }
            }
        }

        // =================================================================================================
        // SECTION 3: GENERIC DICTIONARY MAPPING (التحويل إلى قاموس)
        // =================================================================================================

        public List<Dictionary<string, object>> ToDictionaryList()
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>(RowCount);
            if (Headers == null || Headers.Count == 0) return list;

            foreach (string[] row in Rows)
            {
                if (row == null || row.Length == 0) continue;

                Dictionary<string, object> dict = new Dictionary<string, object>(Headers.Count, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < Headers.Count; i++)
                {
                    if (i >= row.Length) continue;

                    string header = DataSanitizer.Clean(Headers[i]);
                    if (string.IsNullOrEmpty(header)) continue;

                    string val = DataSanitizer.Clean(row[i]);
                    if (val != null)
                    {
                        dict[header] = val;
                    }
                }
                list.Add(dict);
            }
            return list;
        }
    }

    /// <summary>
    /// [TSV PARSER]: أداة مساعدة لتحليل النصوص الخام وتحويلها إلى كائن ParsedTsv.
    /// </summary>
    public static class TsvParser
    {
        public static ParsedTsv Parse(string tsvContent)
        {
            ParsedTsv result = new ParsedTsv();
            if (string.IsNullOrWhiteSpace(tsvContent)) return result;

            using (StringReader reader = new StringReader(tsvContent))
            {
                // 1. قراءة العناوين (Header)
                string headerLine = reader.ReadLine();
                if (headerLine != null)
                {
                    string[] headers = headerLine.Split('\t');
                    foreach (string h in headers)
                    {
                        result.Headers.Add(h != null ? h.Trim() : string.Empty);
                    }
                }

                // 2. قراءة السطور (Rows)
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] cells = line.Split('\t');
                    result.Rows.Add(cells);
                }
            }
            return result;
        }
    }
}