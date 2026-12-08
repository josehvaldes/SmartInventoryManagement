using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Worker.Settings
{
    public class OpenTelemetrySettings
    {
        public const string SectionName = "OpenTelemetry";

        public string OtlpEndpoint { get; set; } = "localhost:4317";

    }
}
