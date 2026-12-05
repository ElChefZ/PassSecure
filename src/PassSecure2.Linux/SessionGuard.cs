using PassSecure2.Core.Localization;
using System.Diagnostics;

namespace PassSecure2.Linux;

/// <summary>
/// Tranca as pastas abertas antes de o PC dormir, desligar ou reiniciar. Segura uma "trava de atraso" do
/// systemd-logind (systemd-inhibit --mode=delay) e escuta os avisos PrepareForSleep / PrepareForShutdown.
/// Ao receber o aviso, tranca e só então solta a trava, liberando o sistema. O logind espera no máximo
/// alguns segundos (InhibitDelayMaxSec, 5 s por padrão).
/// </summary>
internal sealed class SessionGuard : IDisposable
{
    private readonly Action<bool> _lockAll; // true = desligamento (não volta)
    private Process? _inhibitor;
    private Process? _monitor;
    private bool _disposed;

    public SessionGuard(Action<bool> lockAll)
    {
        _lockAll = lockAll;
        TakeInhibitor();
        StartMonitor();
    }

    private void TakeInhibitor()
    {
        if (_disposed || _inhibitor is { HasExited: false }) return;
        try
        {
            var psi = new ProcessStartInfo("systemd-inhibit") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "--what=sleep:shutdown", "--mode=delay", "--who=PassSecure", "--why=PassSecure is locking protected folders", "sleep", "infinity" })
                psi.ArgumentList.Add(a);
            _inhibitor = Process.Start(psi);
        }
        catch (Exception) { _inhibitor = null; }
    }

    private void ReleaseInhibitor()
    {
        try { if (_inhibitor is { HasExited: false }) _inhibitor.Kill(true); } catch (Exception) { }
        _inhibitor = null;
    }

    private void StartMonitor()
    {
        try
        {
            var psi = new ProcessStartInfo("gdbus") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "monitor", "--system", "--dest", "org.freedesktop.login1", "--object-path", "/org/freedesktop/login1" })
                psi.ArgumentList.Add(a);
            _monitor = Process.Start(psi);
        }
        catch (Exception) { _monitor = null; return; }
        if (_monitor == null) return;

        var monitor = _monitor;
        new Thread(() =>
        {
            try
            {
                string? line;
                while ((line = monitor.StandardOutput.ReadLine()) != null)
                {
                    bool sleep = line.Contains("PrepareForSleep (true", StringComparison.Ordinal);
                    bool shutdown = line.Contains("PrepareForShutdown (true", StringComparison.Ordinal);
                    if (sleep || shutdown)
                    {
                        try { _lockAll(shutdown); } catch (Exception) { }
                        ReleaseInhibitor();
                    }
                    else if (line.Contains("PrepareForSleep (false", StringComparison.Ordinal))
                    {
                        TakeInhibitor(); // acordou: volta a vigiar
                    }
                }
            }
            catch (Exception) { }
        }) { IsBackground = true, Name = "PassSecure logind monitor" }.Start();
    }

    public void Dispose()
    {
        _disposed = true;
        ReleaseInhibitor();
        try { if (_monitor is { HasExited: false }) _monitor.Kill(true); } catch (Exception) { }
    }
}
