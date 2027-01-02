using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>Per-output availability from Issues and left-out outputs.</summary>
    public class AvailabilityTests
    {
        private static readonly OutputKind[] AllKinds =
        {
            OutputKind.RoadAxis,
            OutputKind.Profile,
            OutputKind.RoadSurface,
            OutputKind.AxisOffsets,
            OutputKind.Editing,
            OutputKind.Calculation,
        };

        private static readonly Issue[] NoIssues = new Issue[0];
        private static readonly OutputKey[] NoLeftOut = new OutputKey[0];

        private static Issue RoadAxisNoElementsError()
        {
            return Assert.Single(HorizontalAlignment.Build(Start(), new HorizontalElement[0]).Issues);
        }

        private static Issue RoadAxisTurnError()
        {
            var arc = new HorizontalElement(ElementKind.Arc, 1000.0, 1.0, 1.0, SourceRef.None);
            return Assert.Single(HorizontalAlignment.Build(Start(), new[] { arc }).Issues);
        }

        private static Issue RoadAxisStraightWarning()
        {
            var straight = new HorizontalElement(ElementKind.Straight, 100.0, 0.01, 0.01, SourceRef.None);
            return Assert.Single(HorizontalAlignment.Build(Start(), new[] { straight }).Issues);
        }

        private static Issue AxisOffsetsError(string name)
        {
            return Assert.Single(SecondaryAxis.Build(name, new OffsetRow[0]).Issues);
        }

        private static Issue ProfileTooFewPvisError()
        {
            return Assert.Single(BuildProfile().Issues);
        }

        [Fact]
        public void No_issues_and_nothing_left_out_makes_every_kind_available()
        {
            var availability = Availability.Of(NoIssues, NoLeftOut);

            foreach (OutputKind kind in AllKinds)
            {
                Assert.True(availability.IsAvailable(kind, null));
                IReadOnlyList<Issue> blockers = availability.BlockedBy(kind, null);
                Assert.NotNull(blockers);
                Assert.Empty(blockers);
            }
        }

        [Fact]
        public void A_warning_alone_leaves_RoadAxis_available()
        {
            Issue warning = RoadAxisStraightWarning();
            Assert.Equal("H-02", warning.RuleId);
            Assert.Equal(IssueSeverity.Warning, warning.Severity);

            var availability = Availability.Of(new[] { warning }, NoLeftOut);

            Assert.True(availability.IsAvailable(OutputKind.RoadAxis, null));
            Assert.Empty(availability.BlockedBy(OutputKind.RoadAxis, null));
        }

        [Fact]
        public void One_error_on_RoadAxis_blocks_only_RoadAxis()
        {
            Issue h06 = RoadAxisNoElementsError();
            Assert.Equal("H-06", h06.RuleId);

            var availability = Availability.Of(new[] { h06 }, NoLeftOut);

            Assert.False(availability.IsAvailable(OutputKind.RoadAxis, null));
            Assert.Same(h06, Assert.Single(availability.BlockedBy(OutputKind.RoadAxis, null)));
            foreach (OutputKind other in AllKinds.Where(k => k != OutputKind.RoadAxis))
            {
                Assert.True(availability.IsAvailable(other, null));
                Assert.Empty(availability.BlockedBy(other, null));
            }
        }

        [Fact]
        public void One_error_on_Profile_blocks_Profile_and_leaves_RoadAxis_available()
        {
            Issue v07 = ProfileTooFewPvisError();
            Assert.Equal("V-07", v07.RuleId);

            var availability = Availability.Of(new[] { v07 }, NoLeftOut);

            Assert.False(availability.IsAvailable(OutputKind.Profile, null));
            Assert.Same(v07, Assert.Single(availability.BlockedBy(OutputKind.Profile, null)));
            Assert.True(availability.IsAvailable(OutputKind.RoadAxis, null));
        }

        [Fact]
        public void Subject_error_blocks_only_the_exact_ordinal_subject()
        {
            Issue a01 = AxisOffsetsError("A1");
            Assert.Equal("A-01", a01.RuleId);

            var availability = Availability.Of(new[] { a01 }, NoLeftOut);

            Assert.False(availability.IsAvailable(OutputKind.AxisOffsets, "A1"));
            Assert.Same(a01, Assert.Single(availability.BlockedBy(OutputKind.AxisOffsets, "A1")));
            Assert.True(availability.IsAvailable(OutputKind.AxisOffsets, "A2"));
            Assert.True(availability.IsAvailable(OutputKind.AxisOffsets, "a1"));
            Assert.True(availability.IsAvailable(OutputKind.AxisOffsets, null));
        }

        [Fact]
        public void BlockedBy_returns_errors_in_the_order_of_issues()
        {
            Issue h06 = RoadAxisNoElementsError();
            Issue c04 = RoadAxisTurnError();
            Assert.Equal("C-04", c04.RuleId);

            var firstOrder = Availability.Of(new[] { h06, c04 }, NoLeftOut);
            var swappedOrder = Availability.Of(new[] { c04, h06 }, NoLeftOut);

            Assert.Equal(new[] { h06, c04 }, firstOrder.BlockedBy(OutputKind.RoadAxis, null));
            Assert.Equal(new[] { c04, h06 }, swappedOrder.BlockedBy(OutputKind.RoadAxis, null));
        }

        [Fact]
        public void BlockedBy_lists_an_error_given_twice_once_and_its_list_cannot_be_changed()
        {
            Issue h06 = RoadAxisNoElementsError();

            IReadOnlyList<Issue> blockers = Availability.Of(new[] { h06, h06 }, NoLeftOut).BlockedBy(OutputKind.RoadAxis, null);

            Assert.Same(h06, Assert.Single(blockers));
            Assert.Throws<NotSupportedException>(() => ((IList<Issue>)blockers).Add(h06));
        }

        [Fact]
        public void Left_out_RoadAxis_is_unavailable_with_empty_blockers_and_other_kinds_available()
        {
            var availability = Availability.Of(NoIssues, new[] { new OutputKey(OutputKind.RoadAxis, null) });

            Assert.False(availability.IsAvailable(OutputKind.RoadAxis, null));
            Assert.Empty(availability.BlockedBy(OutputKind.RoadAxis, null));
            foreach (OutputKind other in AllKinds.Where(k => k != OutputKind.RoadAxis))
                Assert.True(availability.IsAvailable(other, null));
        }

        [Fact]
        public void Left_out_subject_matches_exactly_and_ordinally()
        {
            var availability = Availability.Of(NoIssues, new[] { new OutputKey(OutputKind.AxisOffsets, "A1") });

            Assert.False(availability.IsAvailable(OutputKind.AxisOffsets, "A1"));
            Assert.True(availability.IsAvailable(OutputKind.AxisOffsets, "a1"));
            Assert.True(availability.IsAvailable(OutputKind.AxisOffsets, null));
        }

        [Fact]
        public void Left_out_and_blocked_RoadAxis_is_unavailable_and_lists_the_error_once()
        {
            Issue h06 = RoadAxisNoElementsError();

            var availability = Availability.Of(new[] { h06 }, new[] { new OutputKey(OutputKind.RoadAxis, null) });

            Assert.False(availability.IsAvailable(OutputKind.RoadAxis, null));
            Assert.Same(h06, Assert.Single(availability.BlockedBy(OutputKind.RoadAxis, null)));
        }

        [Fact]
        public void Clearing_input_lists_after_Of_does_not_change_answers()
        {
            Issue h06 = RoadAxisNoElementsError();
            var issues = new List<Issue> { h06 };
            var leftOut = new List<OutputKey> { new OutputKey(OutputKind.Profile, null) };

            var availability = Availability.Of(issues, leftOut);
            issues.Clear();
            leftOut.Clear();

            Assert.False(availability.IsAvailable(OutputKind.RoadAxis, null));
            Assert.Same(h06, Assert.Single(availability.BlockedBy(OutputKind.RoadAxis, null)));
            Assert.False(availability.IsAvailable(OutputKind.Profile, null));
            Assert.Empty(availability.BlockedBy(OutputKind.Profile, null));
        }

        [Fact]
        public void Programming_errors_throw_with_expected_parameter_names()
        {
            var availability = Availability.Of(NoIssues, NoLeftOut);

            Assert.Equal("issues", Assert.Throws<ArgumentNullException>(() => Availability.Of(null, NoLeftOut)).ParamName);
            Assert.Equal("leftOut", Assert.Throws<ArgumentNullException>(() => Availability.Of(NoIssues, null)).ParamName);
            Assert.Equal("issues", Assert.Throws<ArgumentException>(() => Availability.Of(new Issue[] { null }, NoLeftOut)).ParamName);
            Assert.Equal("kind", Assert.Throws<ArgumentOutOfRangeException>(() => availability.IsAvailable((OutputKind)99, null)).ParamName);
            Assert.Equal("kind", Assert.Throws<ArgumentOutOfRangeException>(() => availability.BlockedBy((OutputKind)99, null)).ParamName);
        }
    }
}
