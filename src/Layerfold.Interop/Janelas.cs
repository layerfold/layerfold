using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Layerfold.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Retangulo
{
    public int Esquerda, Topo, Direita, Base;
    public readonly int Largura => Direita - Esquerda;
    public readonly int Altura => Base - Topo;
    public readonly bool Vazio => Largura <= 0 || Altura <= 0;
    public override readonly string ToString() => $"({Esquerda},{Topo} {Largura}x{Altura})";
}

/// <summary>Consultas e operações sobre janelas de nível superior (de qualquer processo, sem injeção).</summary>
public static class Janelas
{
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const long WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_CHILD = 0x40000000, WS_POPUP = 0x80000000;
    public const long WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;

    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;

    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Retangulo r);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo mi);
    [DllImport("user32.dll")] private static extern int GetWindowRgnBox(IntPtr h, out Retangulo r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Retangulo r, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int cbSize; public Retangulo Monitor, Trabalho; public uint Flags; }

    public static List<IntPtr> TodasDeNivelSuperior()
    {
        var lista = new List<IntPtr>();
        EnumWindows((h, _) => { lista.Add(h); return true; }, IntPtr.Zero);
        return lista;
    }

    public static long Estilo(IntPtr h) => GetWindowLongPtr(h, GWL_STYLE).ToInt64();
    public static long EstiloEx(IntPtr h) => GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();

    public static uint Processo(IntPtr h) { GetWindowThreadProcessId(h, out var pid); return pid; }

    public static string Classe(IntPtr h)
    {
        var sb = new StringBuilder(256);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    public static string NomeProcesso(uint pid)
    {
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName + ".exe"; }
        catch { return ""; }
    }

    public static bool EhRaiz(IntPtr h) => GetAncestor(h, 2 /* GA_ROOT */) == h;

    public static Retangulo Retangulo(IntPtr h) { GetWindowRect(h, out var r); return r; }

    /// <summary>Área visível (sem as bordas invisíveis de redimensionamento do Windows 10).</summary>
    public static Retangulo MolduraVisivel(IntPtr h)
    {
        if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out Retangulo r, Marshal.SizeOf<Retangulo>()) == 0 && !r.Vazio)
            return r;
        return Retangulo(h);
    }

    /// <summary>Janelas "escondidas" pelo DWM (apps UWP suspensos, outras áreas de trabalho virtuais).</summary>
    public static bool Oculta(IntPtr h) => DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int v, sizeof(int)) == 0 && v != 0;

    public static double Escala(IntPtr h)
    {
        try { var d = GetDpiForWindow(h); return d == 0 ? 1 : d / 96.0; }
        catch (EntryPointNotFoundException) { return 1; }
    }

    /// <summary>Verdadeiro se a janela cobre o monitor inteiro (tela cheia, jogos, vídeos).</summary>
    public static bool TelaCheia(IntPtr h)
    {
        var mi = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;
        var r = Retangulo(h);
        return r.Esquerda <= mi.Monitor.Esquerda && r.Topo <= mi.Monitor.Topo && r.Direita >= mi.Monitor.Direita && r.Base >= mi.Monitor.Base;
    }

    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out Retangulo r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Ponto p);
    [StructLayout(LayoutKind.Sequential)] private struct Ponto { public int X, Y; }

    private static readonly HashSet<string> ClassesTituloSistema = ["CabinetWClass", "ExploreWClass", "ApplicationFrameWindow"]; // Explorer e apps da Loja

    /// <summary>
    /// Verdadeiro se o próprio programa desenha a barra de título (Chrome, VS Code, Office, apps WPF/Electron):
    /// a área de cliente começa no topo da moldura. Nesses casos a região recorta os quatro cantos.
    /// Falso quando o DWM desenha a barra (Explorer, apps clássicos): no Windows 10 o DWM ignora a
    /// região na barra de título e os cantos de cima continuam quadrados.
    /// </summary>
    public static bool TituloProprio(IntPtr h)
    {
        // O Explorer estende a moldura do DWM para dentro da janela: a área de cliente começa no topo, mas a
        // barra de título continua sendo desenhada pelo DWM (e não é recortada). Medido no Windows 10 21H2.
        if (ClassesTituloSistema.Contains(Classe(h))) return false;
        if (!GetClientRect(h, out _)) return false;
        var p = new Ponto();
        if (!ClientToScreen(h, ref p)) return false;
        return p.Y <= MolduraVisivel(h).Topo + 1;
    }

    /// <summary>Tipo de região atual: 0 = erro/sem região, 1 = nula, 2 = simples, 3 = complexa.</summary>
    public static int TipoRegiao(IntPtr h, out Retangulo caixa) => GetWindowRgnBox(h, out caixa);
}

/// <summary>Consultas extras usadas pelo papel de parede animado.</summary>
public static class JanelasExtra
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out EstadoEnergia e);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct EstadoEnergia { public byte LinhaAc, Bateria, Percentual, EconomiaAtiva; public int Segundos, SegundosCompleta; }

    private static readonly HashSet<string> ClassesShell = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    public static IntPtr Frente() => GetForegroundWindow();
    public static bool EhDesktopOuBarra(IntPtr h) => ClassesShell.Contains(Janelas.Classe(h));
    /// <summary>Verdadeiro se o PC está funcionando na bateria (sem tomada).</summary>
    public static bool NaBateria() => GetSystemPowerStatus(out var e) && e.LinhaAc == 0;
}
