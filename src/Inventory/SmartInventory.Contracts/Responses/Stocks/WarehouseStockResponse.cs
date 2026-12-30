namespace SmartInventory.Contracts.Responses.Stocks
{
    /// <summary>The stock of one product in one warehouse.</summary>
    public class WarehouseStockResponse
    {
        public Guid ProductId { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string UnitOfMeasure { get; set; } = string.Empty;
        public decimal QuantityOnHand { get; set; }
        public decimal QuantityReserved { get; set; }
        public decimal QuantityAvailable { get; set; }
    }
}
