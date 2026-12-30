using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Stocks.DTO
{
    /// <summary>The stock of one product in one warehouse.</summary>
    public class WarehouseStockDto
    {
        public Guid ProductId { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public UnitOfMeasure UnitOfMeasure { get; set; }
        public decimal QuantityOnHand { get; set; }
        public decimal QuantityReserved { get; set; }
        public decimal QuantityAvailable { get; set; }
    }
}
