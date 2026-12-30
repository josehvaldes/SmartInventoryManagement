using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Stocks.DTO
{
    /// <summary>A product that needs to be reordered. The quantity counts all the warehouses.</summary>
    public class LowStockDto
    {
        public Guid ProductId { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public UnitOfMeasure UnitOfMeasure { get; set; }
        public decimal QuantityAvailable { get; set; }
        public decimal MinimumStockLevel { get; set; }
        public decimal ReorderPoint { get; set; }
        public decimal ReorderQuantity { get; set; }
        public bool IsBelowMinimum { get; set; }
    }
}
