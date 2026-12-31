# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

# HelperLib.Discord

Discord.Net wrapper and reconnect watchdog. Repository: `HelperLib.Discord`;
NuGet package and namespace: `HelperLib.Discord`.

Target framework: `.NET 11`. Current version: see `<Version>` in `HelperLib.Discord.csproj` (also tracked in `README.md`'s changelog).

## Commands

Build:
```powershell
dotnet build HelperLib.Discord.sln
```

Run all tests:
```powershell
dotnet test HelperLib.Discord.Tests\HelperLib.Discord.Tests.csproj --no-restore
```

Run a single test (by fully qualified name or filter):
```powershell
dotnet test HelperLib.Discord.Tests\HelperLib.Discord.Tests.csproj --no-restore --filter "FullyQualifiedName~CheckStateAsync"
```

Run tests with coverage:
```powershell
dotnet test HelperLib.Discord.Tests\HelperLib.Discord.Tests.csproj --no-restore --collect:"XPlat Code Coverage"
```

Run the integration tests against a real guild (they are skipped without a token; see Testing):
```powershell
dotnet user-secrets set "HelperLibDiscord:Token" "<token>" --project HelperLib.Discord.Tests
dotnet test HelperLib.Discord.Tests\HelperLib.Discord.Tests.csproj --no-restore --filter "FullyQualifiedName~Integration"
```

Check code style before you report a task done (CI fails on any violation; drop `--verify-no-changes` to fix what can be fixed automatically). The root `.editorconfig` defines the rules. The build of the library project fails on the `IDE*` rules that have a `dotnet_diagnostic.*.severity` entry (it sets `EnforceCodeStyleInBuild`). Whitespace, the other style options and the `IDE*` rules in the test project are checked only by `dotnet format`:
```powershell
dotnet format HelperLib.Discord.sln --verify-no-changes
```

## Key files

- `DependencyInjection/ServiceCollectionExtensions.cs` — `AddHelperLibDiscord(configure)`, the only entry point. Registers the validated `HelperLibDiscordOptions` (`ValidateOnStart`), `TimeProvider.System`, `GuildLookup`, `ProcessExit.Default`, `ProcessTerminator` and `ReconnectWatchdog` as an `IHostedService`. Everything uses `TryAdd*`, so a host or test can replace a service first. The host must register `DiscordSocketClient`, `ILogger<T>` and `IHostApplicationLifetime`.
- `HelperLibDiscordOptions.cs` — `DefaultGuildId`, `ReconnectTimeout` (1 min), `ShutdownGracePeriod` (30 s), `HeartbeatTimeout` (3 min). The three timeouts must be positive and at most 49.7 days (`Task.Delay` limit); `DependencyInjection/HelperLibDiscordOptionsValidator.cs` checks them.
- `GuildLookup.cs` — injected lookup of guilds, channels, roles, emotes and users (`GetGuild`, `GetTextChannel`, `GetRole`, and so on). Every lookup of a cached target goes through the private `TryFind`. `GetGuildUserAsync` returns `null` only when no guild id is available or the user is not a member; a failed request throws. It reads `DefaultGuildId` once in its constructor and keeps no other state.
- `Watchdog/ReconnectWatchdog.cs` — `internal` hosted service. Subscribes to `Connected`, `Disconnected` and `LatencyUpdated` through `ClientEvents`, runs one reconnect check at a time, and unsubscribes in `StopAsync`/`Dispose`. The reconnect check calls `Watchdog/ReconnectStateChecker.cs`.
- `Watchdog/ReconnectStateChecker.cs` — backstop logic (state check, restart, poll for Connected, terminate on timeout) used by `Watchdog/ReconnectWatchdog.cs`. Its constructor takes the state getter, start delegate, `TimeProvider`, timeout, `ILogger` and terminate action; `CheckStateAsync` returns `true` only when the client is connected. Its private `IsSafeToRestart` is the guard that allows `StartAsync()` only in `Disconnected`. Fix reconnect-logic bugs here.
- `Watchdog/HeartbeatMonitor.cs` — timer behind the heartbeat liveness check. `Arm` on connect, `Beat` on `LatencyUpdated`, `Pause` on disconnect. It calls back when the timeout passes without a beat and the injected `isConnected` check is true. The expiry decision (armed, elapsed, connected) and the disarm happen under its lock; the callback runs outside it.
- `Watchdog/ProcessTerminator.cs` — `Terminate(reason)`, first call only: arms the `ShutdownGracePeriod` hard exit first, then Critical log, `ProcessExit.SetExitCode(1)`, `IHostApplicationLifetime.StopApplication()`; the hard exit calls `ProcessExit.Exit(1)`. A failure of the stop is logged and does not prevent the exit.
- `Watchdog/ClientEvents.cs` — test seam: the add/remove actions for the client's three events. `ClientEvents.For(client)` is the production wiring.
- `Watchdog/ProcessExit.cs` — test seam: the two process-level effects (`Environment.ExitCode` and `Environment.Exit`).
- `Util/Log.cs` — all log messages as `[LoggerMessage]` source-generated extension methods on `ILogger`. Add new messages here with named placeholders; the build fails on `LogX(...)` calls (CA1848/CA1873).
- `Util/RoleChecks.cs` — static role-membership checks (`HasRolesAny`/`HasRolesAll`) over an `IGuildUser`. They do no lookups.
- `Util/Extensions.cs` — extension helpers for sending `Embed`/`EmbedBuilder` and images from URLs. `Util/ImageDownloader.cs` owns the shared HTTP client, restricts downloads to Discord CDN HTTPS URLs, disables redirects, and bounds response size and time.
- `Preconditions/RequireRoleAttribute.cs` — Discord.Commands precondition attribute restricting a command to a role id. Calls `Util/RoleChecks.cs`.

## Code comments

Do not write `//` comments in the code. Put the reason for a non-obvious decision in "Architecture notes" or "Watchdog gotcha" below, or in "Testing" for test code. XML documentation stays: the build requires it for public members.

## Architecture notes

- The library is DI-only. It has no static client and no static state except the shared `ImageDownloader`. The host owns the `DiscordSocketClient`, its login and its lifetime.
- `ReconnectWatchdog` backstops Discord.Net's own `ConnectionManager`. Its check logic lives in `Watchdog/ReconnectStateChecker.cs`.
- Termination goes through `ProcessTerminator` only. The order is: arm the `ShutdownGracePeriod` timer, Critical log, `Environment.ExitCode = 1`, `StopApplication()` (failures are logged), then `Environment.Exit(1)` when the timer ends. The hard exit is a fallback for a host that does not stop in time. A process supervisor then restarts the bot. This is intentional, not an error to be caught.
- Heartbeat liveness: `ReconnectWatchdog` arms `HeartbeatMonitor` on `Connected` (and on start, if the client is already connected), restarts it on `LatencyUpdated`, and pauses it on `Disconnected`. A timeout terminates only while the client reports `Connected`; `HeartbeatMonitor` checks that atomically with `Arm`/`Pause`, so a stale callback cannot end a freshly re-armed connection.
- All timing goes through `TimeProvider`. Nothing in the watchdog calls `Task.Delay` without it.
- The watchdog's single-flight slot is the running check's cancellation token, so a Connected event (which cancels it) frees the slot immediately. A finishing check clears the slot only if it still holds its own token.
- Thread-safety: `ReconnectWatchdog` state is guarded by one `Lock`, and nothing is awaited under it. `HeartbeatMonitor` has its own `Lock`. `ProcessTerminator` uses `Interlocked.Exchange` so only the first call acts. `GuildLookup` is immutable after construction.
- Library awaits use `ConfigureAwait(false)` (including `await foreach`); CA2007 is an error for the library and off for `HelperLib.Discord.Tests`. Use a plain `using` for `MemoryStream`, since `await using var` cannot take `ConfigureAwait`.

Reasons behind code that looks removable:

- `ReconnectWatchdog.StartAsync` arms the heartbeat itself when the client is already connected, because the host may start the service after the client connected and then no `Connected` event comes.
- `ReconnectWatchdog.OnDisconnected` does not await the check. Discord.Net awaits its event handlers, so the reconnect timeout must not run inside one.
- Discord.Net raises `Disconnected` on every failed reconnect attempt. Without the single-flight slot, a second check could call `StartAsync` on a client that is already connecting and wrongly end the process.
- `ClientOnConnected` swaps the token under the lock and cancels the old one after it, so the two steps are not atomic. A check on an older token is cancelled or about to be. Only a check on the current token makes a `Disconnected` event a duplicate.
- `ClientOnDisconnected` pauses the heartbeat first: from then on the reconnect check owns the disconnected state.
- `HeartbeatMonitor.OnTimerElapsed` can run from a callback that was queued before a `Pause`, `Dispose`, `Beat` or `Arm`, and a timer can fire slightly early. So it checks `_armed`, and waits for the remaining time when the wait is not over.
- `HeartbeatMonitor` disarms and checks the connection under the lock that `Arm` and `Pause` use, so one expiry fires once and a late callback cannot end a new connection. The timeout action runs outside the lock because it may run user callbacks.
- `ProcessTerminator` arms the hard exit first, because its delay registers synchronously and no later failure can prevent it. The wait takes no host stopping token: it backstops that same shutdown.
- `HelperLibDiscordOptionsValidator` limits timeouts to `uint.MaxValue - 1` milliseconds (about 49.7 days), the most that `Task.Delay` and `ITimer` accept.
- `ImageDownloader` reads with `ResponseContentRead`, because only then does `HttpClient` enforce its buffer limit, also for chunked responses. `Extensions` passes the downloader as a parameter to an internal overload so that tests make no network call.

## Watchdog gotcha

Discord.Net's `ConnectionManager` has its own internal reconnect logic (heartbeat-miss / gateway-reconnect handling). The watchdog only exists as a backstop for when that gets truly stuck.

**Never call `client.StartAsync()` without first checking `ConnectionState == Disconnected`.** Discord.Net's `StartAsync()` throws `InvalidOperationException("Cannot start an already running client.")` for any state other than `Disconnected` — including the transient `Connecting` and `Disconnecting` states. Calling it unconditionally caused spurious production bot restarts: a slow-but-healthy reconnect (routine under network backpressure) was being misdiagnosed as a deadlock and killing the process. Fixed in two layers, both in `Watchdog/ReconnectStateChecker.CheckStateAsync`: it only calls `StartAsync()` when `ConnectionState.Disconnected` (see its private `IsSafeToRestart`), and while `Connecting`/`Disconnecting` it polls (reusing the same timeout budget, `HelperLibDiscordOptions.ReconnectTimeout`, 1 minute by default; it was 15 s before) rather than returning immediately — so a reconnect truly stuck in one of those transient states still terminates the process instead of being ignored forever.

The state can also change between the check and the call: Discord.Net starts its own attempt, and `StartAsync()` returns a faulted task. `RestartAsync` treats a failed start as a refusal when the client is no longer `Disconnected` right after the call. It then waits for `Connected` until the timeout, also when that attempt fails once and Discord.Net tries again. A start that fails while the client stays `Disconnected` still terminates at once.

`StartAsync()`'s returned `Task` completes once the reconnect attempt is *scheduled*, not once Discord.Net actually reconnects — so the watchdog polls `ConnectionState` for `Connected` after calling it, and terminates if that doesn't happen within `ReconnectTimeout` or if the task faults while polling (except for the refused start above).

## Testing

- xUnit v3 + Moq (package `xunit.v3.mtp-off`, so `dotnet test` keeps running on VSTest), no real Gateway/network calls, except the opt-in integration tests below.
- `HelperLib.Discord.Tests/Integration/` runs `GuildLookup` against a real guild, for the Discord.Net lookups that unit tests cannot reach (`SocketGuild` is sealed with an internal constructor) and for each lookup's missing-target warning. `IntegrationFactAttribute` skips a test when no bot token is configured, so plain `dotnet test` and CI make no network call. The integration tests are local only, use a dev bot token, and are not run in CI by design. `DiscordGuildFixture` logs in once for the whole `Discord guild` collection and never starts the reconnect watchdog, which could end the test process.
- Integration settings (`IntegrationSettings`): token from the environment variable `HELPERLIB_DISCORD_TOKEN` or the user secret `HelperLibDiscord:Token`; guild id from `HELPERLIB_DISCORD_GUILD_ID` or `HelperLibDiscord:GuildId`, default `872032510962446346`. The bot must be a member of that guild, and the privileged **Server Members Intent** (`GuildMembers`) must be enabled for it in the Discord developer portal. Without that intent the member download does not finish and the fixture fails after 60 s with a message that names it. An invalid guild id setting throws an `InvalidOperationException` that names the setting keys. A malformed user-secrets file does not break test discovery: the integration tests are skipped and the error text is the skip reason. The configuration is built while xUnit discovers the tests, so `IntegrationSettings` must not throw there. The default guild id is public, not a secret.
- Integration tests take channel, role and emote ids from the guild itself. When the guild has no channel or emote of a kind, that test returns early and writes a note to the test output.
- `DiscordGuildFixture` runs every cleanup step even when an earlier one throws. Its properties are set only when a token is configured.
- `FakeHttpMessageHandler` throws for a cancelled request, as the real handler does. In the heartbeat pause test the client mock stays `Connected`, so only the pause can prevent the termination.
- `Microsoft.Extensions.Time.Testing.FakeTimeProvider` replaces the clock. `WatchdogHarness` wires a `ReconnectWatchdog` and a `ProcessTerminator` to a fake clock, a `Mock<IDiscordClient>`, a mocked `IHostApplicationLifetime` and a fake `ProcessExit`, with the default option values. The harness clock is a `SteppingTimeProvider`, which counts the timers it creates and fires. `Task.Delay` resumes its caller asynchronously, so use `Time.AdvanceAsync(duration, watchedTask)` / `AdvanceUntilCompletedAsync` (`FakeTimeProviderExtensions`) when code polls the clock: they move time one second at a time and, after a timer fires, wait until the watched code registers its next timer or completes. Use plain `Time.Advance` when nothing awaits a delay.
- `FakeClientEvents` implements the `ClientEvents` seam, so tests raise `Connected`, `Disconnected` and `LatencyUpdated` without a gateway.
- The `ProcessExit` seam records the exit code and the hard exit, so no test ends the test process.
- See `HelperLib.Discord.Tests/Watchdog/ReconnectWatchdogTests.cs` and `ReconnectWatchdogHeartbeatTests.cs` for the pattern.

## Versioning

Bump `<Version>` in `HelperLib.Discord.csproj` and add a changelog entry in `README.md` following its semantic versioning convention (breaking / minor / patch) for any release-worthy change.
