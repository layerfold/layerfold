using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Layerfold.Modules.Animado.CenasAnimadas;

namespace Layerfold.Modules.Animado;

/// <summary>Uma cena animada avulsa (além das versões animadas dos temas).</summary>
public sealed record Cena(string Id, Func<double, double, Canvas> Criar)
{
    public string ChaveNome => "Cena." + Id;
}

/// <summary>
/// Quinze cenas animadas originais, desenhadas em código. Como nos temas, os elementos são animados pelo
/// thread de composição do WPF (GPU) a no máximo 30 quadros por segundo.
/// </summary>
public static class CenasExtras
{
    public static readonly IReadOnlyList<Cena> Todas =
    [
        new("chuva", Chuva), new("neve", Neve), new("oceano", Oceano), new("cadentes", Cadentes), new("galaxia", Galaxia),
        new("bokeh", Bokeh), new("lava", Lava), new("digital", Digital), new("brasas", Brasas), new("bolhas", Bolhas),
        new("nuvens", Nuvens), new("ondas", Ondas), new("fogos", Fogos), new("fluido", Fluido), new("pulso", Pulso),
    ];

    public static Cena? Obter(string id) => Todas.FirstOrDefault(c => c.Id == id);

    // ------------------------------------------------------------- utilitários

    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Canvas Fundo(double w, double h, Color topo, Color baixo)
    {
        var c = new Canvas { Width = w, Height = h, ClipToBounds = true };
        c.Children.Add(new Rectangle { Width = w, Height = h, Fill = new LinearGradientBrush(topo, baixo, 90) });
        return c;
    }

    private static TranslateTransform Mover(UIElement e)
    {
        var t = new TranslateTransform();
        e.RenderTransform = t;
        return t;
    }

    private static double S(double w, double h) => Math.Max(w, h) / 1920.0;

    // ------------------------------------------------------------- cenas

    /// <summary>Chuva noturna sobre a cidade.</summary>
    private static Canvas Chuva(double w, double h)
    {
        var c = Fundo(w, h, C(0x0A0F1E), C(0x1C2638));
        var r = new Random(11); double s = S(w, h);
        // Prédios com janelas acesas
        for (double x = 0; x < w; x += (60 + r.Next(80)) * s)
        {
            double bw = (50 + r.Next(70)) * s, bh = h * (0.18 + r.NextDouble() * 0.35);
            var predio = new Rectangle { Width = bw, Height = bh, Fill = new SolidColorBrush(C(0x070A12)) };
            Pos(predio, x, h - bh); c.Children.Add(predio);
            for (int j = 0; j < 8; j++)
            {
                if (r.NextDouble() < 0.5) continue;
                var jan = new Rectangle { Width = 6 * s, Height = 8 * s, Fill = new SolidColorBrush(A(C(0xFFD27A), (byte)(120 + r.Next(120)))) };
                Pos(jan, x + r.NextDouble() * (bw - 8 * s), h - bh + r.NextDouble() * (bh - 12 * s));
                c.Children.Add(jan);
            }
        }
        var gota = new SolidColorBrush(A(C(0xA8C8FF), 110)); gota.Freeze();
        // Moldura inclinada 12° (maior que a tela): as camadas caem "reto" dentro dela, e a chuva sai diagonal.
        double mw = w * 1.5, mh = h * 1.3;
        var moldura = new Canvas { Width = mw, Height = mh, RenderTransform = new RotateTransform(12, mw / 2, mh / 2) };
        Pos(moldura, (w - mw) / 2, (h - mh) / 2); c.Children.Add(moldura);
        for (int k = 0; k < 3; k++)
        {
            double alt = (16 + k * 8) * s;
            CamadaLoop(moldura, mw, mh, 70, r, p => new Rectangle { Width = (1 + k * 0.4) * s, Height = alt * (0.8 + p.NextDouble() * 0.5), Fill = gota }, 1.6 - k * 0.35, false, 0, 1);
        }
        return c;
    }

