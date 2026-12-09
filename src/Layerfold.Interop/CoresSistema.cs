using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>
/// Cores do Windows: paleta de destaque (8 tons, formato do registro) e atualização imediata do DWM.
/// O DWM só relê a cor das bordas/barras de título por uma função não documentada (a mesma que o app
/// Configurações usa: dwmapi #127/#131). Se ela não existir, a cor aparece no próximo login.
/// </summary>
public static class CoresSistema
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ParametrosCor
    {
        public uint Cor, Brilho, BalancoCor, BalancoBrilho, BalancoDesfoque, Reflexo, Opaco;
    }

    [DllImport("dwmapi.dll", EntryPoint = "#127")] private static extern int DwmGetColorizationParameters(out ParametrosCor p);
    [DllImport("dwmapi.dll", EntryPoint = "#131")] private static extern int DwmSetColorizationParameters(ref ParametrosCor p, uint naoUsado);

    /// <summary>Aplica já a cor do DWM (0xRRGGBB). Silencioso se a função não existir.</summary>
    public static void AtualizarDwm(uint rgb)
    {
        try
        {
            if (DwmGetColorizationParameters(out var p) != 0) return;
            p.Cor = 0xC4000000 | (rgb & 0xFFFFFF);
            p.Brilho = p.Cor;
            DwmSetColorizationParameters(ref p, 0);
        }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>0xRRGGBB → 0xAABBGGRR (formato de AccentColor/AccentColorMenu).</summary>
    public static int Abgr(uint rgb) => unchecked((int)(0xFF000000 | (rgb & 0xFF) << 16 | (rgb & 0xFF00) | (rgb >> 16 & 0xFF)));

    /// <summary>0xRRGGBB → 0xC4RRGGBB (ColorizationColor).</summary>
    public static int Argb(uint rgb) => unchecked((int)(0xC4000000 | (rgb & 0xFFFFFF)));

    /// <summary>Tons da cor (do mais claro ao mais escuro); o índice 3 é a própria cor.</summary>
    public static uint[] Tons(uint rgb)
    {
        double[] f = [0.55, 0.35, 0.18, 0, -0.2, -0.38, -0.55];
        var tons = f.Select(x => Ajustar(rgb, x)).ToList();
        tons.Add(0x7A7574); // o oitavo tom do Windows é um cinza fixo
        return tons.ToArray();
    }

    /// <summary>AccentPalette: 8 cores em RGBA (32 bytes).</summary>
    public static byte[] Paleta(uint rgb)
    {
        var b = new byte[32];
        var t = Tons(rgb);
        for (int i = 0; i < 8; i++)
        {
            b[i * 4] = (byte)(t[i] >> 16); b[i * 4 + 1] = (byte)(t[i] >> 8); b[i * 4 + 2] = (byte)t[i]; b[i * 4 + 3] = 0xFF;
        }
        return b;
    }

    /// <summary>Clareia (x &gt; 0, rumo ao branco) ou escurece (x &lt; 0, rumo ao preto).</summary>
    private static uint Ajustar(uint rgb, double x)
    {
        uint C(int d)
        {
            double c = (rgb >> d) & 0xFF;
            c = x >= 0 ? c + (255 - c) * x : c * (1 + x);
            return (uint)Math.Clamp(Math.Round(c), 0, 255);
        }
        return C(16) << 16 | C(8) << 8 | C(0);
    }
}
