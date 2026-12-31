using HelperLib.Discord.Util;
using static HelperLib.Discord.Tests.Mocks.DiscordMockBuilder;

namespace HelperLib.Discord.Tests.Util;

public class RoleChecksTests
{
    [Fact]
    public void HasRolesAny_returns_true_when_user_has_any_requested_role()
    {
        var user = CreateGuildUser(10, 20);

        var hasRole = RoleChecks.HasRolesAny(user, 20, 30);

        Assert.True(hasRole);
    }

    [Fact]
    public void HasRolesAny_returns_false_when_user_has_none_of_the_requested_roles()
    {
        var user = CreateGuildUser(10, 20);

        var hasRole = RoleChecks.HasRolesAny(user, 30, 40);

        Assert.False(hasRole);
    }

    [Fact]
    public void HasRolesAll_returns_true_when_user_has_every_requested_role()
    {
        var user = CreateGuildUser(10, 20, 30);

        var hasRoles = RoleChecks.HasRolesAll(user, 10, 30);

        Assert.True(hasRoles);
    }

    [Fact]
    public void HasRolesAll_returns_false_when_user_is_missing_a_requested_role()
    {
        var user = CreateGuildUser(10);

        var hasRoles = RoleChecks.HasRolesAll(user, 10, 20);

        Assert.False(hasRoles);
    }

    [Fact]
    public void HasRolesAny_accepts_a_single_role_id()
    {
        var user = CreateGuildUser(10, 20);

        Assert.True(RoleChecks.HasRolesAny(user, 10));
        Assert.False(RoleChecks.HasRolesAny(user, 30));
    }

    [Fact]
    public void HasRolesAny_returns_false_when_no_role_ids_are_requested()
    {
        var user = CreateGuildUser(10, 20);

        var hasRole = RoleChecks.HasRolesAny(user);

        Assert.False(hasRole);
    }

    [Fact]
    public void HasRolesAll_accepts_a_single_role_id()
    {
        var user = CreateGuildUser(10, 20);

        Assert.True(RoleChecks.HasRolesAll(user, 10));
        Assert.False(RoleChecks.HasRolesAll(user, 30));
    }

    [Fact]
    public void HasRolesAll_returns_true_when_no_role_ids_are_requested()
    {
        var user = CreateGuildUser(10, 20);

        var hasRoles = RoleChecks.HasRolesAll(user);

        Assert.True(hasRoles);
    }

    [Fact]
    public void HasRolesAll_returns_true_for_duplicate_requested_role_ids_the_user_holds()
    {
        var user = CreateGuildUser(10);

        var hasRoles = RoleChecks.HasRolesAll(user, 10, 10);

        Assert.True(hasRoles);
    }
}
