public static class AuditUserContext
{
    // Current local user's in-game name
    public static string CurrentUserName { get; private set; }

    // Called from XRINetworkPlayer once the local player's name is known
    public static void SetUserName(string userName)
    {
        if (string.IsNullOrEmpty(userName))
            return;

        CurrentUserName = userName;
    }
}
