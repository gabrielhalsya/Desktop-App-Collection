using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;

namespace InternetConnectivityReminder.Models;

public sealed record ConnectivityAlert(
    string Title,
    string Message,
    FormsToolTipIcon Icon,
    string EventType,
    ConnectivitySnapshot Snapshot);
