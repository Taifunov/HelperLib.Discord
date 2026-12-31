using Discord;

namespace HelperLib.Discord.Util;

/// <summary>
/// Extension methods for sending embeds and images to Discord channels and users.
/// </summary>
public static class Extensions
{
    private static readonly ImageDownloader ImageDownloader = new();

    /// <summary>Sends an embed to a message channel.</summary>
    /// <param name="channel">The destination.</param>
    /// <param name="embed">The embed to send.</param>
    /// <returns>The sent message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="channel"/> or <paramref name="embed"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    public static Task<IUserMessage> SendEmbedAsync(this IMessageChannel channel, Embed embed)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(embed);
        return channel.SendMessageAsync(string.Empty, false, embed);
    }

    /// <summary>Builds an embed and sends it to a message channel.</summary>
    /// <param name="channel">The destination.</param>
    /// <param name="builder">The embed builder to build and send.</param>
    /// <returns>The sent message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="channel"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    public static Task<IUserMessage> SendEmbedAsync(this IMessageChannel channel, EmbedBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return SendEmbedAsync(channel, builder.Build());
    }

    /// <summary>Builds an embed and sends it to a user as a direct message.</summary>
    /// <param name="user">The destination.</param>
    /// <param name="builder">The embed builder to build and send.</param>
    /// <returns>The sent message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="user"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    public static Task<IUserMessage> SendEmbedAsync(this IUser user, EmbedBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return SendEmbedAsync(user, builder.Build());
    }

    /// <summary>Sends an embed to a user as a direct message.</summary>
    /// <param name="user">The destination.</param>
    /// <param name="embed">The embed to send.</param>
    /// <returns>The sent message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="user"/> or <paramref name="embed"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    public static Task<IUserMessage> SendEmbedAsync(this IUser user, Embed embed)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(embed);
        return user.SendMessageAsync(string.Empty, false, embed);
    }

    /// <summary>
    /// Downloads an image and uploads it to a channel as <c>image.png</c>. Only HTTPS URLs on
    /// <c>cdn.discordapp.com</c> or <c>media.discordapp.net</c> are accepted; redirects are not
    /// followed, and the download is limited to 8 MiB and 30 seconds.
    /// </summary>
    /// <param name="channel">The channel to send to.</param>
    /// <param name="url">The image URL.</param>
    /// <param name="cancellationToken">A token that cancels the download and the upload.</param>
    /// <returns>The sent message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="channel"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is <see langword="null"/>. Thrown at the call, not from the returned task.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> is empty or whitespace (thrown at the call), or is not an allowed Discord CDN URL (thrown from the returned task).</exception>
    /// <exception cref="HttpRequestException">The download failed or returned an error status.</exception>
    /// <exception cref="TaskCanceledException">The download took longer than 30 seconds.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<IUserMessage> SendImageAsync(this IMessageChannel channel, string url,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return SendImageAsync(channel, url, ImageDownloader, cancellationToken);
    }

    // Takes the downloader as a parameter so tests can send an image without a network call.
    internal static async Task<IUserMessage> SendImageAsync(IMessageChannel channel, string url,
        ImageDownloader imageDownloader, CancellationToken cancellationToken = default)
    {
        var bytes = await imageDownloader.DownloadAsync(url, cancellationToken).ConfigureAwait(false);
        using var stream = new MemoryStream(bytes, writable: false);

        return await channel.SendFileAsync(stream, "image.png",
            options: new RequestOptions { CancelToken = cancellationToken }).ConfigureAwait(false);
    }
}
