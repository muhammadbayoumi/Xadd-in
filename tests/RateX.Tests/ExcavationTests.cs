using System;
using mbi.ratex.core;
using Xunit;

namespace RateX.Tests
{
    public class ExcavationTests
    {
        internal static Excavation Example(decimal? output = null) =>
            new Excavation(1, 1800, 20, 15, 2, 75, 1.5m, 90, 36, 80, 1.2m, 8, output);

        [Fact]
        public void Excavator_includes_driver_and_excludes_diesel()
        {
            var price = Example().Price();
            Assert.Equal(90m, price.Output);
            Assert.Equal(720m, price.Daily);
            Assert.Equal(2250m, price.Hourly);
            Assert.Equal(20m, price.Equipment);
            Assert.Equal(3.33m, price.Fuel);
            Assert.Equal(1.67m, price.Labour);
            Assert.Equal(25m, price.Unit);
            Assert.Equal(25m, price.Total);
        }

        [Fact]
        public void Override_does_not_replace_the_engineering_estimate()
        {
            var price = Example(75).Price();
            Assert.Equal(90m, price.Estimate);
            Assert.Equal(30m, price.Unit);
            Assert.Equal(600m, price.Daily);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Invalid_production_cannot_be_priced(int rate) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => Example(rate).Price());
    }
}
