using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Jobs
{
    public static class JobQueues
    {
        public const string Provisioning = "provisioning-jobs";
        public const string Cleanup = "cleanup-jobs";
        public const string Notifications = "notification-jobs";
        public const string Default = "default";
    }
}
