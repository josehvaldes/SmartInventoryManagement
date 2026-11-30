using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Cache
{
    public interface ICacheKeyFactory
    {
        string ById<T>(Guid id);

        string ByProperty<T>(string name, string property);
    }
}
