namespace SmartInventory.Contracts.Requests.Products
{
    public class GetProductsRequest : GetPagingRequest
    {
        /// <summary>Matches any part of the SKU or the name.</summary>
        public string? Search { get; set; }

        /// <summary>The name of a product category.</summary>
        public string? Category { get; set; }

        /// <summary>Without it, active and inactive products are returned.</summary>
        public bool? IsActive { get; set; }
    }
}
