using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Layerfold.Modules.Temas;

/// <summary>Papéis de parede originais, desenhados em código (vetor), em qualquer resolução.</summary>
public static class GeradorPapelParede
{
    /// <summary>Gera o PNG do tema no tamanho pedido e devolve o caminho.</summary>
    public static string Gerar(Tema t, int w, int h, string pasta)
    {
        Directory.CreateDirectory(pasta);
        var arquivo = Path.Combine(pasta, $"papel-{t.Id}-{w}x{h}.png");
        if (File.Exists(arquivo)) return arquivo;
        var png = Arquivos.EmSta(() => Arquivos.Png(Desenhar(t, w, h)));
        File.WriteAllBytes(arquivo, png);
        return arquivo;
    }

    /// <summary>Imagem do papel de parede (também usada nas miniaturas da página Temas).</summary>
    public static BitmapSource Desenhar(Tema t, int w, int h)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var area = new Rect(0, 0, w, h);
            dc.DrawRectangle(new LinearGradientBrush(t.Fundo1, t.Fundo2, new Point(0, 0), new Point(1, 1)), null, area);
            double s = Math.Max(w, h) / 1920.0;
            switch (t.Motivo)
            {
                case Motivo.Aurora: Aurora(dc, t, w, h, s); break;
                case Motivo.Neon: Neon(dc, t, w, h, s); break;
                case Motivo.Petalas: Petalas(dc, t, w, h, s); break;
                case Motivo.Colinas: Colinas(dc, t, w, h, s); break;
                case Motivo.Dunas: Dunas(dc, t, w, h, s); break;
                default: Geometrico(dc, t, w, h, s); break;
            }
            // Vinheta suave
            dc.DrawRectangle(new RadialGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb((byte)(t.Escuro ? 110 : 40), 0, 0, 0))
            { RadiusX = 0.8, RadiusY = 0.8 }, null, area);
        }
        var bmp = Arquivos.Rasterizar(dv, w, h);
        return Ruido(bmp, t.Escuro ? 5 : 3);
    }

    private static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    private static void Brilho(DrawingContext dc, Color c, double x, double y, double r, byte a)
    {
        var b = new RadialGradientBrush(A(c, a), A(c, 0));
        dc.DrawEllipse(b, null, new Point(x, y), r, r);
    }

    // ---- motivos

    private static void Aurora(DrawingContext dc, Tema t, int w, int h, double s)
    {
        Brilho(dc, t.Cor2, w * 0.25, h * 0.2, 900 * s, 90);
        Brilho(dc, t.Cor1, w * 0.8, h * 0.35, 800 * s, 70);
        var rnd = new Random(3);
        // Estrelas
        for (int i = 0; i < 260; i++)
        {
            double r = rnd.NextDouble() * 1.6 * s + 0.4;
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rnd.Next(60, 220), 255, 255, 255)), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h * 0.7), r, r);
        }
        // Faixas de aurora: curvas largas, desfocadas
        Color[] cores = [t.Cor1, t.Cor2, t.Cor3];
        for (int f = 0; f < 3; f++)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double y0 = h * (0.42 + f * 0.08);
                c.BeginFigure(new Point(-w * 0.1, y0), true, true);
                c.BezierTo(new Point(w * 0.25, y0 - h * (0.32 - f * 0.05)), new Point(w * 0.55, y0 + h * 0.15), new Point(w * 1.1, y0 - h * 0.25), true, true);
                c.LineTo(new Point(w * 1.1, y0 - h * 0.12), true, false);
                c.BezierTo(new Point(w * 0.6, y0 + h * 0.28), new Point(w * 0.25, y0 - h * 0.12), new Point(-w * 0.1, y0 + h * 0.12), true, true);
            }
            var pincel = new LinearGradientBrush(A(cores[f], 0), A(cores[f], 0), 90)
            { GradientStops = { new GradientStop(A(cores[f], 0), 0), new GradientStop(A(cores[f], 150), 0.5), new GradientStop(A(cores[f], 0), 1) } };
            // Desfoque simulado: várias cópias deslocadas e bem transparentes (DrawingContext não aceita efeitos).
            pincel.Opacity = 0.14;
            for (int k = -6; k <= 6; k++)
            {
                dc.PushTransform(new TranslateTransform(0, k * 14 * s));
                dc.DrawGeometry(pincel, null, g);
                dc.Pop();
            }
        }
        Montanhas(dc, Color.FromRgb(5, 7, 18), w, h, 0.82, 0.09, 11);
    }

    private static void Neon(DrawingContext dc, Tema t, int w, int h, double s)
    {
        double horizonte = h * 0.58;
        Brilho(dc, t.Cor1, w * 0.5, horizonte, 900 * s, 110);
        // Sol com faixas
        double r = 260 * s;
        var sol = new LinearGradientBrush(t.Cor3, t.Cor1, 90);
        var faixas = new GeometryGroup();
        for (int i = 0; i < 7; i++) faixas.Children.Add(new RectangleGeometry(new Rect(w / 2 - r, horizonte - r * 0.55 + i * r * 0.11, 2 * r, r * 0.04 + i * r * 0.012)));
        var disco = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(w / 2, horizonte - r * 0.15), r, r), faixas);
        var corte = new CombinedGeometry(GeometryCombineMode.Intersect, disco, new RectangleGeometry(new Rect(0, 0, w, horizonte)));
        dc.DrawGeometry(sol, null, corte);
        // Chão
        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(10, 2, 24), t.Fundo1, 90), null, new Rect(0, horizonte, w, h - horizonte));
        var linha = new Pen(new SolidColorBrush(A(t.Cor2, 200)), 2 * s);
        var brilhoLinha = new Pen(new SolidColorBrush(A(t.Cor2, 60)), 8 * s);
        for (int i = -24; i <= 24; i++)
        {
            var p1 = new Point(w / 2 + i * 40 * s, horizonte);
            var p2 = new Point(w / 2 + i * 260 * s, h);
            dc.DrawLine(brilhoLinha, p1, p2); dc.DrawLine(linha, p1, p2);
        }
        for (int i = 1; i < 14; i++)
        {
            double y = horizonte + (h - horizonte) * Math.Pow(i / 14.0, 1.9);
            dc.DrawLine(brilhoLinha, new Point(0, y), new Point(w, y)); dc.DrawLine(linha, new Point(0, y), new Point(w, y));
        }
        dc.DrawLine(new Pen(new SolidColorBrush(t.Cor1), 3 * s), new Point(0, horizonte), new Point(w, horizonte));
        Montanhas(dc, A(t.Cor2, 60), w, h, 0.58, 0.08, 5, contorno: A(t.Cor2, 180), espessura: 2 * s);
    }

    private static void Petalas(DrawingContext dc, Tema t, int w, int h, double s)
    {
        Brilho(dc, t.Cor3, w * 0.85, h * 0.15, 700 * s, 160);
        Brilho(dc, t.Cor1, w * 0.1, h * 0.9, 700 * s, 90);
        // Galho
        var galho = new StreamGeometry();
        using (var c = galho.Open())
        {
            c.BeginFigure(new Point(w * 1.02, h * 0.08), false, false);
            c.BezierTo(new Point(w * 0.8, h * 0.18), new Point(w * 0.7, h * 0.12), new Point(w * 0.52, h * 0.3), true, true);
            c.BezierTo(new Point(w * 0.45, h * 0.36), new Point(w * 0.42, h * 0.34), new Point(w * 0.36, h * 0.42), true, true);
        }
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(200, 90, 50, 60)), 14 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, galho);
        var rnd = new Random(8);
        for (int i = 0; i < 70; i++)
        {
            bool noGalho = i < 30;
            double x = noGalho ? w * (0.38 + rnd.NextDouble() * 0.62) : rnd.NextDouble() * w;
            double y = noGalho ? h * (0.05 + rnd.NextDouble() * 0.35) : rnd.NextDouble() * h;
            Flor(dc, x, y, (noGalho ? 22 : 10 + rnd.NextDouble() * 10) * s, rnd.NextDouble() * 72, noGalho ? t.Cor1 : t.Cor2, (byte)(noGalho ? 230 : 120 + rnd.Next(100)));
        }
    }

    private static void Flor(DrawingContext dc, double x, double y, double r, double ang, Color c, byte a)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(ang));
        for (int i = 0; i < 5; i++)
        {
            dc.PushTransform(new RotateTransform(i * 72));
            dc.DrawEllipse(new SolidColorBrush(A(c, a)), null, new Point(0, -r * 0.55), r * 0.38, r * 0.55);
            dc.Pop();
        }
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 255, 230, 160)), null, new Point(0, 0), r * 0.18, r * 0.18);
        dc.Pop(); dc.Pop();
    }

    private static void Colinas(DrawingContext dc, Tema t, int w, int h, double s)
    {
        Brilho(dc, t.Cor3, w * 0.7, h * 0.3, 600 * s, 90);
        dc.DrawEllipse(new SolidColorBrush(A(t.Cor3, 220)), null, new Point(w * 0.7, h * 0.3), 70 * s, 70 * s);
        Color[] camadas = [A(t.Cor2, 120), A(t.Cor2, 170), Color.FromRgb(12, 52, 38), Color.FromRgb(8, 32, 24), Color.FromRgb(4, 16, 12)];
        for (int i = 0; i < camadas.Length; i++)
            Montanhas(dc, camadas[i], w, h, 0.45 + i * 0.1, 0.12 - i * 0.012, 20 + i * 7);
        // Névoa
        dc.DrawRectangle(new LinearGradientBrush(A(t.Cor1, 0), A(t.Cor1, 40), 90), null, new Rect(0, h * 0.5, w, h * 0.3));
    }

    private static void Dunas(DrawingContext dc, Tema t, int w, int h, double s)
    {
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 255, 246, 225)), null, new Point(w * 0.28, h * 0.3), 110 * s, 110 * s);
        Brilho(dc, Color.FromRgb(255, 240, 210), w * 0.28, h * 0.3, 500 * s, 120);
        Color[] camadas = [A(t.Cor3, 230), A(t.Cor1, 230), A(t.Cor2, 220), Color.FromArgb(240, 150, 70, 45)];
        for (int i = 0; i < camadas.Length; i++)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double y = h * (0.55 + i * 0.11);
                c.BeginFigure(new Point(0, y), true, true);
                c.BezierTo(new Point(w * 0.3, y - h * 0.14), new Point(w * 0.55, y + h * 0.1), new Point(w, y - h * (0.06 + 0.03 * i)), true, true);
                c.LineTo(new Point(w, h), false, false);
                c.LineTo(new Point(0, h), false, false);
            }
            dc.DrawGeometry(new LinearGradientBrush(camadas[i], A(camadas[i], 255), 90), null, g);
        }
    }

    private static void Geometrico(DrawingContext dc, Tema t, int w, int h, double s)
    {
        Brilho(dc, t.Cor1, w * 0.75, h * 0.25, 700 * s, 50);
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)), 1 * s);
        double passo = 64 * s;
        for (double x = 0; x < w; x += passo) dc.DrawLine(pen, new Point(x, 0), new Point(x, h));
        for (double y = 0; y < h; y += passo) dc.DrawLine(pen, new Point(0, y), new Point(w, y));
        // Camadas do logo, grandes e sutis
        for (int i = 0; i < 3; i++)
        {
            double cx = w * 0.66, cy = h * 0.42 + i * 70 * s, lw = 520 * s, lh = 260 * s;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(cx, cy - lh / 2), true, true);
                c.LineTo(new Point(cx + lw / 2, cy), true, true);
                c.LineTo(new Point(cx, cy + lh / 2), true, true);
                c.LineTo(new Point(cx - lw / 2, cy), true, true);
            }
            byte a = (byte)(20 + (2 - i) * 22);
            dc.DrawGeometry(new SolidColorBrush(A(t.Cor1, a)), new Pen(new SolidColorBrush(A(t.Cor1, (byte)(a + 40))), 1.5 * s), g);
        }
    }

    /// <summary>Silhueta de montanhas/colinas ruidosa.</summary>
    private static void Montanhas(DrawingContext dc, Color cor, int w, int h, double base_, double altura, int semente, Color? contorno = null, double espessura = 0)
    {
        var rnd = new Random(semente);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(0, h), true, true);
            int n = 18;
            double y = h * base_;
            for (int i = 0; i <= n; i++)
            {
                double x = w * i / (double)n;
                y = h * (base_ - altura * (0.3 + rnd.NextDouble() * 0.7));
                c.LineTo(new Point(x, y), true, true);
            }
            c.LineTo(new Point(w, h), false, false);
        }
        dc.DrawGeometry(new SolidColorBrush(cor), contorno is { } k ? new Pen(new SolidColorBrush(k), espessura) : null, g);
    }

    /// <summary>Ruído fino (dithering) contra faixas visíveis nos degradês.</summary>
    private static BitmapSource Ruido(BitmapSource b, int forca)
    {
        int w = b.PixelWidth, h = b.PixelHeight;
        var px = new byte[w * h * 4];
        b.CopyPixels(px, w * 4, 0);
        var rnd = new Random(42);
        for (int i = 0; i < px.Length; i += 4)
        {
            int d = rnd.Next(-forca, forca + 1);
            px[i] = (byte)Math.Clamp(px[i] + d, 0, 255);
            px[i + 1] = (byte)Math.Clamp(px[i + 1] + d, 0, 255);
            px[i + 2] = (byte)Math.Clamp(px[i + 2] + d, 0, 255);
            px[i + 3] = 255;
        }
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        r.Freeze();
        return r;
    }
}
