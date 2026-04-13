using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;

namespace SystemResourceAlertTool.Models;

public sealed record SystemResourceAlert(
    string Title,
    string Message,
    string Metric,
    double Value,
    FormsToolTipIcon Icon,
    SystemResourceSnapshot Snapshot);
