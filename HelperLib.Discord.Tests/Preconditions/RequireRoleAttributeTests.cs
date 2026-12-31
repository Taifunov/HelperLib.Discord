using Discord;
using Discord.Commands;
using HelperLib.Discord.Tests.Mocks;
using Moq;
using RequireRoleAttribute = HelperLib.Discord.Preconditions.RequireRoleAttribute;

namespace HelperLib.Discord.Tests.Preconditions;

public class RequireRoleAttributeTests
{
    private const ulong RequiredRoleId = 20;

    [Fact]
    public async Task CheckPermissionsAsync_returns_error_when_user_is_not_a_guild_user()
    {
        var result = await CheckAsync(new RequireRoleAttribute(RequiredRoleId), new Mock<IUser>().Object);

        Assert.False(result.IsSuccess);
        Assert.Equal("This command can only be used in a server.", result.ErrorReason);
    }

    [Fact]
    public async Task CheckPermissionsAsync_returns_success_when_user_has_required_role()
    {
        var user = DiscordMockBuilder.CreateGuildUser(10, RequiredRoleId);

        var result = await CheckAsync(new RequireRoleAttribute(RequiredRoleId), user);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task CheckPermissionsAsync_returns_configured_error_when_user_lacks_required_role()
    {
        var user = DiscordMockBuilder.CreateGuildUser(10);

        var result = await CheckAsync(new RequireRoleAttribute(RequiredRoleId, "blocked"), user);

        Assert.False(result.IsSuccess);
        Assert.Equal("blocked", result.ErrorReason);
    }

    private static Task<PreconditionResult> CheckAsync(RequireRoleAttribute attribute, IUser user)
    {
        var context = new Mock<ICommandContext>();
        context.Setup(mock => mock.User).Returns(user);
        return attribute.CheckPermissionsAsync(context.Object, null!, null!);
    }
}
