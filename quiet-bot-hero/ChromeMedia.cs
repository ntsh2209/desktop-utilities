using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

internal sealed class ChromeMedia
{
    private GlobalSystemMediaTransportControlsSessionManager manager;

    internal async Task<Session> FindSession()
    {
        using (var timeout = new CancellationTokenSource(3500))
        {
            if (manager == null)
            {
                manager = await Complete(GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), timeout.Token);
            }
        }
        Session current = manager.GetCurrentSession();
        if (IsChrome(current)) return current;
        var sessions = manager.GetSessions().Where(IsChrome).ToArray();
        return sessions.FirstOrDefault(session => session.GetPlaybackInfo().PlaybackStatus == Status.Playing)
            ?? sessions.FirstOrDefault();
    }

    private static bool IsChrome(Session session)
    {
        if (session == null) return false;
        string id = session.SourceAppUserModelId ?? "";
        return id.Equals("Chrome", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("Chrome.", StringComparison.OrdinalIgnoreCase)
            || id.Equals("Google Chrome", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("Google.Chrome", StringComparison.OrdinalIgnoreCase)
            || id.EndsWith("\\chrome.exe", StringComparison.OrdinalIgnoreCase)
            || id.EndsWith(".Chrome", StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task<string> ReadTitle(Session session)
    {
        using (var timeout = new CancellationTokenSource(2000))
        {
            var properties = await Complete(session.TryGetMediaPropertiesAsync(), timeout.Token);
            return properties == null || string.IsNullOrWhiteSpace(properties.Title)
                ? "Chrome playback" : properties.Title;
        }
    }

    internal static async Task<bool> Send(Session session, string action)
    {
        using (var timeout = new CancellationTokenSource(2500))
        {
            var controls = session.GetPlaybackInfo().Controls;
            if (action == "previous")
            {
                if (controls.IsPreviousEnabled)
                    return await Complete(session.TrySkipPreviousAsync(), timeout.Token);
                if (controls.IsPlaybackPositionEnabled)
                    return await Complete(session.TryChangePlaybackPositionAsync(
                        session.GetTimelineProperties().MinSeekTime.Ticks), timeout.Token);
                return false;
            }
            if (action == "next")
                return controls.IsNextEnabled && await Complete(session.TrySkipNextAsync(), timeout.Token);

            if (session.GetPlaybackInfo().PlaybackStatus == Status.Playing && controls.IsPauseEnabled)
                return await Complete(session.TryPauseAsync(), timeout.Token);
            if (session.GetPlaybackInfo().PlaybackStatus != Status.Playing && controls.IsPlayEnabled)
                return await Complete(session.TryPlayAsync(), timeout.Token);
            return controls.IsPlayPauseToggleEnabled &&
                await Complete(session.TryTogglePlayPauseAsync(), timeout.Token);
        }
    }

    internal static async Task<T> Complete<T>(IAsyncOperation<T> operation, CancellationToken cancellation)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellation.Register(() => completion.TrySetCanceled()))
        {
            operation.Completed = (finished, status) =>
            {
                if (status == AsyncStatus.Canceled)
                {
                    completion.TrySetCanceled();
                    return;
                }
                try { completion.TrySetResult(finished.GetResults()); }
                catch (Exception error) { completion.TrySetException(error); }
            };
            return await completion.Task;
        }
    }
}
