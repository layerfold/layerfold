using System.Runtime.InteropServices;

namespace Layerfold.Interop;

public enum EfeitoFundo
{
    Nenhum = 0,
    Gradiente = 1,
    GradienteTransparente = 2,
    Desfoque = 3,       // ACCENT_ENABLE_BLURBEHIND
    Acrilico = 4,       // ACCENT_ENABLE_ACRYLICBLURBEHIND (1803+)
}

/// <summary>Efeitos de composição e recorte aplicáveis a uma janela (própria ou de terceiros).</summary>
public static class EfeitosJanela
{
    /// <summary>
    /// Aplica um efeito de fundo via SetWindowCompositionAttribute (API não documentada, presente do 10 1507 ao 11).
    /// </summary>
    /// <param name="corArgb">Cor de tinta no formato 0xAARRGGBB (usada por Gradiente e Acrílico).</param>
    public static bool DefinirFundo(IntPtr hwnd, EfeitoFundo efeito, uint corArgb = 0)
    {
        var accent = new Nativo.AccentPolicy
        {
            AccentState = (int)efeito,
            AccentFlags = efeito == EfeitoFundo.Nenhum ? 0 : 2, // 2 = usar a cor de tinta
            GradientColor = ArgbParaAbgr(corArgb),
        };
        int tamanho = Marshal.SizeOf<Nativo.AccentPolicy>();
        var ptr = Marshal.AllocHGlobal(tamanho);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var data = new Nativo.WindowCompositionAttributeData
            {
                Attribute = Nativo.WCA_ACCENT_POLICY,
                Data = ptr,
                SizeOfData = tamanho,
            };
            return Nativo.SetWindowCompositionAttribute(hwnd, ref data) != 0;
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    /// <summary>Recorta a janela com cantos arredondados (sem suavização). Tamanho em pixels físicos.</summary>
    public static void DefinirRegiaoArredondada(IntPtr hwnd, int largura, int altura, int raio)
    {
        if (raio <= 0)
        {
            RemoverRegiao(hwnd);
            return;
        }
        // +1 porque CreateRoundRectRgn exclui a borda direita/inferior.
        var rgn = Nativo.CreateRoundRectRgn(0, 0, largura + 1, altura + 1, raio * 2, raio * 2);
        if (Nativo.SetWindowRgn(hwnd, rgn, true) == 0)
            Nativo.DeleteObject(rgn); // em caso de sucesso o sistema passa a ser dono da região
    }

    public static void RemoverRegiao(IntPtr hwnd) => Nativo.SetWindowRgn(hwnd, IntPtr.Zero, true);

    /// <summary>Barra de título escura para janelas do sistema (só tem efeito a partir do 10 20H1).</summary>
    public static void DefinirModoEscuro(IntPtr hwnd, bool escuro)
    {
        int v = escuro ? 1 : 0;
        Nativo.DwmSetWindowAttribute(hwnd, 20, ref v, sizeof(int));
    }

    public static void TrazerParaFrente(IntPtr hwnd) => Nativo.SetForegroundWindow(hwnd);

    private static uint ArgbParaAbgr(uint argb)
    {
        uint a = (argb >> 24) & 0xFF, r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
        return (a << 24) | (b << 16) | (g << 8) | r;
    }
}
