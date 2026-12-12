using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Layerfold.Modules.Temas;

namespace Layerfold.Modules.Animado;

/// <summary>
/// Versões animadas dos temas do Layerfold: o papel de parede do tema como fundo e, por cima, elementos com
/// animações do WPF (rodam no thread de composição/GPU, limitadas a 30 quadros por segundo).
/// </summary>
public static class CenasAnimadas
{
    private const int Fps = 30;

    public static FrameworkElement Criar(Tema t, double w, double h)
    {
        var raiz = new Canvas { Width = w, Height = h, ClipToBounds = true };
        raiz.Children.Add(new Image { Source = GeradorPapelParede.Desenhar(t, (int)w, (int)h), Width = w, Height = h, Stretch = Stretch.Fill });
        var rnd = new Random(t.Id.GetHashCode() & 0xFFFF);
        double s = Math.Max(w, h) / 1920.0;
        switch (t.Motivo)
        {
            case Motivo.Aurora: Aurora(raiz, t, w, h, s, rnd); break;
            case Motivo.Neon: Neon(raiz, t, w, h, s, rnd); break;
            case Motivo.Petalas: Petalas(raiz, t, w, h, s, rnd); break;
            case Motivo.Colinas: Vagalumes(raiz, t, w, h, s, rnd); break;
            case Motivo.Dunas: Areia(raiz, t, w, h, s, rnd); break;
            default: Particulas(raiz, t, w, h, s, rnd); break;
        }
        return raiz;
    }

    // ------------------------------------------------------------- utilitários

    /// <summary>Relógios das animações da cena sendo montada (o motor ajusta a velocidade de todos ao vivo).</summary>
    [ThreadStatic] internal static List<AnimationClock>? Relogios;

    /// <summary>Quando definido, <see cref="Animar"/> fixa o valor da animação neste segundo (miniaturas e reserva).</summary>
    [ThreadStatic] internal static double? TempoFoto;

    /// <summary>Valor de uma animação de número no segundo <paramref name="t"/> (com atraso, ida e volta, easing e quadros-chave).</summary>
    internal static double ValorEm(AnimationTimeline a, double t)
    {
        double local = t - (a.BeginTime?.TotalSeconds ?? 0);
        double dur = a.Duration.HasTimeSpan ? a.Duration.TimeSpan.TotalSeconds : 1;
        if (dur <= 0) dur = 1;
        if (a is DoubleAnimation d)
        {
            double de = d.From ?? 0, para = d.To ?? de;
            if (local <= 0) return de;
            double ciclo = d.AutoReverse ? 2 * dur : dur;
            double pos = local % ciclo / dur;
            if (pos > 1) pos = 2 - pos;
            double prog = d.EasingFunction?.Ease(pos) ?? pos;
            return de + (para - de) * prog;
        }
        var k = (DoubleAnimationUsingKeyFrames)a;
        if (k.KeyFrames.Count == 0) return 0;
        double s = local <= 0 ? 0 : local % dur;
        double anterior = k.KeyFrames[0].Value, inicio = 0;
        foreach (DoubleKeyFrame kf in k.KeyFrames)
        {
            double fim = kf.KeyTime.Type == KeyTimeType.TimeSpan ? kf.KeyTime.TimeSpan.TotalSeconds : dur;
            if (s <= fim)
            {
                double prog = fim > inicio ? (s - inicio) / (fim - inicio) : 1;
                return kf.InterpolateValue(anterior, Math.Clamp(prog, 0, 1));
            }
            anterior = kf.Value; inicio = fim;
        }
        return anterior;
    }

    /// <summary>Aplica a animação por um relógio próprio (em vez de BeginAnimation) e guarda o relógio.</summary>
    internal static void Animar(IAnimatable alvo, DependencyProperty p, AnimationTimeline a)
    {
        if (TempoFoto is { } t && a is DoubleAnimation or DoubleAnimationUsingKeyFrames)
        {
            // Modo foto: só o valor naquele instante, sem relógio (relógios em threads de desenho em
            // segundo plano podem travar o sistema de renderização do WPF).
            ((DependencyObject)alvo).SetValue(p, ValorEm(a, t));
            return;
        }
        var c = a.CreateClock();
        alvo.ApplyAnimationClock(p, c);
        Relogios?.Add(c);
    }

