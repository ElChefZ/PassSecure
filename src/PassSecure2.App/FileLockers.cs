using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PassSecure2.App;

/// <summary>
/// Descobre quais programas estão com arquivos da pasta abertos e os fecha, para a pasta poder ser
/// trancada. Três sinais, porque muitos programas (Bloco de Notas, por exemplo) leem o arquivo e
/// soltam, sem deixá-lo "em uso":
///  1. o arquivo está travado pelo programa (Restart Manager do Windows);
///  2. o programa foi aberto com um caminho da pasta na linha de comando (duplo clique no arquivo);
///  3. o título da janela principal mostra o nome de um arquivo da pasta.
/// Primeiro pede para fechar normalmente; quem não fechar no prazo é encerrado à força (o que não
/// foi salvo nesse programa se perde). Nunca toca no Explorador, em serviços, em processos críticos
/// do Windows nem no próprio app.
/// </summary>
internal static class FileLockers
{
    private const int ErrorMoreData = 234;
    private const int MaxFiles = 500;

    // Tipos do Restart Manager que NÃO podem ser fechados.
    private const int RmService = 3, RmExplorer = 4, RmCritical = 1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string strServiceShortName;
        public int ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)] public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint pSessionHandle);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames,
        uint nApplications, [In] RM_UNIQUE_PROCESS[]? rgApplications, uint nServices, string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo,
        [In, Out] RM_PROCESS_INFO[]? rgAffectedApps, ref uint lpdwRebootReasons);

    /// <summary>Processos (que podem ser fechados) usando algum dos arquivos.</summary>
    private static List<int> FindProcesses(IReadOnlyList<string> files)
    {
        var pids = new List<int>();
        if (files.Count == 0) return pids;
        if (RmStartSession(out uint handle, 0, new StringBuilder(64)) != 0) return pids;
        try
        {
            var names = files.Take(MaxFiles).ToArray();
            if (RmRegisterResources(handle, (uint)names.Length, names, 0, null, 0, null) != 0) return pids;

            uint needed, count = 0, reasons = 0;
            int rc = RmGetList(handle, out needed, ref count, null, ref reasons);
            if (rc != ErrorMoreData || needed == 0) return pids;

            var infos = new RM_PROCESS_INFO[needed];
            count = needed;
            if (RmGetList(handle, out needed, ref count, infos, ref reasons) != 0) return pids;

            for (int i = 0; i < count; i++)
            {
                if (infos[i].ApplicationType is RmService or RmExplorer or RmCritical) continue;
                pids.Add(infos[i].Process.dwProcessId);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
        finally { RmEndSession(handle); }
        return pids;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass,
        IntPtr processInformation, int processInformationLength, out int returnLength);

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const int ProcessCommandLineInformation = 60;

    /// <summary>Linha de comando de outro processo (null se o Windows não deixar ler).</summary>
    private static string? CommandLineOf(int pid)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            NtQueryInformationProcess(handle, ProcessCommandLineInformation, IntPtr.Zero, 0, out int length);
            if (length <= 0 || length > 1 << 20) return null;
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                if (NtQueryInformationProcess(handle, ProcessCommandLineInformation, buffer, length, out _) != 0) return null;
                // UNICODE_STRING: Length (2 bytes) | MaximumLength (2) | [alinhamento] | ponteiro para o texto
                int bytes = (ushort)Marshal.ReadInt16(buffer);
                var text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                return text == IntPtr.Zero || bytes == 0 ? null : Marshal.PtrToStringUni(text, bytes / 2);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        catch (Exception) { return null; }
        finally { CloseHandle(handle); }
    }

    /// <summary>Programas com janela que mostram a pasta na linha de comando ou um arquivo dela no título.</summary>
    private static List<int> FindByCommandLineOrTitle(string folder, IReadOnlyList<string> files, bool byTitle)
    {
        var pids = new List<int>();
        var prefix = folder.TrimEnd('\\', '/') + "\\";
        // Só nomes com extensão e um tamanho mínimo, para um título qualquer não bater por acaso.
        var names = files.Select(f => System.IO.Path.GetFileName(f))
            .Where(n => n.Length >= 5 && n.Contains('.'))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.SessionId == 0 || process.MainWindowHandle == IntPtr.Zero) continue;
                var title = process.MainWindowTitle;
                bool match = byTitle && title.Length > 0 && names.Any(n => title.Contains(n, StringComparison.OrdinalIgnoreCase));
                if (!match)
                {
                    var commandLine = CommandLineOf(process.Id);
                    match = commandLine != null && commandLine.Contains(prefix, StringComparison.OrdinalIgnoreCase);
                }
                if (match) pids.Add(process.Id);
            }
            catch (Exception) { /* processo fechou ou é protegido */ }
            finally { process.Dispose(); }
        }
        return pids;
    }

    /// <summary>Fecha os programas que estão com arquivos da pasta abertos.</summary>
    /// <param name="grace">Tempo para o programa fechar sozinho antes de ser encerrado à força (zero = na hora).</param>
    /// <returns>Nomes dos programas fechados.</returns>
    /// <param name="byTitle">Também considerar o título da janela (menos preciso).</param>
    public static IReadOnlyList<string> CloseProgramsUsing(string folder, IReadOnlyList<string> files, TimeSpan grace, bool byTitle)
    {
        var closed = new List<string>();
        var processes = new List<Process>();
        foreach (var pid in FindProcesses(files).Concat(FindByCommandLineOrTitle(folder, files, byTitle)).Distinct())
        {
            try
            {
                if (pid == Environment.ProcessId || pid <= 4) continue;
                var process = Process.GetProcessById(pid);
                if (process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) { process.Dispose(); continue; }
                processes.Add(process);
            }
            catch (Exception) { /* já fechou */ }
        }
        if (processes.Count == 0) return closed;

        if (grace > TimeSpan.Zero)
        {
            foreach (var p in processes)
            {
                try { p.CloseMainWindow(); }
                catch (Exception) { }
            }
            var deadline = DateTime.UtcNow + grace;
            while (DateTime.UtcNow < deadline && processes.Any(IsRunning)) Thread.Sleep(200);
        }

        foreach (var p in processes)
        {
            string name = "";
            try
            {
                name = p.ProcessName;
                if (IsRunning(p))
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
                closed.Add(name);
            }
            catch (Exception) { /* sem permissão para fechar (programa de outro usuário ou do sistema) */ }
            finally { p.Dispose(); }
        }
        return closed;
    }

    private static bool IsRunning(Process p)
    {
        try { return !p.HasExited; }
        catch (Exception) { return false; }
    }
}
