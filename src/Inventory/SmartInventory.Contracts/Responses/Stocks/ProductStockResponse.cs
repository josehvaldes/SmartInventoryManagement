namespace SmartInventory.Contracts.Responses.Stocks
{
    /// <summary>The stock of one product: the totals and one row per warehouse that holds it.</summary>
    public class ProductStockResponse
    {
        public Guid ProductId { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string UnitOfMeasure { get; set; } = string.Empty;
        public decimal TotalOnHand { get; set; }
        public decimal TotalReserved { get; set; }
        public decimal TotalAvailable { get; set; }
        public IReadOnlyList<ProductWarehouseStockResponse> Warehouses { get; set; } = [];
    }

    public class ProductWarehouseStockResponse
    {
        public Guid WarehouseId { get; set; }
        public string WarehouseCode { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal QuantityOnHand { get; set; }
        public decimal QuantityReserved { get; set; }
        public decimal QuantityAvailable { get; set; }
    }
}
