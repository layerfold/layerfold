using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>Um monitor: nome do dispositivo (ex.: \.\DISPLAY2, estável entre execuções), área e se é o principal.</summary>
public sealed record InfoTela(string Dispositivo, Retangulo Area, bool Principal)
{
    /// <summary>Área sem a barra de tarefas.</summary>
    public Retangulo AreaTrabalho { get; init; }
}

/// <summary>Monitores conectados.</summary>
public static class Telas
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize; public Retangulo Monitor, Trabalho; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Dispositivo;
    }

    private delegate bool MonitorEnumProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr d);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc cb, IntPtr d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfoEx mi);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);

    /// <summary>Monitores em ordem: o principal primeiro, depois da esquerda para a direita.</summary>
    public static List<InfoTela> Listar()
    {
        var lista = new List<InfoTela>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, _, _, _) =>
        {
            if (Info(m) is { } t) lista.Add(t);
            return true;
        }, IntPtr.Zero);
        return lista.OrderByDescending(t => t.Principal).ThenBy(t => t.Area.Esquerda).ToList();
    }

    /// <summary>Dispositivo do monitor onde a janela está.</summary>
    public static string DeJanela(IntPtr h) => Info(MonitorFromWindow(h, 2))?.Dispositivo ?? "";

    private static InfoTela? Info(IntPtr m)
    {
        var mi = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        return GetMonitorInfo(m, ref mi) ? new InfoTela(mi.Dispositivo, mi.Monitor, (mi.Flags & 1) != 0) { AreaTrabalho = mi.Trabalho } : null;
    }
}