    internal static DoubleAnimation Anim(double de, double para, double segundos, bool vaiVolta = false, double atraso = 0, IEasingFunction? easing = null)
    {
        var a = new DoubleAnimation(de, para, TimeSpan.FromSeconds(segundos))
        {
            RepeatBehavior = RepeatBehavior.Forever, AutoReverse = vaiVolta, BeginTime = TimeSpan.FromSeconds(atraso), EasingFunction = easing,
        };
        Timeline.SetDesiredFrameRate(a, Fps);
        return a;
    }

    internal static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    internal static Ellipse Brilho(Color c, double r, byte alfa)
    {
        var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = new RadialGradientBrush(A(c, alfa), A(c, 0)), IsHitTestVisible = false };
        return e;
    }

    internal static void Pos(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }

    // ------------------------------------------------------------- cenas

    /// <summary>Aurora: véus de luz que ondulam e respiram; estrelas piscando.</summary>
    private static void Aurora(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        Color[] cores = [t.Cor1, t.Cor2, t.Cor3];
        for (int i = 0; i < 5; i++)
        {
            var veu = Brilho(cores[i % 3], 520 * s, 70);
            veu.Width = 1300 * s; veu.Height = 380 * s;
            var tr = new TranslateTransform();
            veu.RenderTransform = tr;
            Pos(veu, w * (0.05 + i * 0.18) - 500 * s, h * (0.22 + (i % 2) * 0.08));
            c.Children.Add(veu);
            Animar(tr, TranslateTransform.XProperty, Anim(-140 * s, 140 * s, 14 + i * 3, true, -i * 2.5, new SineEase()));
            Animar(veu, UIElement.OpacityProperty, Anim(0.35, 1, 6 + i, true, -i, new SineEase()));
        }
        Estrelas(c, w, h * 0.6, s, r, 70);
    }

    /// <summary>Cyber: linhas da grade correndo em direção à tela; sol pulsando.</summary>
    private static void Neon(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        double horizonte = h * 0.58;
        var sol = Brilho(t.Cor1, 520 * s, 90);
        Pos(sol, w / 2 - 520 * s, horizonte - 600 * s);
        c.Children.Insert(1, sol);
        Animar(sol, UIElement.OpacityProperty, Anim(0.5, 1, 3, true, 0, new SineEase()));
        var pincel = new SolidColorBrush(A(t.Cor2, 230)); pincel.Freeze();
        for (int i = 0; i < 12; i++)
        {
            var linha = new Rectangle { Width = w, Height = Math.Max(1.5, 2.5 * s), Fill = pincel, IsHitTestVisible = false };
            var tr = new TranslateTransform();
            linha.RenderTransform = tr;
            Pos(linha, 0, 0);
            c.Children.Add(linha);
            // Aceleração (QuadraticEase In) dá a sensação de perspectiva: devagar no horizonte, rápido perto.
            Animar(tr, TranslateTransform.YProperty, Anim(horizonte, h, 4.8, false, -i * 0.4, new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            Animar(linha, UIElement.OpacityProperty, Anim(0.15, 1, 4.8, false, -i * 0.4, new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        }
        Estrelas(c, w, horizonte * 0.6, s, r, 40);
    }

    /// <summary>Sakura: pétalas caindo na diagonal, girando.</summary>
    private static void Petalas(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        for (int i = 0; i < 46; i++)
        {
            double tam = (8 + r.NextDouble() * 12) * s;
            var p = new Ellipse
            {
                Width = tam, Height = tam * 0.62, IsHitTestVisible = false,
                Fill = new SolidColorBrush(A(i % 3 == 0 ? t.Cor2 : t.Cor1, (byte)(150 + r.Next(90)))),
            };
            var grupo = new TransformGroup();
            var gira = new RotateTransform(0, tam / 2, tam / 3);
            var anda = new TranslateTransform();
            grupo.Children.Add(gira); grupo.Children.Add(anda);
            p.RenderTransform = grupo;
            double x0 = r.NextDouble() * w * 1.2 - w * 0.1, dur = 12 + r.NextDouble() * 10, atraso = -r.NextDouble() * dur;
            Pos(p, x0, -40 * s);
            c.Children.Add(p);
            Animar(anda, TranslateTransform.YProperty, Anim(0, h + 80 * s, dur, false, atraso));
            Animar(anda, TranslateTransform.XProperty, Anim(0, -w * (0.15 + r.NextDouble() * 0.2), dur, false, atraso));
            Animar(gira, RotateTransform.AngleProperty, Anim(0, r.Next(2) == 0 ? 360 : -360, 3 + r.NextDouble() * 4));
        }
    }

    /// <summary>Floresta: vagalumes flutuando e piscando.</summary>
    private static void Vagalumes(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        for (int i = 0; i < 38; i++)
        {
            var v = Brilho(t.Cor3, (6 + r.NextDouble() * 6) * s, 230);
            var tr = new TranslateTransform();
            v.RenderTransform = tr;
            Pos(v, r.NextDouble() * w, h * (0.45 + r.NextDouble() * 0.5));
            c.Children.Add(v);
            Animar(tr, TranslateTransform.XProperty, Anim(-40 * s, 40 * s, 5 + r.NextDouble() * 6, true, -r.NextDouble() * 6, new SineEase()));
            Animar(tr, TranslateTransform.YProperty, Anim(-30 * s, 30 * s, 4 + r.NextDouble() * 5, true, -r.NextDouble() * 5, new SineEase()));
            Animar(v, UIElement.OpacityProperty, Anim(0, 1, 1.5 + r.NextDouble() * 2.5, true, -r.NextDouble() * 3, new SineEase()));
        }
    }

    /// <summary>Duna: sol pulsando e grãos de areia levados pelo vento.</summary>
    private static void Areia(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        var sol = Brilho(Color.FromRgb(255, 236, 200), 380 * s, 110);
        Pos(sol, w * 0.28 - 380 * s, h * 0.3 - 380 * s);
        c.Children.Insert(1, sol);
        Animar(sol, UIElement.OpacityProperty, Anim(0.5, 1, 5, true, 0, new SineEase()));
        for (int i = 0; i < 70; i++)
        {
            double tam = (2 + r.NextDouble() * 3) * s;
            var g = new Ellipse { Width = tam, Height = tam, Fill = new SolidColorBrush(A(t.Cor3, (byte)(120 + r.Next(120)))), IsHitTestVisible = false };
            var tr = new TranslateTransform();
            g.RenderTransform = tr;
            Pos(g, -20, h * (0.5 + r.NextDouble() * 0.45));
            c.Children.Add(g);
            double dur = 6 + r.NextDouble() * 6, atraso = -r.NextDouble() * dur;
            Animar(tr, TranslateTransform.XProperty, Anim(0, w + 40, dur, false, atraso));
            Animar(tr, TranslateTransform.YProperty, Anim(-12 * s, 12 * s, 1.5 + r.NextDouble() * 2, true, -r.NextDouble() * 2, new SineEase()));
        }
    }

    /// <summary>Grafite: partículas subindo devagar e um brilho que respira.</summary>
    private static void Particulas(Canvas c, Tema t, double w, double h, double s, Random r)
    {
        var halo = Brilho(t.Cor1, 520 * s, 70);
        Pos(halo, w * 0.66 - 520 * s, h * 0.5 - 520 * s);
        c.Children.Insert(1, halo);
        Animar(halo, UIElement.OpacityProperty, Anim(0.3, 1, 6, true, 0, new SineEase()));
        for (int i = 0; i < 60; i++)
        {
            var p = Brilho(i % 4 == 0 ? t.Cor1 : t.Cor2, (2 + r.NextDouble() * 3) * s, 200);
            var tr = new TranslateTransform();
            p.RenderTransform = tr;
            Pos(p, r.NextDouble() * w, h + 10);
            c.Children.Add(p);
            double dur = 14 + r.NextDouble() * 12, atraso = -r.NextDouble() * dur;
            Animar(tr, TranslateTransform.YProperty, Anim(0, -h - 30, dur, false, atraso));
            Animar(p, UIElement.OpacityProperty, Anim(0.2, 1, 3 + r.NextDouble() * 3, true, -r.NextDouble() * 3, new SineEase()));
        }
    }

    private static void Estrelas(Canvas c, double w, double h, double s, Random r, int n)
    {
        for (int i = 0; i < n; i++)
        {
            double tam = (1.5 + r.NextDouble() * 2.5) * s;
            var e = new Ellipse { Width = tam, Height = tam, Fill = Brushes.White, IsHitTestVisible = false };
            Pos(e, r.NextDouble() * w, r.NextDouble() * h);
            c.Children.Add(e);
            Animar(e, UIElement.OpacityProperty, Anim(0.1, 1, 1.5 + r.NextDouble() * 3, true, -r.NextDouble() * 3, new SineEase()));
        }
    }
}
