using Discord;
using HelperLib.Discord.Util;
using Microsoft.Extensions.Logging;

namespace HelperLib.Discord.Watchdog;

/// <summary>
/// Backstop logic used by <see cref="ReconnectWatchdog"/>: restart the client if it's Disconnected,
/// wait out transient Connecting/Disconnecting states, and fail fast if the client
/// never reaches Connected within the timeout.
/// </summary>
internal sealed class ReconnectStateChecker(
    Func<ConnectionState> getConnectionState,
    Func<Task> startAsync,
    TimeProvider timeProvider,
    TimeSpan timeout,
    ILogger logger,
    Action<string> terminate)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Checks the client once and restarts it when needed. Returns quietly, without restarting the client or
    /// terminating, once <paramref name="cancellationToken"/> is cancelled (the watchdog is disposed or the
    /// client reconnected).
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when the client is connected; <see langword="false"/> when the check was cancelled
    /// or gave up and terminated.
    /// </returns>
    internal async Task<bool> CheckStateAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await RecoverAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task<bool> RecoverAsync(CancellationToken cancellationToken)
    {
        var state = getConnectionState();
        if (state == ConnectionState.Connected)
        {
            return true;
        }

        if (!IsSafeToRestart(state))
        {
            // Polling here means a reconnect truly stuck in Connecting or Disconnecting (rather than just slow)
            // is still caught instead of being ignored forever.
            logger.ClientAlreadyReconnecting();
            if (!await WaitForStateAsync(IsSettled, cancellationToken).ConfigureAwait(false))
            {
                return GiveUp("Client stuck reconnecting.", cancellationToken);
            }

            if (getConnectionState() == ConnectionState.Connected)
            {
                return true;
            }
        }

        return await RestartAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> RestartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.ResettingClient();

        Task connect;
        try
        {
            connect = startAsync();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested || exception is not OperationCanceledException)
        {
            logger.ClientResetFaulted(exception);
            return GiveUp("Client reset faulted.", cancellationToken);
        }

        ObserveException(connect);

        var settled = await WaitForStateAsync(
            state => state == ConnectionState.Connected || HasFailed(connect),
            cancellationToken).ConfigureAwait(false);
        if (!settled)
        {
            return GiveUp("Client reset timed out.", cancellationToken);
        }

        if (HasFailed(connect) && getConnectionState() != ConnectionState.Connected)
        {
            if (connect.IsFaulted)
            {
                logger.ClientResetFaulted(connect.Exception);
            }
            else
            {
                logger.ClientResetCancelled();
            }

            return GiveUp("Client reset faulted.", cancellationToken);
        }

        logger.ClientResetSucceeded();
        return true;
    }

    private bool GiveUp(string reason, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        terminate(reason);
        return false;
    }

    private async Task<bool> WaitForStateAsync(
        Func<ConnectionState, bool> isTargetState,
        CancellationToken cancellationToken)
    {
        var startTimestamp = timeProvider.GetTimestamp();
        while (!isTargetState(getConnectionState()))
        {
            if (timeProvider.GetElapsedTime(startTimestamp) >= timeout)
            {
                return false;
            }

            await Task.Delay(PollInterval, timeProvider, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    // The task may fault after the wait has ended, when nothing looks at it any more.
    private static void ObserveException(Task connect) =>
        _ = connect.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private static bool HasFailed(Task connect) => connect.IsFaulted || connect.IsCanceled;

    private static bool IsSettled(ConnectionState state) => IsSafeToRestart(state) || state == ConnectionState.Connected;

    // Discord.Net's StartAsync throws for every state other than Disconnected, including Connecting and Disconnecting.
    private static bool IsSafeToRestart(ConnectionState state) => state == ConnectionState.Disconnected;
}
