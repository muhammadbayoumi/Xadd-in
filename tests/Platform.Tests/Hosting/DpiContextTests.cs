using System;
using System.Collections.Generic;
using System.Threading;
using mbi.platform.hosting;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class DpiContextTests
    {
        private sealed class FakeDpiApi : IDpiApi
        {
            public readonly List<IntPtr> Sets = new List<IntPtr>();
            public readonly List<DpiAwareness> Asked = new List<DpiAwareness>();
            public IntPtr Returns = new IntPtr(-2);

            public IntPtr ContextOf(DpiAwareness awareness)
            {
                Asked.Add(awareness);
                return NativeDpiApi.Instance.ContextOf(awareness);
            }

            public IntPtr SetThreadContext(IntPtr context)
            {
                Sets.Add(context);
                return Returns;
            }
        }

        [Fact]
        public void Enter_asks_for_the_per_monitor_v2_context()
        {
            var api = new FakeDpiApi();
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, api))
            {
                Assert.Equal(new[] { DpiAwareness.PerMonitorV2 }, api.Asked);
                Assert.Equal(new[] { new IntPtr(-4) }, api.Sets);
            }
        }

        [Fact]
        public void Dispose_restores_the_context_enter_replaced()
        {
            var api = new FakeDpiApi { Returns = new IntPtr(0x7011) };
            var block = DpiContext.Enter(DpiAwareness.PerMonitorV2, api);
            Assert.True(block.Entered);
            block.Dispose();
            Assert.Equal(new[] { new IntPtr(-4), new IntPtr(0x7011) }, api.Sets);
        }

        [Fact]
        public void A_refused_context_changes_nothing_and_restores_nothing()
        {
            var api = new FakeDpiApi { Returns = IntPtr.Zero };
            var block = DpiContext.Enter(DpiAwareness.PerMonitorV2, api);
            Assert.False(block.Entered);
            block.Dispose();
            Assert.Single(api.Sets);
        }

        [Fact]
        public void A_second_dispose_restores_nothing()
        {
            var api = new FakeDpiApi();
            var block = DpiContext.Enter(DpiAwareness.PerMonitorV2, api);
            block.Dispose();
            block.Dispose();
            Assert.Equal(2, api.Sets.Count);
        }

        [Fact]
        public void Dispose_on_another_thread_is_refused_and_restores_nothing()
        {
            var api = new FakeDpiApi();
            var block = DpiContext.Enter(DpiAwareness.PerMonitorV2, api);
            Exception caught = null;
            var other = new Thread(() =>
            {
                try { block.Dispose(); }
                catch (Exception e) { caught = e; }
            });
            other.Start();
            other.Join();
            Assert.IsType<InvalidOperationException>(caught);
            Assert.Single(api.Sets);
        }

        [Fact]
        public void A_null_api_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => DpiContext.Enter(DpiAwareness.PerMonitorV2, null));
        }

        [Theory]
        [InlineData(DpiAwareness.Unaware, -1)]
        [InlineData(DpiAwareness.SystemAware, -2)]
        [InlineData(DpiAwareness.PerMonitor, -3)]
        [InlineData(DpiAwareness.PerMonitorV2, -4)]
        public void Each_awareness_has_its_windows_pseudo_handle(DpiAwareness awareness, int handle)
        {
            Assert.Equal(new IntPtr(handle), NativeDpiApi.Instance.ContextOf(awareness));
        }

        [Fact]
        public void On_this_host_the_block_sets_per_monitor_v2_and_puts_the_old_context_back()
        {
            bool before = NativeDpiApi.Instance.ThreadIs(DpiAwareness.PerMonitorV2);
            using (var block = DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
            {
                Assert.True(block.Entered);
                Assert.True(NativeDpiApi.Instance.ThreadIs(DpiAwareness.PerMonitorV2));
                Assert.False(NativeDpiApi.Instance.ThreadIs(DpiAwareness.Unaware));
            }
            Assert.Equal(before, NativeDpiApi.Instance.ThreadIs(DpiAwareness.PerMonitorV2));
        }
    }
}
