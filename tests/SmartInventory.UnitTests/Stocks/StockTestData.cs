using NSubstitute;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.UnitTests.Common;

namespace SmartInventory.UnitTests.Stocks
{
    // The products, warehouses and stock of one test, and the context that returns them.
    internal sealed class StockTestData
    {
        private readonly List<Product> _products = [];
        private readonly List<Warehouse> _warehouses = [];
        private readonly List<Stock> _stocks = [];

        public Product AddProduct(string sku, decimal minimumStockLevel = 0, decimal reorderPoint = 0, bool isActive = true)
        {
            var product = Product.Create(sku, $"{sku} name", "description", ProductCategory.Tools, UnitOfMeasure.Box,
                minimumStockLevel, reorderPoint, reorderQuantity: 50, unitCost: 1, createdBy: "test");
            product.UpdateDetails(product.Name, product.Description, product.Category, product.UnitOfMeasure,
                minimumStockLevel, reorderPoint, product.ReorderQuantity, product.UnitCost, isActive, "test");
            _products.Add(product);
            return product;
        }

        public Warehouse AddWarehouse(string code)
        {
            var warehouse = Warehouse.Create(code, $"{code} name", null, default, null, "", "", "", "test");
            _warehouses.Add(warehouse);
            return warehouse;
        }

        public void AddStock(Product product, Warehouse warehouse, decimal onHand, decimal reserved = 0) =>
            _stocks.Add(new Stock
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                WarehouseId = warehouse.Id,
                QuantityOnHand = onHand,
                QuantityReserved = reserved,
                QuantityAvailable = onHand - reserved // a computed column in the database
            });

        public IApplicationDbContext CreateDbContext()
        {
            var db = Substitute.For<IApplicationDbContext>();
            var products = MockDbSetHelper.CreateMockDbSet(_products);
            var warehouses = MockDbSetHelper.CreateMockDbSet(_warehouses);
            var stocks = MockDbSetHelper.CreateMockDbSet(_stocks);
            db.Products.Returns(products);
            db.Warehouses.Returns(warehouses);
            db.Stocks.Returns(stocks);
            return db;
        }
    }
}
