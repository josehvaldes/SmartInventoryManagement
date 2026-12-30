using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Stocks.DTO
{
    /// <summary>The stock of one product: the totals and one row per warehouse that holds it.</summary>
    public class ProductStockDto
    {
        public Guid ProductId { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public UnitOfMeasure UnitOfMeasure { get; set; }
        public decimal TotalOnHand { get; set; }
        public decimal TotalReserved { get; set; }
        public decimal TotalAvailable { get; set; }
        public IReadOnlyList<ProductWarehouseStockDto> Warehouses { get; set; } = [];
    }

    public class ProductWarehouseStockDto
    {
        public Guid WarehouseId { get; set; }
        public string WarehouseCode { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal QuantityOnHand { get; set; }
        public decimal QuantityReserved { get; set; }
        public decimal QuantityAvailable { get; set; }
    }
}
