using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>
/// Coloca uma janela ATRÁS dos ícones da área de trabalho (papel de parede animado), sem injeção.
/// Técnica conhecida (a mesma ideia do Lively Wallpaper, escrita aqui do zero): a mensagem 0x052C faz o
/// Progman criar uma janela WorkerW atrás dos ícones; nossa janela vira filha dela.
/// - Windows 10 / Windows 11 até 23H2: a WorkerW é irmã da janela que contém SHELLDLL_DefView.
/// - Windows 11 24H2+: a WorkerW passou a ser filha do Progman; a janela vai para dentro do Progman, logo
///   abaixo de SHELLDLL_DefView (ícones).
/// </summary>
public static class FundoDesktop
{
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? c, string? t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr pai, IntPtr depois, string? c, string? t);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr filho, IntPtr pai);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int a, uint f);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Retangulo r);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);

    /// <summary>Onde pendurar a janela: o pai e, no modo 24H2, a janela dos ícones (para ficar logo abaixo dela).</summary>
    public sealed record Destino(IntPtr Pai, IntPtr Icones, bool Modo24H2);

    public static Destino? Encontrar()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return null;
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0x2 /*ABORTIFHUNG*/, 1000, out _);
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0x2, 1000, out _);

        // Windows 11 24H2+: WorkerW e SHELLDLL_DefView dentro do próprio Progman.
        var defViewNoProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        var workerNoProgman = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (defViewNoProgman != IntPtr.Zero && workerNoProgman != IntPtr.Zero)
            return new Destino(progman, defViewNoProgman, true);

        // Clássico: WorkerW irmã da janela que tem SHELLDLL_DefView.
        IntPtr worker = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                worker = FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
            return worker == IntPtr.Zero;
        }, IntPtr.Zero);
        return worker != IntPtr.Zero ? new Destino(worker, IntPtr.Zero, false) : null;
    }

    /// <summary>Pendura a janela atrás dos ícones, cobrindo o retângulo (coordenadas de tela).</summary>
    public static bool Anexar(IntPtr janela, Destino d, Retangulo tela)
    {
        if (!IsWindow(d.Pai)) return false;
        long estilo = GetWindowLongPtr(janela, -16).ToInt64();
        estilo = (estilo | 0x40000000 /*WS_CHILD*/) & ~0x80000000L /*WS_POPUP*/ & ~0x00C00000L /*WS_CAPTION*/ & ~0x00040000L /*WS_THICKFRAME*/;
        SetWindowLongPtr(janela, -16, new IntPtr(estilo));
        long ex = GetWindowLongPtr(janela, -20).ToInt64() | 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/;
        SetWindowLongPtr(janela, -20, new IntPtr(ex));
        SetParent(janela, d.Pai);
        // Coordenadas relativas ao pai (que cobre a tela virtual inteira).
        GetWindowRect(d.Pai, out var p);
        IntPtr depois = d.Modo24H2 ? d.Icones : IntPtr.Zero; // 24H2: logo abaixo dos ícones
        SetWindowPos(janela, depois, tela.Esquerda - p.Esquerda, tela.Topo - p.Topo, tela.Largura, tela.Altura,
            0x0010 /*NOACTIVATE*/ | 0x0040 /*SHOWWINDOW*/ | (d.Modo24H2 ? 0u : 0x0004u /*NOZORDER*/));
        return true;
    }
}
