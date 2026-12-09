using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Layerfold.Modules.Cursor;

/// <summary>Folha de amostras: todos os cursores de cada tema sobre fundo claro e escuro, ampliados 2×.</summary>
static class FolhaCursores
{
    public static void Gerar(string arquivo, int tam)
    {
        var temas = GeradorCursores.Temas;
        int cel = tam * 2 + 8, n = 15;
        using var folha = new Bitmap(n * cel, temas.Length * 2 * cel);
        using var g = Graphics.FromImage(folha);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        for (int t = 0; t < temas.Length; t++)
        {
            g.FillRectangle(Brushes.WhiteSmoke, 0, t * 2 * cel, folha.Width, cel);
            g.FillRectangle(new SolidBrush(Color.FromArgb(0x1E, 0x1F, 0x27)), 0, t * 2 * cel + cel, folha.Width, cel);
            var imgs = GeradorCursores.DesenharTema(temas[t], tam);
            for (int i = 0; i < imgs.Count; i++)
            {
                var im = imgs[i].Imagem;
                using var bmp = new Bitmap(im.Tamanho, im.Tamanho, PixelFormat.Format32bppArgb);
                var d = bmp.LockBits(new Rectangle(0, 0, im.Tamanho, im.Tamanho), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(im.Bgra, 0, d.Scan0, im.Bgra.Length);
                bmp.UnlockBits(d);
                for (int fundo = 0; fundo < 2; fundo++)
                {
                    int x = i * cel + 4, y = (t * 2 + fundo) * cel + 4;
                    g.DrawImage(bmp, x, y, tam * 2, tam * 2);
                    g.FillRectangle(Brushes.Red, x + im.PontoX * 2, y + im.PontoY * 2, 2, 2); // ponto ativo
                }
            }
        }
        folha.Save(arquivo, ImageFormat.Png);
    }
}
