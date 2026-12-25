namespace BusinessLayer.Service;

/// <summary>The logged-in caller. UserId is null when the login has no matching shop user.</summary>
public record CurrentUser(int? UserId, bool IsAdmin)
{
    public bool CanAccess(int ownerId) => IsAdmin || UserId == ownerId;
}

public interface ICurrentUserService
{
    /// <summary>Returns the caller taken from the login, or null when nobody is logged in.</summary>
    Task<CurrentUser?> GetAsync();
}
