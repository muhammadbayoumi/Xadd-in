using System.Collections.Generic;
using Xunit;
using mbiXaddin.Infrastructure.Services;
using CF = mbiXaddin.Infrastructure.Services.DecisionFingerprint.ColumnFacet;
using MF = mbiXaddin.Infrastructure.Services.DecisionFingerprint.MapFacet;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the v2 data-decision fingerprint (defect #5). The invariant: ANY change
    /// to a source's data-determining inputs (source fields, mappings, transforms, columns, order, format,
    /// logic, semantic role, storage strategy) MUST flip the hash — while order of enumeration (columns,
    /// maps) must NOT. Length-prefixing must make "A"+"B" and "AB"+"" distinct, and null/""/"0" distinct.
    /// </summary>
    public class DecisionFingerprintTests
    {
        // ── Baselines ──────────────────────────────────────────────
        private static CF Col() => new CF
        {
            AttributeKey = "PRICE",
            DataType = "NUMBER",
            OrdinalPos = 1,
            IsPk = false,
            IsMandatory = true,
            IsVisible = true,
            IsVirtual = false,
            LicenseTier = "Free",
            SemanticRole = "PRICE",
            DisplayHeader = "Unit Price",
            UxConfigRaw = "{\"fmt\":\"#,##0.00\"}",
            LogicConfigRaw = null
        };

        private static MF Map() => new MF
        {
            TargetAttributeKey = "PRICE",
            SourceType = "Column",
            MatchMode = "Exact",
            SourceExpression = "Unit Price",
            TransformChain = null
        };

        private static string Ctx(params CF[] cols) =>
            DecisionFingerprint.ContextStableHash("MergeUpsert", cols);

        private static string Build(string ctx, params MF[] maps) =>
            DecisionFingerprint.Build(
                versionTag: "2025-03", isActive: true, sourceRegion: "SA", minLicense: "Free",
                profileKey: "KSA_2025", sourceUri: "https://x/tsv", skipRows: 1,
                contextStableHash: ctx, maps: maps);

        // ── Format / determinism ───────────────────────────────────
        [Fact]
        public void Build_IsPrefixedV2()
        {
            Assert.StartsWith("v2:", Build(Ctx(Col()), Map()));
        }

        [Fact]
        public void Build_IsDeterministic()
        {
            Assert.Equal(Build(Ctx(Col()), Map()), Build(Ctx(Col()), Map()));
        }

        [Fact]
        public void MapOrder_DoesNotAffectHash()
        {
            var a = Map();
            var b = new MF { TargetAttributeKey = "QTY", SourceType = "Column", MatchMode = "Exact", SourceExpression = "Quantity", TransformChain = null };
            Assert.Equal(Build(Ctx(Col()), a, b), Build(Ctx(Col()), b, a));
        }

        [Fact]
        public void ColumnOrder_DoesNotAffectContextHash()
        {
            var a = Col();
            var b = new CF { AttributeKey = "QTY", DataType = "NUMBER", OrdinalPos = 2, LicenseTier = "Free", SemanticRole = "NONE" };
            Assert.Equal(Ctx(a, b), Ctx(b, a));
        }

        // ── Per-source sensitivity ─────────────────────────────────
        [Fact]
        public void VersionTag_Change_FlipsHash()
        {
            string baseH = Build(Ctx(Col()), Map());
            string other = DecisionFingerprint.Build("2025-04", true, "SA", "Free", "KSA_2025", "https://x/tsv", 1, Ctx(Col()), new[] { Map() });
            Assert.NotEqual(baseH, other);
        }

        [Fact]
        public void NullEmptyZeroVersion_AreAllDistinct()
        {
            string ctx = Ctx(Col());
            string vNull = DecisionFingerprint.Build(null, true, "SA", "Free", "P", "u", 0, ctx, null);
            string vEmpty = DecisionFingerprint.Build("", true, "SA", "Free", "P", "u", 0, ctx, null);
            string vZero = DecisionFingerprint.Build("0", true, "SA", "Free", "P", "u", 0, ctx, null);
            Assert.NotEqual(vNull, vEmpty);
            Assert.NotEqual(vNull, vZero);
            Assert.NotEqual(vEmpty, vZero);
        }

        [Theory]
        [InlineData("region")]
        [InlineData("license")]
        [InlineData("profile")]
        [InlineData("uri")]
        [InlineData("skiprows")]
        [InlineData("active")]
        public void EachSourceField_Change_FlipsHash(string which)
        {
            string ctx = Ctx(Col());
            string baseH = DecisionFingerprint.Build("v", true, "SA", "Free", "P", "u", 1, ctx, null);
            string mod = DecisionFingerprint.Build(
                "v",
                which == "active" ? false : true,
                which == "region" ? "EG" : "SA",
                which == "license" ? "Premium" : "Free",
                which == "profile" ? "P2" : "P",
                which == "uri" ? "u2" : "u",
                which == "skiprows" ? 2 : 1,
                ctx, null);
            Assert.NotEqual(baseH, mod);
        }

        [Fact]
        public void RegionCasing_IsNormalized()
        {
            string ctx = Ctx(Col());
            string lower = DecisionFingerprint.Build("v", true, "sa", "Free", "P", "u", 0, ctx, null);
            string upper = DecisionFingerprint.Build("v", true, " SA ", "Free", "P", "u", 0, ctx, null);
            Assert.Equal(lower, upper);
        }

        // ── Collision guard (length-prefixing) ─────────────────────
        [Fact]
        public void AdjacentFields_DoNotCollide()
        {
            string ctx = Ctx(Col());
            // profile "A" + uri "B"  must differ from  profile "AB" + uri ""
            string split = DecisionFingerprint.Build("v", true, "SA", "Free", "A", "B", 0, ctx, null);
            string merged = DecisionFingerprint.Build("v", true, "SA", "Free", "AB", "", 0, ctx, null);
            Assert.NotEqual(split, merged);
        }

        // ── Column-facet sensitivity ───────────────────────────────
        [Theory]
        [InlineData("type")]
        [InlineData("ordinal")]
        [InlineData("pk")]
        [InlineData("mandatory")]
        [InlineData("visible")]
        [InlineData("virtual")]
        [InlineData("tier")]
        [InlineData("role")]
        [InlineData("header")]
        [InlineData("ux")]
        [InlineData("logic")]
        public void EachColumnField_Change_FlipsContextHash(string which)
        {
            string baseH = Ctx(Col());
            var c = Col();
            switch (which)
            {
                case "type": c.DataType = "TEXT"; break;
                case "ordinal": c.OrdinalPos = 9; break;
                case "pk": c.IsPk = true; break;
                case "mandatory": c.IsMandatory = false; break;
                case "visible": c.IsVisible = false; break;
                case "virtual": c.IsVirtual = true; break;
                case "tier": c.LicenseTier = "Premium"; break;
                case "role": c.SemanticRole = "NONE"; break;
                case "header": c.DisplayHeader = "Price"; break;
                case "ux": c.UxConfigRaw = "{\"fmt\":\"0\"}"; break;
                case "logic": c.LogicConfigRaw = "{\"calc\":\"x*1.15\"}"; break;
            }
            Assert.NotEqual(baseH, Ctx(c));
        }

        [Fact]
        public void StorageStrategy_Change_FlipsContextHash()
        {
            Assert.NotEqual(
                DecisionFingerprint.ContextStableHash("MergeUpsert", new[] { Col() }),
                DecisionFingerprint.ContextStableHash("ReplaceAll", new[] { Col() }));
        }

        [Fact]
        public void AddingColumn_FlipsContextHash()
        {
            var extra = new CF { AttributeKey = "TAX", DataType = "NUMBER", OrdinalPos = 3, LicenseTier = "Free", SemanticRole = "NONE" };
            Assert.NotEqual(Ctx(Col()), Ctx(Col(), extra));
        }

        // ── Map-facet sensitivity ──────────────────────────────────
        [Theory]
        [InlineData("target")]
        [InlineData("type")]
        [InlineData("match")]
        [InlineData("expr")]
        [InlineData("transform")]
        public void EachMapField_Change_FlipsHash(string which)
        {
            string ctx = Ctx(Col());
            string baseH = Build(ctx, Map());
            var m = Map();
            switch (which)
            {
                case "target": m.TargetAttributeKey = "QTY"; break;
                case "type": m.SourceType = "Formula"; break;
                case "match": m.MatchMode = "Contains"; break;
                case "expr": m.SourceExpression = "Price"; break;
                case "transform": m.TransformChain = "MUL:1.15"; break;
            }
            Assert.NotEqual(baseH, Build(ctx, m));
        }

        [Fact]
        public void AddingMapping_FlipsHash()
        {
            string ctx = Ctx(Col());
            var extra = new MF { TargetAttributeKey = "TAX", SourceType = "Formula", MatchMode = "Exact", SourceExpression = "PRICE*0.15", TransformChain = null };
            Assert.NotEqual(Build(ctx, Map()), Build(ctx, Map(), extra));
        }
    }
}
