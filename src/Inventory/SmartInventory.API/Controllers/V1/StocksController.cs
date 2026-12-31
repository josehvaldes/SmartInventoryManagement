using Asp.Versioning;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartInventory.API.Extensions;
using SmartInventory.API.Utils;
using SmartInventory.Application.Features.Stocks.Commands;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Application.Features.Stocks.Queries.GetLowStock;
using SmartInventory.Contracts.Requests;
using SmartInventory.Contracts.Requests.Stocks;
using SmartInventory.Contracts.Responses;
using SmartInventory.Contracts.Responses.Stocks;

namespace SmartInventory.API.Controllers.V1
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion("1.0")]
    public class StocksController(
        IMediator mediator,
        ILogger<StocksController> logger,
        IValidator<RemoveStockRequest> removeStockRequestValidator,
        IValidator<GetPagingRequest> pagingValidator
        ) : ControllerBase
    {

        [HttpPost("reduction")]
        [EnableRateLimiting("WriteOperations")]
        [Authorize(Policy = PolicyConstants.OperatorPolicy)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> StockReduction(RemoveStockRequest request) 
        {
            (await removeStockRequestValidator.ValidateAsync(request)).ThrowIfInvalid();

            var command = new RemoveStockCommand(request.ProductId, request.WarehouseId, request.Quantity);
            logger.LogInformation("Removing stock: {@Command}", command);
            
            var response = await mediator.Send(command);

            return NoContent();
        }

        /// <summary>
        /// Lists the active products that need to be reordered, the largest shortage first.
        /// </summary>
        [HttpGet("low")]
        [Authorize(Policy = PolicyConstants.MemberPolicy)]
        [ProducesResponseType(typeof(PagedResponse<LowStockResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetLowStock([FromQuery] GetPagingRequest request)
        {
            logger.LogInformation("Received request to get the products with low stock.");
            (await pagingValidator.ValidateAsync(request)).ThrowIfInvalid();

            var products = await mediator.Send(new GetLowStockQuery(request.PageNumber, request.PageSize));
            return Ok(products.ToPagedResponse<LowStockDto, LowStockResponse>());
        }
    }
}
