using System;

namespace mbi.ratex.core
{
    /// <summary>Mechanical excavation and loading, measured in bank m³. Hire includes the driver but excludes fuel.</summary>
    public sealed class Excavation
    {
        public decimal Quantity { get; }
        public decimal Hire { get; }
        public decimal Litres { get; }
        public decimal Diesel { get; }
        public decimal Workers { get; }
        public decimal Wage { get; }
        public decimal Bucket { get; }
        public decimal Fill { get; }
        public decimal Seconds { get; }
        public decimal Efficiency { get; }
        public decimal Swell { get; }
        public decimal Hours { get; }
        public decimal? Override { get; }

        public Excavation(decimal quantity, decimal hire, decimal litres, decimal diesel, decimal workers, decimal wage,
            decimal bucket, decimal fill, decimal seconds, decimal efficiency, decimal swell, decimal hours, decimal? output)
        {
            Quantity = Positive(quantity, nameof(quantity));
            Hire = Positive(hire, nameof(hire));
            Litres = Positive(litres, nameof(litres));
            Diesel = Positive(diesel, nameof(diesel));
            if (workers < 0 || workers != decimal.Truncate(workers)) throw new ArgumentOutOfRangeException(nameof(workers));
            Workers = workers;
            Wage = Positive(wage, nameof(wage));
            Bucket = Positive(bucket, nameof(bucket));
            Fill = Positive(fill, nameof(fill));
            Seconds = Positive(seconds, nameof(seconds));
            if (efficiency > 100) throw new ArgumentOutOfRangeException(nameof(efficiency));
            Efficiency = Positive(efficiency, nameof(efficiency));
            Swell = Positive(swell, nameof(swell));
            if (hours > 24) throw new ArgumentOutOfRangeException(nameof(hours));
            Hours = Positive(hours, nameof(hours));
            if (output.HasValue) Override = Positive(output.Value, nameof(output));
        }

        private static decimal Positive(decimal value, string name) =>
            value > 0 ? value : throw new ArgumentOutOfRangeException(name);

        public ExcavationPrice Price() => new ExcavationPrice(this);
    }

    /// <summary>Keep the engineering estimate even when a measured output is supplied.</summary>
    public sealed class ExcavationPrice
    {
        public Excavation Input { get; }
        public decimal Estimate { get; }
        public decimal Output { get; }
        public decimal Daily { get; }
        public decimal FuelHourly { get; }
        public decimal LabourHourly { get; }
        public decimal Hourly { get; }
        public decimal Equipment { get; }
        public decimal Fuel { get; }
        public decimal Labour { get; }
        public decimal Unit { get; }
        public decimal Total { get; }

        internal ExcavationPrice(Excavation input)
        {
            Input = input;
            Estimate = input.Bucket * (input.Fill / 100) * 3600 * (input.Efficiency / 100) / input.Seconds / input.Swell;
            if (Estimate <= 0) throw new ArgumentOutOfRangeException(nameof(input));
            Output = input.Override ?? Estimate;
            Daily = Output * input.Hours;
            FuelHourly = input.Litres * input.Diesel;
            LabourHourly = input.Workers * input.Wage;
            Hourly = input.Hire + FuelHourly + LabourHourly;
            // Round each component before summing the unit rate, then extend the displayed rate.
            Equipment = Money(input.Hire / Output);
            Fuel = Money(FuelHourly / Output);
            Labour = Money(LabourHourly / Output);
            Unit = Equipment + Fuel + Labour;
            Total = Money(Unit * input.Quantity);
        }

        private static decimal Money(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }
}
