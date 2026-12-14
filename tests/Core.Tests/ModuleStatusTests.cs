using System;
using System.Collections.Generic;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// A module's status in the add-in's state (design 2.5.6), with the retry the owner kept (#274): RetryPending says the
    /// next press tries once more, and the map of statuses is never changed in place, so a snapshot can share it.
    /// </summary>
    public class ModuleStatusTests
    {
        private static ModuleStatus Ready => new ModuleStatus(ModuleRuntimeStatus.Ready, null, false, ModuleSwitchState.Unknown, null);

        [Fact]
        public void A_module_no_press_has_reached_is_not_loaded_and_its_switch_is_unknown()
        {
            ModuleStatus initial = ModuleStatus.Initial;

            Assert.Equal(ModuleRuntimeStatus.NotLoaded, initial.Runtime);
            Assert.Null(initial.FailureReason);
            Assert.False(initial.RetryPending);
            Assert.Equal(ModuleSwitchState.Unknown, initial.Switch);
            Assert.Null(initial.SwitchReason);
        }

        [Theory]
        [InlineData(ModuleRuntimeStatus.NotLoaded)]
        [InlineData(ModuleRuntimeStatus.Loading)]
        [InlineData(ModuleRuntimeStatus.Ready)]
        [InlineData(ModuleRuntimeStatus.Failed)]
        [InlineData(ModuleRuntimeStatus.Stopped)]
        public void A_retry_is_pending_only_for_a_Failed_module(ModuleRuntimeStatus runtime)
        {
            var status = new ModuleStatus(runtime, "initialize-failed", true, ModuleSwitchState.None, null);

            Assert.Equal(runtime == ModuleRuntimeStatus.Failed, status.RetryPending);
            Assert.False(new ModuleStatus(runtime, null, false, ModuleSwitchState.None, null).RetryPending);
        }

        [Fact]
        public void A_status_keeps_what_it_was_given()
        {
            var status = new ModuleStatus(ModuleRuntimeStatus.Failed, "assembly-missing", false, ModuleSwitchState.Off, "Paused");

            Assert.Equal(
                (ModuleRuntimeStatus.Failed, "assembly-missing", false, ModuleSwitchState.Off, "Paused"),
                (status.Runtime, status.FailureReason, status.RetryPending, status.Switch, status.SwitchReason));
        }

        [Fact]
        public void A_module_the_map_does_not_hold_has_the_initial_status()
        {
            Assert.Same(ModuleStatus.Initial, ModuleStatuses.Of(ModuleStatuses.None, "stationx"));
        }

        [Fact]
        public void A_write_makes_a_new_map_and_leaves_the_one_it_was_given_as_it_was()
        {
            IReadOnlyDictionary<string, ModuleStatus> before = ModuleStatuses.None;
            ModuleStatus ready = Ready;

            IReadOnlyDictionary<string, ModuleStatus> after = ModuleStatuses.With(before, "stationx", ready);

            Assert.NotSame(before, after);
            Assert.Empty(before);
            Assert.Same(ready, ModuleStatuses.Of(after, "stationx"));
        }

        [Fact]
        public void A_write_replaces_the_module_s_earlier_status_and_keeps_every_other_module_s()
        {
            ModuleStatus other = Ready;
            var failed = new ModuleStatus(ModuleRuntimeStatus.Failed, "initialize-failed", true, ModuleSwitchState.Unknown, null);
            IReadOnlyDictionary<string, ModuleStatus> map = ModuleStatuses.With(ModuleStatuses.None, "other", other);
            map = ModuleStatuses.With(map, "stationx", Ready);

            map = ModuleStatuses.With(map, "stationx", failed);

            Assert.Equal(2, map.Count);
            Assert.Same(failed, ModuleStatuses.Of(map, "stationx"));
            Assert.Same(other, ModuleStatuses.Of(map, "other"));
        }

        [Fact]
        public void Module_ids_compare_exactly()
        {
            IReadOnlyDictionary<string, ModuleStatus> map = ModuleStatuses.With(ModuleStatuses.None, "stationx", Ready);

            Assert.Same(ModuleStatus.Initial, ModuleStatuses.Of(map, "StationX"));
        }

        [Fact]
        public void A_map_cannot_be_changed_by_whoever_reads_it()
        {
            IReadOnlyDictionary<string, ModuleStatus> map = ModuleStatuses.With(ModuleStatuses.None, "stationx", Ready);

            var asDictionary = Assert.IsAssignableFrom<IDictionary<string, ModuleStatus>>(map);
            Assert.Throws<NotSupportedException>(() => asDictionary["stationx"] = ModuleStatus.Initial);
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ModuleStatus>)ModuleStatuses.None).Add("x", Ready));
        }

        [Fact]
        public void Missing_arguments_are_refused()
        {
            Assert.Throws<ArgumentNullException>(() => ModuleStatuses.Of(null, "stationx"));
            Assert.Throws<ArgumentNullException>(() => ModuleStatuses.Of(ModuleStatuses.None, null));
            Assert.Throws<ArgumentNullException>(() => ModuleStatuses.With(null, "stationx", Ready));
            Assert.Throws<ArgumentException>(() => ModuleStatuses.With(ModuleStatuses.None, "", Ready));
            Assert.Throws<ArgumentException>(() => ModuleStatuses.With(ModuleStatuses.None, null, Ready));
            Assert.Throws<ArgumentNullException>(() => ModuleStatuses.With(ModuleStatuses.None, "stationx", null));
        }
    }
}
