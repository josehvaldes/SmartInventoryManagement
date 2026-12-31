namespace SmartInventory.Application.Common.Paging
{
    public static class QueryablePagingExtensions
    {
        /// <summary>
        /// Takes one page. The source must have a fixed order that ends in a unique column,
        /// or consecutive pages can repeat or skip items.
        /// </summary>
        public static IQueryable<T> TakePage<T>(this IOrderedQueryable<T> source, int pageNumber, int pageSize)
        {
            // The page number has no upper limit: as an int, the product could overflow to a negative offset.
            var offset = Math.Min((pageNumber - 1L) * pageSize, int.MaxValue);
            return source.Skip((int)offset).Take(pageSize);
        }
    }
}
