using System.Diagnostics;
using System.Net.Http;
using System.Windows.Threading;
using InternetConnectivityReminder.Models;
using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;

namespace InternetConnectivityReminder.Services;

public sealed class InternetConnectivityMonitorService : IDisposable
{
    private static readonly HttpClient HttpClient = new();

    private readonly DispatcherTimer _timer;
    private InternetConnectivitySettings _settings;
    private ConnectivitySnapshot? _lastSnapshot;
    private bool _isChecking;

    public InternetConnectivityMonitorService(InternetConnectivitySettings settings)
    {
        _settings = settings.Clone().Sanitize();
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_settings.ProbeIntervalSeconds)
        };

        _timer.Tick += OnTimerTick;
    }

    public event EventHandler<ConnectivitySnapshot>? SnapshotUpdated;

    public event EventHandler<ConnectivityLogEntry>? LogEntryCreated;

    public event EventHandler<ConnectivityAlert>? AlertTriggered;

    public void Start()
    {
        _ = RefreshNowAsync();
        _timer.Start();
    }

    public async Task RefreshNowAsync()
    {
        if (_isChecking)
        {
            return;
        }

        _isChecking = true;
        try
        {
            await CheckConnectivityAsync();
        }
        finally
        {
            _isChecking = false;
        }
    }

    public void UpdateSettings(InternetConnectivitySettings settings)
    {
        _settings = settings.Clone().Sanitize();
        _timer.Interval = TimeSpan.FromSeconds(_settings.ProbeIntervalSeconds);
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        await RefreshNowAsync();
    }

    private async Task CheckConnectivityAsync()
    {
        var snapshot = await ProbeAsync();
        var previous = _lastSnapshot;
        _lastSnapshot = snapshot;

        SnapshotUpdated?.Invoke(this, snapshot);

        foreach (var logEntry in BuildLogEntries(previous, snapshot))
        {
            LogEntryCreated?.Invoke(this, logEntry);
        }

        var alert = BuildAlert(previous, snapshot);
        if (alert is not null)
        {
            AlertTriggered?.Invoke(this, alert);
        }
    }

    private async Task<ConnectivitySnapshot> ProbeAsync()
    {
        var timestamp = DateTime.Now;
        var target = _settings.ProbeUrl;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_settings.RequestTimeoutSeconds));
            using var response = await HttpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cts.Token);

            stopwatch.Stop();
            var latency = (int)Math.Round(stopwatch.Elapsed.TotalMilliseconds);
            var health = latency > _settings.SlowConnectionMilliseconds
                ? ConnectivityHealth.Slow
                : ConnectivityHealth.Connected;

            return new ConnectivitySnapshot
            {
                Timestamp = timestamp,
                ProbeUrl = target,
                Health = health,
                LatencyMilliseconds = latency,
                StatusCode = (int)response.StatusCode,
                Details = $"HTTP {(int)response.StatusCode} from probe target."
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new ConnectivitySnapshot
            {
                Timestamp = timestamp,
                ProbeUrl = target,
                Health = ConnectivityHealth.Disconnected,
                Details = ex.Message
            };
        }
    }

    private IEnumerable<ConnectivityLogEntry> BuildLogEntries(
        ConnectivitySnapshot? previous,
        ConnectivitySnapshot current)
    {
        if (previous is null)
        {
            yield return new ConnectivityLogEntry
            {
                Timestamp = current.Timestamp,
                EventType = "Started",
                Status = current.StatusText,
                Message = current.IsReachable
                    ? $"Monitoring started. Current latency is {current.LatencyMilliseconds} ms."
                    : $"Monitoring started. Probe failed: {current.Details}",
                LatencyMilliseconds = current.LatencyMilliseconds
            };
            yield break;
        }

        if (previous.Health != current.Health)
        {
            yield return new ConnectivityLogEntry
            {
                Timestamp = current.Timestamp,
                EventType = current.Health switch
                {
                    ConnectivityHealth.Disconnected => "Disconnected",
                    ConnectivityHealth.Slow => "Slow",
                    ConnectivityHealth.Connected when previous.Health == ConnectivityHealth.Disconnected => "Restored",
                    ConnectivityHealth.Connected => "Recovered",
                    _ => "Status"
                },
                Status = current.StatusText,
                Message = BuildTransitionMessage(previous, current),
                LatencyMilliseconds = current.LatencyMilliseconds
            };
            yield break;
        }

        if (current.IsReachable
            && current.LatencyMilliseconds is not null
            && previous.LatencyMilliseconds is not null
            && Math.Abs(current.LatencyMilliseconds.Value - previous.LatencyMilliseconds.Value) >= 500)
        {
            yield return new ConnectivityLogEntry
            {
                Timestamp = current.Timestamp,
                EventType = "Latency",
                Status = current.StatusText,
                Message = $"Latency changed noticeably to {current.LatencyMilliseconds} ms.",
                LatencyMilliseconds = current.LatencyMilliseconds
            };
        }
    }

    private ConnectivityAlert? BuildAlert(ConnectivitySnapshot? previous, ConnectivitySnapshot current)
    {
        if (previous is null)
        {
            return null;
        }

        if (current.Health == ConnectivityHealth.Disconnected
            && previous.Health != ConnectivityHealth.Disconnected
            && _settings.NotifyOnDisconnect)
        {
            return new ConnectivityAlert(
                "Internet disconnected",
                "The probe target could not be reached. Check Wi-Fi, cable, or upstream internet.",
                FormsToolTipIcon.Warning,
                "Disconnected",
                current);
        }

        if (current.Health == ConnectivityHealth.Connected
            && previous.Health == ConnectivityHealth.Disconnected
            && _settings.NotifyOnRestore)
        {
            return new ConnectivityAlert(
                "Internet restored",
                $"Connection is back. Current latency is {current.LatencyMilliseconds} ms.",
                FormsToolTipIcon.Info,
                "Restored",
                current);
        }

        if (current.Health == ConnectivityHealth.Slow
            && previous.Health != ConnectivityHealth.Slow
            && _settings.NotifyOnSlow)
        {
            return new ConnectivityAlert(
                "Slow connection detected",
                $"Latency reached {current.LatencyMilliseconds} ms, above your slow threshold.",
                FormsToolTipIcon.Info,
                "Slow",
                current);
        }

        return null;
    }

    private static string BuildTransitionMessage(ConnectivitySnapshot previous, ConnectivitySnapshot current)
    {
        if (current.Health == ConnectivityHealth.Disconnected)
        {
            return $"Probe failed after being {previous.StatusText.ToLowerInvariant()}.";
        }

        if (current.Health == ConnectivityHealth.Slow)
        {
            return $"Connection slowed to {current.LatencyMilliseconds} ms.";
        }

        if (previous.Health == ConnectivityHealth.Disconnected)
        {
            return $"Connection restored with {current.LatencyMilliseconds} ms latency.";
        }

        return $"Connection speed returned to normal at {current.LatencyMilliseconds} ms.";
    }
}
