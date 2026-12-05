namespace PassSecure2.Linux;

/// <summary>Notificações do sistema (org.freedesktop.Notifications, mostradas pela barra do Omarchy).</summary>
internal static class Notifier
{
    public static void Show(string body, bool warning = false, string title = "PassSecure")
    {
        var expire = warning ? "9000" : "5000";
        _ = Task.Run(() => SystemTools.Run("busctl",
            ["--user", "call", "org.freedesktop.Notifications", "/org/freedesktop/Notifications", "org.freedesktop.Notifications",
             "Notify", "susssasa{sv}i", "PassSecure", "0", "passsecure", title, body, "0", "0", expire], 4000));
    }
}
