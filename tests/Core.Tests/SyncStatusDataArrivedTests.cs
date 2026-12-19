using System.Collections.Generic;
using mbiXaddin.Core.Constants;
using Xunit;

namespace Core.Tests
{
    /// <summary>#862 (#279): a table's data has arrived once any of its sync statuses is Synced or Teaser.</summary>
    public class SyncStatusDataArrivedTests
    {
        [Fact]
        public void No_list_means_not_arrived()
            => Assert.False(SyncStatus.DataArrived(null));

        [Fact]
        public void An_empty_list_means_not_arrived()
            => Assert.False(SyncStatus.DataArrived(new List<string>()));

        [Fact]
        public void A_null_entry_means_not_arrived()
            => Assert.False(SyncStatus.DataArrived(new List<string> { null }));

        [Fact]
        public void Synced_means_arrived()
            => Assert.True(SyncStatus.DataArrived(new[] { SyncStatus.Synced }));

        [Fact]
        public void Teaser_means_arrived()
            => Assert.True(SyncStatus.DataArrived(new[] { SyncStatus.Teaser }));

        [Fact]
        public void Case_is_ignored()
            => Assert.True(SyncStatus.DataArrived(new[] { SyncStatus.Synced.ToLowerInvariant() }));

        [Fact]
        public void One_arrived_status_is_enough()
            => Assert.True(SyncStatus.DataArrived(new[] { SyncStatus.Failed, SyncStatus.Synced }));

        [Theory]
        [InlineData(SyncStatus.NeverSynced)]
        [InlineData(SyncStatus.SchemaCreated)]
        [InlineData(SyncStatus.SchemaRebuilt)]
        [InlineData(SyncStatus.Partial)]
        [InlineData(SyncStatus.Failed)]
        [InlineData("PENDING")]
        public void Other_statuses_mean_not_arrived(string status)
            => Assert.False(SyncStatus.DataArrived(new[] { status }));
    }
}
