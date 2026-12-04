
using Prometheus;

namespace SmartInventory.Provisioning.Worker.Observability
{
    public static class AppMetrics
    {
        public static readonly Counter JobErrors = Metrics.CreateCounter(
           "smartinventory_job_errors_total",
           "Total job errors encountered");
    }
}
