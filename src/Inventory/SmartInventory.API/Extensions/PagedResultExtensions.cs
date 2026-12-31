using Mapster;
using SmartInventory.Application.Common.Models;
using SmartInventory.Contracts.Responses;

namespace SmartInventory.API.Extensions
{
    public static class PagedResultExtensions
    {
        /// <summary>Maps a page whose items have no links.</summary>
        public static PagedResponse<TResponse> ToPagedResponse<TDto, TResponse>(this PagedResult<TDto> result) => new(
            result.Items.Adapt<List<TResponse>>(),
            result.TotalCount,
            result.PageNumber,
            result.PageSize,
            result.TotalPages,
            result.HasPreviousPage,
            result.HasNextPage);
    }
}
