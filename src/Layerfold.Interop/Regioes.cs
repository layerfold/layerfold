using System.Runtime.InteropServices;
using Layerfold.Core.Geometria;

namespace Layerfold.Interop;

/// <summary>Monta e aplica regiões arredondadas em janelas de qualquer processo.</summary>
public static class Regioes
{
    private const int RGN_DIFF = 4;

    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);
    [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr dst, IntPtr a, IntPtr b, int modo);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool SetRectRgn(IntPtr r, int x1, int y1, int x2, int y2);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redesenhar);

    /// <summary>
    /// Cria uma região com o retângulo (x, y, w, h) — em coordenadas da janela — menos os pixels de canto
    /// que a máscara considera fora. Quem chama é dono do handle devolvido.
    /// </summary>
    public static IntPtr Criar(int x, int y, int w, int h, MascaraCanto m, double limiar = MascaraCanto.LimiarRegiao, bool superiores = true)
    {
        var rgn = CreateRectRgn(x, y, x + w, y + h);
        int r = Math.Min(m.Raio, Math.Min(w, h) / 2);
        if (r <= 0) return rgn;
        var tmp = CreateRectRgn(0, 0, 0, 0);
        try
        {
            for (int linha = 0; linha < r; linha++)
            {
                int fora = Math.Min(m.ExcluidosNaLinha(linha, limiar), r);
                if (fora == 0) break;
                int topo = y + linha, base_ = y + h - 1 - linha;
                if (superiores)
                {
                    Subtrair(rgn, tmp, x, topo, x + fora, topo + 1);             // sup. esquerdo
                    Subtrair(rgn, tmp, x + w - fora, topo, x + w, topo + 1);     // sup. direito
                }
                Subtrair(rgn, tmp, x, base_, x + fora, base_ + 1);               // inf. esquerdo
                Subtrair(rgn, tmp, x + w - fora, base_, x + w, base_ + 1);       // inf. direito
            }
        }
        finally { DeleteObject(tmp); }
        return rgn;
    }

    private static void Subtrair(IntPtr rgn, IntPtr tmp, int x1, int y1, int x2, int y2)
    {
        SetRectRgn(tmp, x1, y1, x2, y2);
        CombineRgn(rgn, rgn, tmp, RGN_DIFF);
    }

    /// <summary>Une várias regiões numa só (a primeira recebe o resultado; as demais são apagadas).</summary>
    public static IntPtr Unir(IReadOnlyList<IntPtr> partes)
    {
        var r = partes[0];
        for (int i = 1; i < partes.Count; i++) { CombineRgn(r, r, partes[i], 2 /* RGN_OR */); DeleteObject(partes[i]); }
        return r;
    }

    /// <summary>Aplica a região. Em caso de sucesso o sistema passa a ser dono do handle.</summary>
    public static bool Aplicar(IntPtr hwnd, IntPtr rgn)
    {
        if (SetWindowRgn(hwnd, rgn, true) != 0) return true;
        DeleteObject(rgn);
        return false;
    }

    public static void Remover(IntPtr hwnd) => SetWindowRgn(hwnd, IntPtr.Zero, true);
}
