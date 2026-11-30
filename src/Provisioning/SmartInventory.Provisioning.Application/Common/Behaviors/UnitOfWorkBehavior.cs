using MediatR;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Interfaces;

namespace SmartInventory.Provisioning.Application.Common.Behaviors
{
    public class UnitOfWorkBehavior<TRequest, TResponse>(
        IEnumerable<IAuthUnitOfWork> authUnitOfWorks)
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            if (request is not IBaseCommand)
                return await next();

            var response = await next();

            foreach (var authUnitOfWork in authUnitOfWorks)
            {
                await authUnitOfWork.SaveChangesAsync(cancellationToken);
            }
            return response;
        }
    }
}
