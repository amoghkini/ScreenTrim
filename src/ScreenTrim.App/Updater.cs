using Velopack;
using Velopack.Sources;

namespace ScreenTrim.App;

/// <summary>Updates the installed app from this project's GitHub releases.</summary>
internal sealed class Updater
{
    private const string Repository = "https://github.com/amoghkini/ScreenTrim";

    private readonly UpdateManager _manager = new(new GithubSource(Repository, null, false));
    private UpdateInfo? _ready;
    private bool _busy;

    /// <summary>False when run from source or a plain publish folder, which cannot update itself.</summary>
    public bool IsSupported => _manager.IsInstalled;

    public string Version => _manager.CurrentVersion?.ToString() ?? "development build";

    /// <summary>The downloaded version waiting for a restart, if any.</summary>
    public string? ReadyVersion => _ready?.TargetFullRelease.Version.ToString();

    public string Status { get; private set; } = "";

    public bool IsBusy => _busy;

    public event Action? Changed;

    public async Task CheckAndDownloadAsync()
    {
        if (!IsSupported || _busy || _ready is not null) return;
        _busy = true;
        try
        {
            Report("Checking for updates…");
            var update = await _manager.CheckForUpdatesAsync();
            if (update is null)
            {
                Report("You have the latest version.");
                return;
            }

            Report($"Downloading {update.TargetFullRelease.Version}…");
            await _manager.DownloadUpdatesAsync(update);
            _ready = update;
            Report($"Version {ReadyVersion} is ready. Restart to update.");
        }
        catch (Exception ex)
        {
            // Offline, rate limited, and so on: say so and let the user try again.
            Report($"Could not check for updates: {ex.Message}");
        }
        finally
        {
            _busy = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Installs the downloaded version once this process has exited. The caller then shuts down
    /// normally, so reserved space and the taskbar are restored first.
    /// </summary>
    public void ApplyAfterExit()
    {
        if (_ready is not null) _manager.WaitExitThenApplyUpdates(_ready.TargetFullRelease);
    }

    private void Report(string status)
    {
        Status = status;
        Changed?.Invoke();
    }
}
