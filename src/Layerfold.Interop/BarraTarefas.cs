using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>Uma barra de tarefas (principal ou de outro monitor) e as janelas internas que nos interessam.</summary>
/// <param name="Notificacao">Área à direita (TrayNotifyWnd na principal, ClockButton nas outras), se houver.</param>
public sealed record InfoBarra(IntPtr Janela, bool Principal, IntPtr ListaTarefas, IntPtr PaiLista, IntPtr Notificacao, string Tela);

/// <summary>Localiza e manipula as barras de tarefas do Explorer (Windows 10), sem injeção.</summary>
public static class BarraTarefas
{
    public const uint WM_DWMCOMPOSITIONCHANGED = 0x031E;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr pai, IntPtr depois, string? cls, string? nome);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int a, uint f);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr h, ref Ponto p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [StructLayout(LayoutKind.Sequential)] private struct Ponto { public int X, Y; }

    /// <summary>Todas as barras visíveis: a principal (Shell_TrayWnd) e as dos outros monitores.</summary>
    public static List<InfoBarra> Encontrar()
    {
        var lista = new List<InfoBarra>();
        var p = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        if (p != IntPtr.Zero)
        {
            var rebar = FindWindowEx(p, IntPtr.Zero, "ReBarWindow32", null);
            var sw = rebar == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
            var tl = sw == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(sw, IntPtr.Zero, "MSTaskListWClass", null);
            lista.Add(new InfoBarra(p, true, tl, sw, FindWindowEx(p, IntPtr.Zero, "TrayNotifyWnd", null), Telas.DeJanela(p)));
        }
        for (var s = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_SecondaryTrayWnd", null); s != IntPtr.Zero;
             s = FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null))
        {
            var worker = FindWindowEx(s, IntPtr.Zero, "WorkerW", null);
            var tl = worker == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(worker, IntPtr.Zero, "MSTaskListWClass", null);
            lista.Add(new InfoBarra(s, false, tl, worker, FindWindowEx(s, IntPtr.Zero, "ClockButton", null), Telas.DeJanela(s)));
        }
        return lista.Where(b => Janelas.IsWindowVisible(b.Janela)).ToList();
    }

    public static bool Horizontal(IntPtr barra)
    {
        var r = Janelas.Retangulo(barra);
        return r.Largura >= r.Altura;
    }

    /// <summary>Pede ao Explorer para redesenhar a barra com o efeito padrão dele (desfaz SetWindowCompositionAttribute).</summary>
    public static void RestaurarEfeito(IntPtr barra) =>
        SendMessageTimeout(barra, WM_DWMCOMPOSITIONCHANGED, (IntPtr)1, IntPtr.Zero, 0x2 /*ABORTIFHUNG*/, 500, out _);

    /// <summary>Move uma janela filha para (x, y) relativos ao pai, sem mudar tamanho, ordem ou foco.</summary>
    public static void MoverFilha(IntPtr h, int x, int y) =>
        SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, 0x1 /*NOSIZE*/ | 0x4 /*NOZORDER*/ | 0x10 /*NOACTIVATE*/ | 0x4000 /*ASYNCWINDOWPOS*/);

    /// <summary>Posição atual de uma janela filha relativa ao pai.</summary>
    public static (int X, int Y) PosicaoNoPai(IntPtr filha, IntPtr pai)
    {
        var r = Janelas.Retangulo(filha);
        var p = new Ponto { X = r.Esquerda, Y = r.Topo };
        ScreenToClient(pai, ref p);
        return (p.X, p.Y);
    }

    /// <summary>Retângulo do botão Iniciar desta barra (tela), se existir.</summary>
    public static Retangulo? BotaoIniciar(IntPtr barra)
    {
        var s = FindWindowEx(barra, IntPtr.Zero, "Start", null);
        return s == IntPtr.Zero || !Janelas.IsWindowVisible(s) ? null : Janelas.Retangulo(s);
    }

    public static IntPtr Monitor(IntPtr h) => MonitorFromWindow(h, 2 /*NEAREST*/);
}
