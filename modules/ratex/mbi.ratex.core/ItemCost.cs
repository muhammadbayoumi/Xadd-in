using System;

namespace mbi.ratex.core
{
    /// <summary>Direct cost for one measured unit, apart from any project or catalogue.</summary>
    public sealed class ItemCost
    {
        public decimal Material { get; }
        public decimal Equipment { get; }
        public decimal Fuel { get; }
        public decimal Labour { get; }
        public decimal Output { get; }
        public decimal Rate { get; }
        public decimal EquipmentUnit => Money(Equipment / Output);
        public decimal FuelUnit => Money(Fuel / Output);
        public decimal LabourUnit => Money(Labour / Output);

        public ItemCost(decimal material, decimal equipment, decimal fuel, decimal labour, decimal output)
        {
            if (material < 0 || equipment < 0 || fuel < 0 || labour < 0 || output <= 0)
                throw new ArgumentOutOfRangeException(nameof(output), "Costs must be non-negative and hourly output must be positive.");
            Material = material;
            Equipment = equipment;
            Fuel = fuel;
            Labour = labour;
            Output = output;
            Rate = Money(material) + EquipmentUnit + FuelUnit + LabourUnit;
        }

        public static ItemCost From(ExcavationPrice price) =>
            new ItemCost(0, price.Input.Hire, price.FuelHourly, price.LabourHourly, price.Output);

        public decimal Total(decimal quantity) => quantity < 0 ? throw new ArgumentOutOfRangeException(nameof(quantity)) : Money(quantity * Rate);
        internal static decimal Money(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }
}
