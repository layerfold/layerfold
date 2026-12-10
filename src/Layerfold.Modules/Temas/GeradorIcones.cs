using System.IO;
using System.Windows;
using System.Windows.Media;

namespace Layerfold.Modules.Temas;

/// <summary>Ícones da área de trabalho de cada tema (Este Computador, Pasta do usuário, Rede, Lixeira vazia/cheia).</summary>
public static class GeradorIcones
{
    public static readonly string[] Nomes = ["computador", "usuario", "rede", "lixeira-vazia", "lixeira-cheia"];

    // Desenhos em grade 24×24 (traço), no mesmo estilo dos ícones do painel.
    private static readonly Dictionary<string, string> Glifos = new()
    {
        ["computador"] = "M4,5 L20,5 L20,15 L4,15 Z M9,19 L15,19 M12,15 L12,19",
        ["usuario"] = "M3,8 L3,18 L21,18 L21,9 L12,9 L10,6.5 L3,6.5 Z M12,11.6 A1.8,1.8 0 1 1 11.99,11.6 Z M8.8,17 C9.6,15 14.4,15 15.2,17",
        ["rede"] = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z M3.5,12 L20.5,12 M12,3.5 C8.5,7 8.5,17 12,20.5 M12,3.5 C15.5,7 15.5,17 12,20.5",
        ["lixeira-vazia"] = "M5,7 L19,7 M10,7 L10,5 L14,5 L14,7 M6.5,7 L7.5,20 L16.5,20 L17.5,7 M10,10.5 L10,16.5 M14,10.5 L14,16.5",
        ["lixeira-cheia"] = "M5,9 L19,9 M6.5,9 L7.5,20 L16.5,20 L17.5,9 M7.5,9 L9,4.5 L12,6.5 L14.5,3.5 L16.5,9 M10,12 L10,17 M14,12 L14,17",
    };

    /// <summary>Gera os .ico do tema e devolve nome → caminho.</summary>
    public static Dictionary<string, string> Gerar(Tema t, string pasta)
    {
        Directory.CreateDirectory(pasta);
        var saida = Nomes.ToDictionary(n => n, n => Path.Combine(pasta, $"{t.Id}-{n}.ico"));
        if (saida.Values.All(File.Exists)) return saida;
        Arquivos.EmSta(() =>
        {
            foreach (var n in Nomes)
            {
                var imgs = new[] { 16, 20, 24, 32, 48, 64, 96, 128, 256 }.Select(tam => (tam, Arquivos.Png(Arquivos.Rasterizar(Desenhar(t, n, tam), tam, tam)))).ToList();
                Arquivos.SalvarIco(saida[n], imgs);
            }
            return 0;
        });
        return saida;
    }

    /// <summary>Um ícone: placa arredondada no degradê do tema com o glifo em branco.</summary>
    public static DrawingVisual Desenhar(Tema t, string nome, int tam)
    {
        var dv = new DrawingVisual();
        using var dc = dv.RenderOpen();
        double m = tam * 0.06, lado = tam - 2 * m, raio = lado * 0.26;
        var placa = new Rect(m, m, lado, lado);
        // Sombra
        if (tam >= 32) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), null, new Rect(m, m + tam * 0.03, lado, lado), raio, raio);
        dc.DrawRoundedRectangle(new LinearGradientBrush(t.Cor1, t.Cor2, new Point(0, 0), new Point(1, 1)), null, placa, raio, raio);
        // Brilho no topo
        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null,
            new Rect(m, m, lado, lado * 0.55), raio, raio);
        double esc = lado / 24.0 * 0.72, off = m + lado * 0.14;
        dc.PushTransform(new TranslateTransform(off, off));
        dc.PushTransform(new ScaleTransform(esc, esc));
        var caneta = new Pen(Brushes.White, Math.Max(1.6, 2.1 * 24 / (lado * 0.72) * (tam <= 24 ? 1.1 : 0.85)))
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        if (tam <= 20) caneta.Thickness = 2.4;
        dc.DrawGeometry(null, caneta, Geometry.Parse(Glifos[nome]));
        dc.Pop(); dc.Pop();
        return dv;
    }
}
