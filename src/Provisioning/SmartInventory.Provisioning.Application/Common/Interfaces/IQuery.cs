using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IQuery<TResponse> : IRequest<TResponse>
    {
    }
}
