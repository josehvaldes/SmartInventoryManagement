using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Contracts
{
    public record PagedResponse<T>(
        IReadOnlyList<T> Items,
        int TotalCount,
        int PageNumber,
        int PageSize,
        int TotalPages,
        bool HasPreviousPage,
        bool HasNextPage);
}
