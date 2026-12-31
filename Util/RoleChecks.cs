using Discord;

namespace HelperLib.Discord.Util;

/// <summary>
/// Checks whether a guild member holds given roles.
/// </summary>
public static class RoleChecks
{
    /// <summary>Checks whether a member holds at least one of the roles.</summary>
    /// <param name="user">The guild member.</param>
    /// <param name="roleIds">The role ids to look for.</param>
    /// <returns><see langword="true"/> when the member holds any of the roles; <see langword="false"/> when <paramref name="roleIds"/> is empty.</returns>
    public static bool HasRolesAny(IGuildUser user, params ReadOnlySpan<ulong> roleIds)
    {
        foreach (var heldRoleId in user.RoleIds)
        {
            if (roleIds.Contains(heldRoleId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Checks whether a member holds every one of the roles.</summary>
    /// <param name="user">The guild member.</param>
    /// <param name="roleIds">The role ids to look for.</param>
    /// <returns><see langword="true"/> when the member holds all of the roles, including when <paramref name="roleIds"/> is empty.</returns>
    public static bool HasRolesAll(IGuildUser user, params ReadOnlySpan<ulong> roleIds)
    {
        var heldRoleIds = user.RoleIds;
        foreach (var roleId in roleIds)
        {
            if (!heldRoleIds.Contains(roleId))
            {
                return false;
            }
        }

        return true;
    }
}
