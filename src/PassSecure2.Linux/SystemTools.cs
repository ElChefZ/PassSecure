using System.Diagnostics;

namespace PassSecure2.Linux;

/// <summary>Roda ferramentas do sistema (busctl, gdbus, hyprctl...) sem shell: cada argumento vai separado.</summary>
internal static class SystemTools
{
    public readonly record struct Result(int ExitCode, string Output, string Error);

    public static Result Run(string file, IEnumerable<string> args, int timeoutMs = 5000)
    {
        var psi = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return new Result(-1, "", "não iniciou");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(true); } catch (Exception) { }
                return new Result(-1, "", "tempo esgotado");
            }
            return new Result(process.ExitCode, output.Result, error.Result);
        }
        catch (System.ComponentModel.Win32Exception ex) { return new Result(-1, "", ex.Message); }
    }

    /// <summary>Abre um programa e segue sem esperar.</summary>
    public static bool Launch(string file, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var process = Process.Start(psi);
            return process != null;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