    /// <summary>Neve caindo sobre montanhas.</summary>
    private static Canvas Neve(double w, double h)
    {
        var c = Fundo(w, h, C(0x1E2A44), C(0x52668C));
        var r = new Random(12); double s = S(w, h);
        Montanha(c, w, h, 0.62, C(0xC9D6EA), r);
        Montanha(c, w, h, 0.75, C(0xE8EEF7), r);
        // Três camadas (perto, meio, longe): cada uma é desenhada uma vez e só desliza em laço.
        for (int k = 0; k < 3; k++)
        {
            double tamBase = (2 + k * 1.6) * s;
            var camada = CamadaLoop(c, w, h, 55, r, p => new Ellipse { Width = tamBase * (0.7 + p.NextDouble() * 0.6), Height = tamBase * (0.7 + p.NextDouble() * 0.6), Fill = Brushes.White, Opacity = 0.55 + k * 0.15 }, 22 - k * 5, false);
            Animar(camada.X, TranslateTransform.XProperty, Anim(-25 * s * (k + 1), 25 * s * (k + 1), 5 + k, true, -k, new SineEase()));
        }
        return c;
    }

    private static void Montanha(Canvas c, double w, double h, double base_, Color cor, Random r)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(0, h), true, true);
            for (int i = 0; i <= 10; i++) ctx.LineTo(new Point(w * i / 10.0, h * (base_ - 0.12 * r.NextDouble())), true, true);
            ctx.LineTo(new Point(w, h), true, true);
        }
        c.Children.Add(new Path { Data = g, Fill = new SolidColorBrush(cor) });
    }

    /// <summary>Oceano: camadas de ondas deslizando.</summary>
    private static Canvas Oceano(double w, double h)
    {
        var c = Fundo(w, h, C(0x7FC8F8), C(0xFDE2C4));
        double s = S(w, h);
        c.Children.Add(Pos2(Brilho(C(0xFFF4D6), 220 * s, 220), w * 0.7 - 220 * s, h * 0.32 - 220 * s));
        Color[] cores = [C(0x3A8DDE), C(0x2770C0), C(0x1A55A0), C(0x0E3A78)];
        for (int i = 0; i < cores.Length; i++)
        {
            var g = new StreamGeometry();
            double y = h * (0.52 + i * 0.12), amp = (14 + i * 8) * s, larg = w * 2;
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(0, h), true, true);
                for (double x = 0; x <= larg; x += 40 * s) ctx.LineTo(new Point(x, y + Math.Sin(x / (180 * s) + i) * amp), true, true);
                ctx.LineTo(new Point(larg, h), true, true);
            }
            var onda = new Path { Data = g, Fill = new SolidColorBrush(cores[i]) };
            var t = Mover(onda); c.Children.Add(onda);
            double ciclo = 2 * Math.PI * 180 * s; // período da senoide: o laço não "pula"
            Animar(t, TranslateTransform.XProperty, Anim(0, -ciclo * Math.Ceiling(w / ciclo), 18 - i * 3));
        }
        return c;
    }

    /// <summary>
    /// Camada de partículas que rola sem emenda: as partículas são desenhadas duas vezes (em cima e embaixo),
    /// a camada vira textura (BitmapCache) e só ela se move — três animações em vez de centenas.
    /// </summary>
    private static (TranslateTransform X, TranslateTransform Y) CamadaLoop(Canvas destino, double w, double h, int n, Random r,
        Func<Random, FrameworkElement> particula, double segundos, bool subir, double xMin = -0.05, double xMax = 1.05)
    {
        var camada = new Canvas { Width = w, Height = 2 * h, CacheMode = new BitmapCache() };
        for (int i = 0; i < n; i++)
        {
            double x = w * (xMin + r.NextDouble() * (xMax - xMin)), y = r.NextDouble() * h;
            int semente = r.Next(); // mesma semente: a cópia de baixo é idêntica (sem salto no laço)
            var a = particula(new Random(semente)); Pos(a, x, y); camada.Children.Add(a);
            var b = particula(new Random(semente)); Pos(b, x, y + h); camada.Children.Add(b);
        }
        var tx = new TranslateTransform(); var ty = new TranslateTransform();
        var g = new TransformGroup(); g.Children.Add(ty); g.Children.Add(tx);
        camada.RenderTransform = g;
        destino.Children.Add(camada);
        // Descendo: de -h a 0. Subindo: de 0 a -h. Como a metade de baixo repete a de cima, o laço não pula.
        Animar(ty, TranslateTransform.YProperty, subir ? Anim(0, -h, segundos) : Anim(-h, 0, segundos));
        return (tx, ty);
    }

    private static UIElement Pos2(UIElement e, double x, double y) { Pos(e, x, y); return e; }

    /// <summary>Céu com estrelas cadentes.</summary>
    private static Canvas Cadentes(double w, double h)
    {
        var c = Fundo(w, h, C(0x02030A), C(0x101A3A));
        var r = new Random(13); double s = S(w, h);
        var ceu = new Canvas { Width = w, Height = h, CacheMode = new BitmapCache() };
        for (int i = 0; i < 220; i++)
        {
            double tam = (1 + r.NextDouble() * 2) * s;
            var e = new Ellipse { Width = tam, Height = tam, Fill = Brushes.White, Opacity = 0.35 + r.NextDouble() * 0.65 };
            Pos(e, r.NextDouble() * w, r.NextDouble() * h);
            if (i % 5 == 0)
            {
                c.Children.Add(e); // uma em cada cinco pisca
                Animar(e, UIElement.OpacityProperty, Anim(0.2, 1, 1.5 + r.NextDouble() * 3, true, -r.NextDouble() * 3, new SineEase()));
            }
            else ceu.Children.Add(e);
        }
        c.Children.Insert(1, ceu);
        // Faixa da Via Láctea e serra no horizonte
        var faixa = new Rectangle { Width = w * 1.6, Height = h * 0.35, Opacity = 0.35, RenderTransform = new RotateTransform(-18, w * 0.8, h * 0.17),
            Fill = new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb(0, 120, 110, 200), 0), new(Color.FromArgb(120, 170, 150, 230), 0.5), new(Color.FromArgb(0, 120, 110, 200), 1) }, 90) };
        Pos(faixa, -w * 0.3, h * 0.25); c.Children.Insert(1, faixa);
        Montanha(c, w, h, 0.86, C(0x05060D), r);
        for (int i = 0; i < 6; i++)
        {
            var risco = new Rectangle
            {
                Width = 220 * s, Height = 2.5 * s,
                Fill = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Colors.White, 0),
            };
            var grupo = new TransformGroup(); var t = new TranslateTransform();
            grupo.Children.Add(new RotateTransform(28)); grupo.Children.Add(t); risco.RenderTransform = grupo;
            Pos(risco, w * (0.1 + r.NextDouble() * 0.6), h * r.NextDouble() * 0.3); c.Children.Add(risco);
            double ciclo = 5 + r.NextDouble() * 5, atraso = r.NextDouble() * ciclo;
            // Cada estrela atravessa em ~0,8 s e some até o próximo ciclo.
            var x = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(ciclo), RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(atraso) };
            x.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            x.KeyFrames.Add(new LinearDoubleKeyFrame(600 * s, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.8))));
            x.KeyFrames.Add(new DiscreteDoubleKeyFrame(600 * s, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(ciclo))));
            Timeline.SetDesiredFrameRate(x, 30);
            var op = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(ciclo), RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(atraso) };
            op.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            op.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.8))));
            op.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(ciclo))));
            Animar(t, TranslateTransform.XProperty, x);
            Animar(risco, UIElement.OpacityProperty, op);
        }
        return c;
    }

    /// <summary>Galáxia em espiral girando devagar.</summary>
    private static Canvas Galaxia(double w, double h)
    {
        var c = Fundo(w, h, C(0x05030F), C(0x0E0620));
        var r = new Random(14); double s = S(w, h);
        var nucleo = Brilho(C(0xFFE3B0), 120 * s, 255);
        var braco = new Canvas { Width = w, Height = h };
        for (int i = 0; i < 900; i++)
        {
            double t = r.NextDouble(), brac = r.Next(3) * 2 * Math.PI / 3;
            double raio = t * Math.Min(w, h) * 0.55, ang = brac + t * 5.5 + r.NextDouble() * 0.5;
            double x = w / 2 + Math.Cos(ang) * raio + (r.NextDouble() - 0.5) * 30 * s, y = h / 2 + Math.Sin(ang) * raio * 0.55 + (r.NextDouble() - 0.5) * 20 * s;
            double tam = (1.5 + r.NextDouble() * 3) * s;
            var cor = t < 0.3 ? C(0xFFE9C4) : r.NextDouble() < 0.5 ? C(0x9BB8FF) : C(0xE29BFF);
            var e = new Ellipse { Width = tam, Height = tam, Fill = new SolidColorBrush(cor), Opacity = 0.65 + r.NextDouble() * 0.35 };
            Pos(e, x, y); braco.Children.Add(e);
        }
        var giro = new RotateTransform(0, w / 2, h / 2);
        braco.RenderTransform = giro;
        braco.CacheMode = new BitmapCache(); // 900 estrelas desenhadas uma vez; a GPU só gira a textura
        c.Children.Add(braco);
        c.Children.Add(Pos2(nucleo, w / 2 - 120 * s, h / 2 - 120 * s));
        Animar(giro, RotateTransform.AngleProperty, Anim(0, 360, 240));
        return c;
    }

    /// <summary>Bokeh: círculos de luz desfocados flutuando.</summary>
    private static Canvas Bokeh(double w, double h)
    {
        var c = Fundo(w, h, C(0x1A0B2E), C(0x3B1340));
        var r = new Random(15); double s = S(w, h);
        Color[] cores = [C(0xFF7AB6), C(0xFFC86B), C(0x7AD7FF), C(0xB28CFF)];
        for (int i = 0; i < 45; i++)
        {
            var b = Brilho(cores[r.Next(cores.Length)], (30 + r.NextDouble() * 90) * s, (byte)(60 + r.Next(90)));
            var t = Mover(b); Pos(b, r.NextDouble() * w, r.NextDouble() * h); c.Children.Add(b);
            Animar(t, TranslateTransform.XProperty, Anim(-80 * s, 80 * s, 10 + r.NextDouble() * 10, true, -r.NextDouble() * 10, new SineEase()));
            Animar(t, TranslateTransform.YProperty, Anim(-60 * s, 60 * s, 8 + r.NextDouble() * 8, true, -r.NextDouble() * 8, new SineEase()));
            Animar(b, UIElement.OpacityProperty, Anim(0.3, 1, 4 + r.NextDouble() * 4, true, -r.NextDouble() * 4, new SineEase()));
        }
        return c;
    }

    /// <summary>Lâmpada de lava: bolhas grandes subindo e descendo.</summary>
    private static Canvas Lava(double w, double h)
    {
        var c = Fundo(w, h, C(0x2A0A12), C(0x5A1424));
        var r = new Random(16); double s = S(w, h);
        for (int i = 0; i < 14; i++)
        {
            double raio = (80 + r.NextDouble() * 140) * s;
            var b = new Ellipse
            {
                Width = 2 * raio, Height = 2 * raio * (0.8 + r.NextDouble() * 0.4),
                Fill = new RadialGradientBrush(C(0xFFB347), A(C(0xFF3D6E), 0)) { GradientOrigin = new Point(0.4, 0.35) },
                Opacity = 0.85,
            };
            var t = Mover(b); Pos(b, r.NextDouble() * (w - 2 * raio), h * 0.1 + r.NextDouble() * h * 0.6); c.Children.Add(b);
            Animar(t, TranslateTransform.YProperty, Anim(-h * 0.3, h * 0.3, 16 + r.NextDouble() * 14, true, -r.NextDouble() * 16, new SineEase { EasingMode = EasingMode.EaseInOut }));
            Animar(t, TranslateTransform.XProperty, Anim(-40 * s, 40 * s, 9 + r.NextDouble() * 6, true, -r.NextDouble() * 9, new SineEase()));
        }
        return c;
    }

    /// <summary>Chuva digital: colunas de caracteres verdes descendo.</summary>
    private static Canvas Digital(double w, double h)
    {
        var c = Fundo(w, h, C(0x000500), C(0x001A08));
        var r = new Random(17); double s = S(w, h);
        const string simbolos = "01アイウエオカキクケコサシスセソ<>{}[]#$%=+*";
        double col = 22 * s;
        for (double x = 0; x < w; x += col)
        {
            if (r.NextDouble() < 0.35) continue;
            var texto = new System.Text.StringBuilder();
            int n = 12 + r.Next(20);
            for (int i = 0; i < n; i++) texto.Append(simbolos[r.Next(simbolos.Length)]).Append('\n');
            var tb = new TextBlock
            {
                Text = texto.ToString(), FontFamily = new FontFamily("Consolas"), FontSize = 18 * s, LineHeight = 20 * s,
                Foreground = new LinearGradientBrush(A(C(0x3DFF7A), 0), C(0xC8FFD8), 90),
            };
            tb.CacheMode = new BitmapCache();
            var t = Mover(tb); Pos(tb, x, -n * 20 * s); c.Children.Add(tb);
            double d = 4 + r.NextDouble() * 6;
            Animar(t, TranslateTransform.YProperty, Anim(0, h + n * 20 * s, d, false, -r.NextDouble() * d));
        }
        return c;
    }

    /// <summary>Brasas subindo de uma fogueira.</summary>
    private static Canvas Brasas(double w, double h)
    {
        var c = Fundo(w, h, C(0x0A0302), C(0x3A0F04));
        var r = new Random(18); double s = S(w, h);
        c.Children.Add(Pos2(Brilho(C(0xFF6A1A), 700 * s, 160), w / 2 - 700 * s, h - 500 * s));
        // Camadas subindo; a máscara (fixa) apaga as brasas conforme sobem.
        var palco = new Canvas { Width = w, Height = h, OpacityMask = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) };
        c.Children.Add(palco);
        for (int k = 0; k < 3; k++)
        {
            double tamBase = (2.5 + k * 1.5) * s;
            var camada = CamadaLoop(palco, w, h, 40, r, p => Brilho(p.NextDouble() < 0.5 ? C(0xFFB347) : C(0xFF5A1F), tamBase * (0.6 + p.NextDouble() * 0.8), 255), 12 - k * 3, true, 0.2, 0.8);
            Animar(camada.X, TranslateTransform.XProperty, Anim(-40 * s, 40 * s, 2.5 + k, true, -k, new SineEase()));
        }
        return c;
    }

    /// <summary>Bolhas subindo no fundo do mar.</summary>
    private static Canvas Bolhas(double w, double h)
    {
        var c = Fundo(w, h, C(0x0A6E8F), C(0x031E3A));
        var r = new Random(19); double s = S(w, h);
        for (int i = 0; i < 6; i++)
        {
            var raio = new Rectangle
            {
                Width = 120 * s, Height = h, Opacity = 0.12, RenderTransform = new SkewTransform(-15, 0),
                Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 90),
            };
            Pos(raio, w * (0.1 + i * 0.15), 0); c.Children.Add(raio);
            Animar(raio, UIElement.OpacityProperty, Anim(0.04, 0.18, 5 + i, true, -i, new SineEase()));
        }
        var borda = new SolidColorBrush(A(Colors.White, 170)); borda.Freeze();
        var miolo = new RadialGradientBrush(A(Colors.White, 10), A(Colors.White, 70)) { GradientOrigin = new Point(0.3, 0.3) }; miolo.Freeze();
        for (int k = 0; k < 3; k++)
        {
            double tamBase = (8 + k * 8) * s;
            var camada = CamadaLoop(c, w, h, 25, r, p =>
            {
                double tam = tamBase * (0.6 + p.NextDouble() * 0.8);
                return new Ellipse { Width = tam, Height = tam, Stroke = borda, StrokeThickness = 1.4 * s, Fill = miolo };
            }, 16 - k * 4, true);
            Animar(camada.X, TranslateTransform.XProperty, Anim(-18 * s, 18 * s, 2 + k * 0.7, true, -k, new SineEase()));
        }
        return c;
    }

    /// <summary>Nuvens passando num céu de dia.</summary>
    private static Canvas Nuvens(double w, double h)
    {
        var c = Fundo(w, h, C(0x4FA3F7), C(0xCDE8FF));
        var r = new Random(20); double s = S(w, h);
        c.Children.Add(Pos2(Brilho(C(0xFFFBE0), 300 * s, 230), w * 0.15 - 300 * s, h * 0.18 - 300 * s));
        for (int i = 0; i < 14; i++)
        {
            var nuvem = new Canvas();
            double esc = (0.6 + r.NextDouble() * 1.2) * s;
            for (int k = 0; k < 6; k++)
            {
                double rr = (40 + r.NextDouble() * 50) * esc;
                var bola = new Ellipse { Width = 2 * rr, Height = 2 * rr, Fill = new SolidColorBrush(A(Colors.White, 235)) };
                Pos(bola, k * 55 * esc, (r.NextDouble() * 30 - (k is 2 or 3 ? 30 : 0)) * esc);
                nuvem.Children.Add(bola);
            }
            nuvem.Opacity = 0.75 + r.NextDouble() * 0.25;
            var t = Mover(nuvem); Pos(nuvem, -500 * s, h * r.NextDouble() * 0.6); c.Children.Add(nuvem);
            double d = 50 + r.NextDouble() * 60;
            Animar(t, TranslateTransform.XProperty, Anim(0, w + 900 * s, d, false, -r.NextDouble() * d));
        }
        return c;
    }

    /// <summary>Ondas de luz neon deslizando.</summary>
    private static Canvas Ondas(double w, double h)
    {
        var c = Fundo(w, h, C(0x07021A), C(0x150838));
        double s = S(w, h);
        Color[] cores = [C(0xFF2E88), C(0x22E4FF), C(0x9B5CFF), C(0x3DFFB0), C(0xFFC247)];
        for (int i = 0; i < cores.Length; i++)
        {
            var g = new StreamGeometry();
            double y = h * (0.3 + i * 0.1), amp = (40 + i * 12) * s, periodo = (260 + i * 40) * s;
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(0, y), false, false);
                for (double x = 0; x <= w * 2.2; x += 12 * s) ctx.LineTo(new Point(x, y + Math.Sin(x / periodo * 2 * Math.PI) * amp), true, true);
            }
            var brilho = new Path { Data = g, Stroke = new SolidColorBrush(A(cores[i], 60)), StrokeThickness = 14 * s };
            var linha = new Path { Data = g, Stroke = new SolidColorBrush(cores[i]), StrokeThickness = 2.5 * s };
            var grupo = new Canvas { CacheMode = new BitmapCache() }; grupo.Children.Add(brilho); grupo.Children.Add(linha);
            var t = Mover(grupo); c.Children.Add(grupo);
            Animar(t, TranslateTransform.XProperty, Anim(0, -periodo * Math.Ceiling(w / periodo), 9 + i * 2));
        }
        return c;
    }

    /// <summary>Fogos de artifício explodindo no céu.</summary>
    private static Canvas Fogos(double w, double h)
    {
        var c = Fundo(w, h, C(0x02030C), C(0x0C1030));
        var r = new Random(21); double s = S(w, h);
        Color[] cores = [C(0xFF4D6D), C(0xFFD166), C(0x4DD8FF), C(0xB388FF), C(0x6BFF95)];
        // Cidade com reflexo de luz no horizonte
        c.Children.Add(Pos2(Brilho(C(0x5A3A8C), 900 * s, 90), w / 2 - 900 * s, h - 600 * s));
        for (double x = 0; x < w; x += (50 + r.Next(70)) * s)
        {
            double bw = (40 + r.Next(60)) * s, bh = h * (0.08 + r.NextDouble() * 0.2);
            var predio = new Rectangle { Width = bw, Height = bh, Fill = new SolidColorBrush(C(0x04050B)) };
            Pos(predio, x, h - bh); c.Children.Add(predio);
        }
        for (int f = 0; f < 10; f++)
        {
            double cx = w * (0.15 + r.NextDouble() * 0.7), cy = h * (0.15 + r.NextDouble() * 0.4);
            double ciclo = 3.5 + r.NextDouble() * 3, atraso = r.NextDouble() * ciclo, raio = (140 + r.NextDouble() * 120) * s;
            var cor = cores[r.Next(cores.Length)];
            for (int k = 0; k < 28; k++)
            {
                double ang = k * 2 * Math.PI / 28;
                var p = Brilho(cor, 7 * s, 255);
                var t = Mover(p); Pos(p, cx, cy); c.Children.Add(p);
                KF(t, TranslateTransform.XProperty, ciclo, atraso, 0, Math.Cos(ang) * raio);
                KF(t, TranslateTransform.YProperty, ciclo, atraso, 0, Math.Sin(ang) * raio + 40 * s);
                KF(p, UIElement.OpacityProperty, ciclo, atraso, 1, 0);
            }
        }
        return c;
    }

    /// <summary>Anima de <paramref name="de"/> a <paramref name="para"/> em 1,4 s e espera o resto do ciclo.</summary>
    private static void KF(IAnimatable alvo, DependencyProperty p, double ciclo, double atraso, double de, double para)
    {
        var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(ciclo), RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(atraso) };
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(de, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        a.KeyFrames.Add(new EasingDoubleKeyFrame(para, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.4)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(p == UIElement.OpacityProperty ? 0 : para, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(ciclo))));
        Timeline.SetDesiredFrameRate(a, 30);
        Animar(alvo, p, a);
    }

    /// <summary>Gradiente fluido: manchas grandes de cor se misturando.</summary>
    private static Canvas Fluido(double w, double h)
    {
        var c = Fundo(w, h, C(0x10162E), C(0x1A0E2E));
        var r = new Random(22); double s = S(w, h);
        Color[] cores = [C(0x5B8CFF), C(0xFF5FA8), C(0x47E0C8), C(0xFFB65C), C(0x9B6BFF)];
        for (int i = 0; i < 8; i++)
        {
            var m = Brilho(cores[i % cores.Length], (420 + r.NextDouble() * 300) * s, 190);
            var t = Mover(m); Pos(m, r.NextDouble() * w - 400 * s, r.NextDouble() * h - 400 * s); c.Children.Add(m);
            Animar(t, TranslateTransform.XProperty, Anim(-300 * s, 300 * s, 18 + r.NextDouble() * 14, true, -r.NextDouble() * 18, new SineEase()));
            Animar(t, TranslateTransform.YProperty, Anim(-220 * s, 220 * s, 14 + r.NextDouble() * 12, true, -r.NextDouble() * 14, new SineEase()));
        }
        return c;
    }

    /// <summary>Pulso geométrico: anéis e polígonos girando e pulsando.</summary>
    private static Canvas Pulso(double w, double h)
    {
        var c = Fundo(w, h, C(0x05070D), C(0x0D1424));
        double s = S(w, h);
        Color[] cores = [C(0x4CC2FF), C(0x7C6CFF), C(0xFF5FA8)];
        for (int i = 0; i < 9; i++)
        {
            double raio = (60 + i * 55) * s;
            int lados = 3 + i % 4;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                for (int k = 0; k <= lados; k++)
                {
                    double a = k * 2 * Math.PI / lados - Math.PI / 2;
                    var pt = new Point(w / 2 + Math.Cos(a) * raio, h / 2 + Math.Sin(a) * raio);
                    if (k == 0) ctx.BeginFigure(pt, false, true); else ctx.LineTo(pt, true, true);
                }
            }
            var forma = new Path { Data = g, Stroke = new SolidColorBrush(A(cores[i % 3], 200)), StrokeThickness = 2 * s };
            var giro = new RotateTransform(0, w / 2, h / 2);
            var esc = new ScaleTransform(1, 1, w / 2, h / 2);
            var grupo = new TransformGroup(); grupo.Children.Add(esc); grupo.Children.Add(giro);
            forma.RenderTransform = grupo; c.Children.Add(forma);
            Animar(giro, RotateTransform.AngleProperty, Anim(0, i % 2 == 0 ? 360 : -360, 30 + i * 6));
            Animar(esc, ScaleTransform.ScaleXProperty, Anim(0.92, 1.08, 2.4, true, -i * 0.3, new SineEase()));
            Animar(esc, ScaleTransform.ScaleYProperty, Anim(0.92, 1.08, 2.4, true, -i * 0.3, new SineEase()));
        }
        c.Children.Add(Pos2(Brilho(C(0x4CC2FF), 160 * s, 160), w / 2 - 160 * s, h / 2 - 160 * s));
        return c;
    }
}

