using System;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// [ConfigKey] is the one source of a config tab's key columns (C1 of #706, #701): TsvParser fails a fetch
    /// whose header lacks one. These pin each mark to the entity's own Validate(), which raises Critical when
    /// that cell is empty, so the mark and the rule cannot drift apart.
    /// </summary>
    public class ConfigKeyAttributeTests
    {
        public static TheoryData<Type, string> Keys()
        {
            var data = new TheoryData<Type, string>();
            foreach (var t in Entities)
                foreach (var p in KeyProps(t))
                    data.Add(t, p.Name);
            return data;
        }

        private static readonly Type[] Entities =
        {
            typeof(TableDefinitionEntity), typeof(SchemaRuleEntity), typeof(DataSourceEntity),
            typeof(DataMapEntity), typeof(ExportViewEntity), typeof(RibbonControlEntity),
            typeof(RegionEntity)
        };

        private static PropertyInfo[] KeyProps(Type t) =>
            t.GetProperties().Where(p => p.GetCustomAttribute<ConfigKeyAttribute>() != null).ToArray();

        [Fact]
        public void Every_config_entity_has_a_key_column()
        {
            Assert.All(Entities, t => Assert.NotEmpty(KeyProps(t)));
        }

        [Theory]
        [MemberData(nameof(Keys))]
        public void A_key_column_left_empty_is_critical_in_validate(Type entity, string key)
        {
            var obj = (IValidatableEntity)Activator.CreateInstance(entity);
            foreach (var p in KeyProps(entity)) p.SetValue(obj, "K");
            entity.GetProperty(key).SetValue(obj, "");

            Assert.Contains(obj.Validate(), r => r.Severity == ValidationSeverity.Critical && r.FieldName == key);
        }

        [Fact]
        public void A_real_tab_without_its_key_column_fails_the_fetch()
        {
            var r = TsvParser.Parse<DataSourceEntity>("SOURCE_KEY\tSOURCE_URI\nS1\thttps://x");
            Assert.True(r.FetchFailed);
            Assert.Contains("TARGET_ENTITY_KEY", r.FailReason);
        }

        [Fact]
        public void An_optional_link_column_missing_is_only_a_finding()
        {
            // DataSource.PROFILE_KEY is Fail, not Critical, and a blank means "auto": not a key here.
            var r = TsvParser.Parse<DataSourceEntity>("SOURCE_KEY\tTARGET_ENTITY_KEY\nS1\tT_A");
            Assert.False(r.FetchFailed);
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgColumnMissing && e.RawValue == "PROFILE_KEY");
        }
    }
}
