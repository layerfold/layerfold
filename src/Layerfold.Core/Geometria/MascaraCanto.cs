namespace Layerfold.Core.Geometria;

/// <summary>
/// Cobertura de cada pixel do canto superior esquerdo por um círculo de raio <see cref="Raio"/>.
/// Os outros cantos são espelhos. Valor 1 = pixel totalmente dentro da janela, 0 = totalmente fora.
///
/// Uso:
/// - recorte (região): mantém só os pixels com cobertura ≥ <see cref="LimiarRegiao"/>;
/// - suavização: os pixels de borda (0 &lt; cobertura &lt; limiar) são pintados por cima com alfa = cobertura.
/// </summary>
public sealed class MascaraCanto
{
    /// <summary>Pixels com cobertura abaixo disso ficam fora da região (e são suavizados pela sobreposição).</summary>
    public const double LimiarRegiao = 0.999;
    private const int Amostras = 6; // 6x6 sub-amostras por pixel

    public int Raio { get; }
    private readonly double[] _cobertura;

    public MascaraCanto(int raio)
    {
        Raio = Math.Max(0, raio);
        _cobertura = new double[Raio * Raio];
        double r = Raio;
        for (int y = 0; y < Raio; y++)
        for (int x = 0; x < Raio; x++)
        {
            int dentro = 0;
            for (int sy = 0; sy < Amostras; sy++)
            for (int sx = 0; sx < Amostras; sx++)
            {
                double px = x + (sx + 0.5) / Amostras, py = y + (sy + 0.5) / Amostras;
                double dx = r - px, dy = r - py;
                if (dx * dx + dy * dy <= r * r) dentro++;
            }
            _cobertura[y * Raio + x] = dentro / (double)(Amostras * Amostras);
        }
    }

    /// <summary>Cobertura do pixel (x, y) do canto superior esquerdo (0 ≤ x, y &lt; Raio).</summary>
    public double Cobertura(int x, int y) => _cobertura[y * Raio + x];

    /// <summary>
    /// Quantos pixels, na linha <paramref name="y"/> do canto, ficam FORA da região a partir da borda.
    /// (Na linha, a cobertura cresce da borda para dentro.)
    /// </summary>
    public int ExcluidosNaLinha(int y, double limiar = LimiarRegiao)
    {
        int n = 0;
        while (n < Raio && Cobertura(n, y) < limiar) n++;
        return n;
    }
}

/// <summary>Contas da barra flutuante (sem dependência de Windows, para poder testar).</summary>
public static class GeometriaBarra
{
    /// <summary>Quanto a curva de raio <paramref name="r"/> invade, na horizontal, a linha a <paramref name="d"/> px da borda.</summary>
    public static double Invasao(int r, int d)
    {
        if (r <= 0 || d >= r) return 0;
        double dy = r - d - 0.5;
        return r - Math.Sqrt(Math.Max(0, r * (double)r - dy * dy));
    }

    /// <summary>
    /// Maior raio (até <paramref name="raio"/>) cuja curva não alcança o ícone do botão Iniciar.
    /// <paramref name="folga"/> = px livres entre a borda recortada e o ícone; <paramref name="dIcone"/> = distância
    /// vertical entre o ícone e a borda de cima/baixo da região.
    /// </summary>
    public static int RaioSemCortarIcone(int raio, int folga, int dIcone)
    {
        int r = Math.Max(0, raio);
        while (r > 0 && Invasao(r, dIcone) > folga - 1) r--;
        return r;
    }
}
