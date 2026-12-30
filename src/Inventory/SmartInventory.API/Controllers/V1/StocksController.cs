using Asp.Versioning;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartInventory.API.Extensions;
using SmartInventory.API.Utils;
using SmartInventory.Application.Features.Stocks.Commands;
using SmartInventory.Contracts.Requests.Stocks;

namespace SmartInventory.API.Controllers.V1
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion("1.0")]
    public class StocksController(
        IMediator mediator,
        ILogger<StocksController> logger,
        IValidator<RemoveStockRequest> removeStockRequestValidator
        ) : ControllerBase
    {

        [HttpPost("reduction")]
        [EnableRateLimiting("WriteOperations")]
        [Authorize(Policy = PolicyConstants.OperatorPolicy)]
        public async Task<IActionResult> StockReduction(RemoveStockRequest request) 
        {
            (await removeStockRequestValidator.ValidateAsync(request)).ThrowIfInvalid();

            var command = new RemoveStockCommand(request.ProductId, request.WarehouseId, request.Quantity);
            logger.LogInformation("Removing stock: {@Command}", command);
            
            var response = await mediator.Send(command);

            return NoContent();
        }
    }
}
