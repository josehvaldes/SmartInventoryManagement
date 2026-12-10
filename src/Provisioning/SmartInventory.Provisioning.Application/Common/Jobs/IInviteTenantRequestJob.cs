namespace SmartInventory.Provisioning.Application.Common.Jobs
{
    // Creates the owner's invitation and sends the invitation email (Feature 0002).
    // The job argument is the TenantRequest id.
    public interface IInviteTenantRequestJob : IJob
    {
        static string IJob.QueueName => JobQueues.Notifications;
    }
}
