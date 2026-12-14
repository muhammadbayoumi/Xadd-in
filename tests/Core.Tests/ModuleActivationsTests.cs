using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The session's record of the modules pressed (design 2.4.2 rule L7, guard G1a), and the stop reason for Excel
    /// closing, decided once (design 2.6.2). <c>ModuleSession</c> holds one record for the session: the start-up audit
    /// reads its ids, and shutdown reaches the module bridge only when it holds one.
    /// </summary>
    public class ModuleActivationsTests
    {
        [Fact]
        public void A_new_record_is_empty()
        {
            var record = new ModuleActivations();

            Assert.False(record.HasActivations);
            Assert.Empty(record.ActivatedIds);
        }

        [Fact]
        public void A_press_is_recorded()
        {
            var record = new ModuleActivations();

            record.Record("stationx");

            Assert.True(record.HasActivations);
            Assert.Equal(new[] { "stationx" }, record.ActivatedIds);
        }

        [Fact]
        public void Case_is_ignored()
        {
            var record = new ModuleActivations();

            record.Record("StationX");
            record.Record("stationx");

            Assert.Equal(new[] { "StationX" }, record.ActivatedIds);
        }

        [Fact]
        public void A_snapshot_stays_as_it_was_taken()
        {
            var record = new ModuleActivations();
            record.Record("stationx");

            IReadOnlyCollection<string> snapshot = record.ActivatedIds;
            record.Record("rebarx");

            Assert.Equal(new[] { "stationx" }, snapshot);
            Assert.Equal(2, record.ActivatedIds.Count);
        }

        [Fact]
        public void An_id_is_required()
        {
            var record = new ModuleActivations();

            Assert.Equal("moduleId", Assert.Throws<ArgumentException>(() => record.Record(null)).ParamName);
            Assert.Equal("moduleId", Assert.Throws<ArgumentException>(() => record.Record("")).ParamName);
            Assert.False(record.HasActivations);
        }

        [Fact]
        public void Each_record_is_its_own()
        {
            var pressed = new ModuleActivations();
            var untouched = new ModuleActivations();

            pressed.Record("stationx");

            Assert.False(untouched.HasActivations);
            Assert.Empty(untouched.ActivatedIds);
        }

        [Fact]
        public void The_stop_reason_for_Excel_closing_is_the_one_design_2_6_2_decided()
        {
            Assert.Equal("excel-shutdown", ModuleActivations.ExcelShutdown);
        }

        [Fact]
        public void The_stop_reason_is_the_one_given_or_the_one_for_Excel_closing()
        {
            Assert.Equal(ModuleActivations.ExcelShutdown, ModuleActivations.ShutdownReason(null));
            Assert.Equal(ModuleActivations.ExcelShutdown, ModuleActivations.ShutdownReason(""));
            Assert.Equal("switched-off", ModuleActivations.ShutdownReason("switched-off"));
        }

        [Fact]
        public void Presses_from_many_threads_are_all_recorded()
        {
            var record = new ModuleActivations();

            Parallel.For(0, 1000, i => record.Record("m" + (i % 10)));

            Assert.Equal(10, record.ActivatedIds.Count);
        }
    }
}
