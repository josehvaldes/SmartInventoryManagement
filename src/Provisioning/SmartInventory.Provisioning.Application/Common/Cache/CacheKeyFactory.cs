using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Cache
{
    public sealed class CacheKeyFactory() : ICacheKeyFactory
    {
        public string ById<T>(Guid id)
        {
            return $"{typeof(T).Name}:Id:{id}";
        }

        public string ByProperty<T>(string name, string property)
        {
            return $"{typeof(T).Name}:{name}:{property}";
        }
    }
}
