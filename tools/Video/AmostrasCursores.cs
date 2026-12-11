using System.IO;
using System.Windows;
using System.Windows.Media;
using Layerfold.App.Servicos;
using Layerfold.Modules.Cursor;

namespace Layerfold.Video;

/// <summary>Folha de revisão: ponteiro principal de cada pacote incluído (lido do .cur/.ani).</summary>
public static class AmostrasCursores
{
    public static void Gerar(string saida)
    {
        Layerfold.Core.Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-amostra-cursores");
        const int cel = 150, W = cel * 4, H = cel * 2;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(70, 90, 160), Color.FromRgb(200, 120, 160), 30), null, new Rect(0, 0, W, H));
            int i = 0;
            foreach (var p in PacotesCursor.Todos)
            {
                double x = (i % 4) * cel, y = (i / 4) * cel;
                var arq = PacotesCursor.Arquivos(p)["Arrow"];
                if (ImagemCursor.Carregar(arq) is { } img) dc.DrawImage(img.Imagem, new Rect(x + 55, y + 30, 64, 64));
                else dc.DrawText(new FormattedText("falhou", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 14, Brushes.Red, 1), new Point(x + 40, y + 50));
                dc.DrawText(new FormattedText(p.Nome, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.White, 1) { MaxTextWidth = cel - 10 }, new Point(x + 8, y + 110));
                i++;
            }
        }
        File.WriteAllBytes(saida, Layerfold.Modules.Temas.Arquivos.Png(Layerfold.Modules.Temas.Arquivos.Rasterizar(dv, W, H)));
        Directory.Delete(Layerfold.Core.Caminhos.Raiz, true);
    }
}
