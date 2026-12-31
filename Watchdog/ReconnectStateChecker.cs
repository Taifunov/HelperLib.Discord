using Discord;
using HelperLib.Discord.Util;
using Microsoft.Extensions.Logging;

namespace HelperLib.Discord.Watchdog;

internal sealed class ReconnectStateChecker(
    Func<ConnectionState> getConnectionState,
    Func<Task> startAsync,
    TimeProvider timeProvider,
    TimeSpan timeout,
    ILogger logger,
    Action<string> terminate)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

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

        if (IsSafeToRestart(state))
        {
            return await RestartAsync(cancellationToken).ConfigureAwait(false);
        }

        logger.ClientAlreadyReconnecting();
        if (!await WaitForStateAsync(IsSettled, cancellationToken).ConfigureAwait(false))
        {
            return GiveUp("Client stuck reconnecting.", cancellationToken);
        }

        if (getConnectionState() == ConnectionState.Connected)
        {
            return true;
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

        if (HasFailed(connect) && !IsSafeToRestart(getConnectionState()))
        {
            logger.RestartRefused(connect.Exception);
            return await WaitForRunningReconnectAsync(cancellationToken).ConfigureAwait(false);
        }

        var settled = await WaitForStateAsync(
            state => state == ConnectionState.Connected || HasFailed(connect),
            cancellationToken).ConfigureAwait(false);
        if (!settled)
        {
            return GiveUp("Client reset timed out.", cancellationToken);
        }

        if (!HasFailed(connect) || getConnectionState() == ConnectionState.Connected)
        {
            logger.ClientResetSucceeded();
            return true;
        }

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

    private async Task<bool> WaitForRunningReconnectAsync(CancellationToken cancellationToken)
    {
        if (!await WaitForStateAsync(state => state == ConnectionState.Connected, cancellationToken).ConfigureAwait(false))
        {
            return GiveUp("Client reset timed out.", cancellationToken);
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

    private static void ObserveException(Task connect) =>
        _ = connect.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private static bool HasFailed(Task connect) => connect.IsFaulted || connect.IsCanceled;

    private static bool IsSettled(ConnectionState state) => IsSafeToRestart(state) || state == ConnectionState.Connected;

    private static bool IsSafeToRestart(ConnectionState state) => state == ConnectionState.Disconnected;
}