/// <summary>Imagens paradas das cenas: miniatura da galeria e papel de parede de reserva (quando a animação pausa).</summary>
public static class FotoCena
{
    /// <summary>Desenha o primeiro quadro da cena (thread STA).</summary>
    public static System.Windows.Media.Imaging.BitmapSource Desenhar(Cena c, int w, int h)
    {
        // Avança os relógios alguns segundos: o quadro zero tem partículas fora da tela ou ainda não lançadas.
        var relogios = new List<System.Windows.Media.Animation.AnimationClock>();
        CenasAnimadas.Relogios = relogios;
        Canvas raiz;
        try { raiz = c.Criar(w, h); } finally { CenasAnimadas.Relogios = null; }
        foreach (var r in relogios) r.Controller?.SeekAlignedToLastTick(TimeSpan.FromSeconds(Math.Max(0, 6.6 - (r.Timeline.BeginTime?.TotalSeconds ?? 0))), System.Windows.Media.Animation.TimeSeekOrigin.BeginTime);
        raiz.Measure(new Size(w, h));
        raiz.Arrange(new Rect(0, 0, w, h));
        raiz.UpdateLayout();
        return Temas.Arquivos.Rasterizar(raiz, w, h);
    }

    /// <summary>PNG da cena no tamanho da tela (com cache em disco).</summary>
    public static string Gerar(Cena c, int w, int h, string pasta)
    {
        System.IO.Directory.CreateDirectory(pasta);
        var arq = System.IO.Path.Combine(pasta, $"cena-{c.Id}-{w}x{h}.png");
        if (!System.IO.File.Exists(arq)) System.IO.File.WriteAllBytes(arq, Temas.Arquivos.EmSta(() => Temas.Arquivos.Png(Desenhar(c, w, h))));
        return arq;
    }
}
