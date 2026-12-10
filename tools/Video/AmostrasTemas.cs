using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Layerfold.Modules.Temas;

namespace Layerfold.Video;

/// <summary>Folha de revisão: papel de parede + ícones de cada tema.</summary>
public static class AmostrasTemas
{
    public static void Gerar(string saida)
    {
        const int cw = 640, ch = 360, pad = 16, ic = 64;
        int linhas = (CatalogoTemas.Todos.Count + 1) / 2;
        int W = 2 * cw + 3 * pad, H = linhas * (ch + ic + 3 * pad) + pad;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(20, 20, 26)), null, new Rect(0, 0, W, H));
            int i = 0;
            foreach (var t in CatalogoTemas.Todos)
            {
                double x = pad + (i % 2) * (cw + pad), y = pad + (i / 2) * (ch + ic + 3 * pad);
                dc.DrawImage(GeradorPapelParede.Desenhar(t, cw, ch), new Rect(x, y, cw, ch));
                for (int k = 0; k < GeradorIcones.Nomes.Length; k++)
                {
                    var bmp = Layerfold.Modules.Temas.Arquivos.Rasterizar(GeradorIcones.Desenhar(t, GeradorIcones.Nomes[k], ic), ic, ic);
                    dc.DrawImage(bmp, new Rect(x + k * (ic + 12), y + ch + pad, ic, ic));
                }
                var ft = new FormattedText(t.Id, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 22, Brushes.White, 1);
                dc.DrawText(ft, new Point(x + cw - ft.Width, y + ch + pad + 20));
                i++;
            }
        }
        var png = Layerfold.Modules.Temas.Arquivos.Png(Layerfold.Modules.Temas.Arquivos.Rasterizar(dv, W, H));
        File.WriteAllBytes(saida, png);
    }
}
