using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IQueryHandler<TQuery, TResponse> : IRequestHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    { }
}
