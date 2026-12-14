using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Layerfold.Modules.Widgets;

/// <summary>Opções dos widgets (vindas do módulo).</summary>
public sealed record OpcoesWidgets(
    bool Relogio, bool Calendario, bool Clima, bool Desempenho, bool Midia, bool Notas,
    bool Segundos, bool H24, string Cidade, bool Fahrenheit,
    string Estilo, double Opacidade, double Escala, string Camada, bool Travado, Color Cor)
{
    public static readonly OpcoesWidgets Padrao = new(true, false, false, true, false, false, false, true, "", false,
        "vidro", 0.85, 1.0, "area", false, Color.FromRgb(0x4C, 0xC2, 0xFF));

    public bool Ligado(string id) => id switch
    {
        "relogio" => Relogio, "calendario" => Calendario, "clima" => Clima,
        "desempenho" => Desempenho, "midia" => Midia, "notas" => Notas, _ => false,
    };
}

/// <summary>Pincéis e peças de desenho compartilhados pelos widgets (cartão, textos, barras, ícones de tempo).</summary>
internal static class VisualWidget
{
    public static bool Claro(OpcoesWidgets o) => o.Estilo == "claro";

    public static Brush Fundo(OpcoesWidgets o)
    {
        byte a = (byte)(Math.Clamp(o.Opacidade, 0.2, 1) * 255);
        Brush b = o.Estilo switch
        {
            "claro" => new LinearGradientBrush(Color.FromArgb(a, 250, 251, 253), Color.FromArgb(a, 236, 239, 245), 90),
            "escuro" => new SolidColorBrush(Color.FromArgb(a, 16, 17, 22)),
            "destaque" => new LinearGradientBrush(Color.FromArgb(a, Mix(o.Cor.R, 20, .55), Mix(o.Cor.G, 22, .55), Mix(o.Cor.B, 32, .55)),
                                                 Color.FromArgb(a, Mix(o.Cor.R, 10, .8), Mix(o.Cor.G, 12, .8), Mix(o.Cor.B, 20, .8)), 45),
            _ => new LinearGradientBrush(Color.FromArgb((byte)(a * .78), 34, 38, 50), Color.FromArgb((byte)(a * .72), 18, 20, 28), 90),
        };
        b.Freeze();
        return b;
    }

    private static byte Mix(byte c, byte alvo, double t) => (byte)(c + (alvo - c) * t);

    public static Brush Borda(OpcoesWidgets o) => Congelar(new SolidColorBrush(Claro(o) ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255)));
    public static Brush Texto(OpcoesWidgets o) => Congelar(new SolidColorBrush(Claro(o) ? Color.FromRgb(27, 29, 36) : Colors.White));
    public static Brush Suave(OpcoesWidgets o) => Congelar(new SolidColorBrush(Claro(o) ? Color.FromArgb(160, 27, 29, 36) : Color.FromArgb(175, 255, 255, 255)));
    public static Brush Trilha(OpcoesWidgets o) => Congelar(new SolidColorBrush(Claro(o) ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(38, 255, 255, 255)));
    public static Brush Destaque(OpcoesWidgets o) => Congelar(new SolidColorBrush(o.Estilo == "destaque" ? Colors.White : o.Cor));

    public static T Congelar<T>(T b) where T : Freezable { b.Freeze(); return b; }

    public static readonly FontFamily Fonte = new("Segoe UI");
    public static readonly FontFamily FonteLeve = new("Segoe UI Light");
    public static readonly FontFamily Glifos = new("Segoe MDL2 Assets");

    public static TextBlock Txt(string texto, double tamanho, Brush cor, FontWeight? peso = null, FontFamily? fonte = null) => new()
    {
        Text = texto, FontSize = tamanho, Foreground = cor, FontWeight = peso ?? FontWeights.Normal, FontFamily = fonte ?? Fonte,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    /// <summary>Barra de progresso fina (trilha + preenchimento).</summary>
    public static (Grid Barra, Rectangle Cheio) Barra(OpcoesWidgets o, Brush cor)
    {
        var g = new Grid { Height = 6, ClipToBounds = true };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Trilha(o) });
        var cheio = new Rectangle { Fill = cor, RadiusX = 3, RadiusY = 3, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        g.Children.Add(cheio);
        return (g, cheio);
    }

    // ------------------------------------------------------------------ ícones de tempo

    private static readonly Brush Sol = Congelar(new RadialGradientBrush(Color.FromRgb(255, 224, 120), Color.FromRgb(255, 176, 46)));
    private static readonly Brush Lua = Congelar(new SolidColorBrush(Color.FromRgb(236, 230, 200)));
    private static readonly Brush Gota = Congelar(new SolidColorBrush(Color.FromRgb(90, 180, 255)));
    private static readonly Brush Raio = Congelar(new SolidColorBrush(Color.FromRgb(255, 205, 70)));

    /// <summary>Ícone do tempo desenhado em vetor (fica nítido em qualquer tamanho).</summary>
    public static Canvas IconeTempo(int codigo, bool dia, double t, OpcoesWidgets o)
    {
        int g = TextosWidget.Grupo(codigo);
        var c = new Canvas { Width = t, Height = t };
        bool soCeu = g is 0, parcial = g is 1 or 2;
        var nuvem = Claro(o) ? Color.FromRgb(160, 170, 190) : Color.FromRgb(226, 232, 242);
        if (g == 95) nuvem = Claro(o) ? Color.FromRgb(110, 116, 135) : Color.FromRgb(150, 158, 178);

        if (soCeu || parcial)
        {
            double r = soCeu ? t * .26 : t * .2, cx = soCeu ? t / 2 : t * .36, cy = soCeu ? t / 2 : t * .36;
            if (dia)
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    c.Children.Add(new Line
                    {
                        X1 = cx + Math.Cos(a) * r * 1.35, Y1 = cy + Math.Sin(a) * r * 1.35, X2 = cx + Math.Cos(a) * r * 1.75, Y2 = cy + Math.Sin(a) * r * 1.75,
                        Stroke = Sol, StrokeThickness = t * .05, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    });
                }
                c.Children.Add(Pos(new Ellipse { Width = 2 * r, Height = 2 * r, Fill = Sol }, cx - r, cy - r));
            }
            else
            {
                var lua = new CombinedGeometry(GeometryCombineMode.Exclude,
                    new EllipseGeometry(new Point(cx, cy), r * 1.1, r * 1.1), new EllipseGeometry(new Point(cx + r * .55, cy - r * .35), r * .95, r * .95));
                c.Children.Add(new Path { Data = lua, Fill = Lua });
            }
            if (soCeu) return c;
        }

        if (g == 45)
        {
            for (int i = 0; i < 3; i++)
                c.Children.Add(new Line
                {
                    X1 = t * (.18 + i * .04), X2 = t * (.82 - i * .04), Y1 = t * (.38 + i * .16), Y2 = t * (.38 + i * .16),
                    Stroke = new SolidColorBrush(nuvem), StrokeThickness = t * .07, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                });
            return c;
        }

        // Nuvem: três círculos e uma base arredondada.
        double y0 = parcial ? t * .12 : 0, escala = parcial ? .8 : 1, x0 = parcial ? t * .2 : 0;
        Geometry Circ(double x, double y, double r) => new EllipseGeometry(new Point(x0 + x * t * escala, y0 + y * t * escala), r * t * escala, r * t * escala);
        var formas = new GeometryGroup { FillRule = FillRule.Nonzero };
        formas.Children.Add(Circ(.36, .5, .17)); formas.Children.Add(Circ(.55, .42, .22)); formas.Children.Add(Circ(.72, .55, .14));
        formas.Children.Add(new RectangleGeometry(new Rect(x0 + .2 * t * escala, y0 + .5 * t * escala, .6 * t * escala, .19 * t * escala), .09 * t * escala, .09 * t * escala));
        c.Children.Add(new Path { Data = formas, Fill = new SolidColorBrush(nuvem) });

        if (g is 51 or 61 or 65 or 80)
        {
            int n = g == 65 ? 4 : g == 51 ? 3 : 3;
            for (int i = 0; i < n; i++)
            {
                double x = t * (.3 + i * (.4 / Math.Max(1, n - 1)));
                c.Children.Add(g == 51
                    ? Pos(new Ellipse { Width = t * .06, Height = t * .06, Fill = Gota }, x, t * .78)
                    : new Line { X1 = x + t * .04, Y1 = t * .76, X2 = x - t * .02, Y2 = t * .92, Stroke = Gota, StrokeThickness = t * .055, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            }
        }
        else if (g == 71)
        {
            for (int i = 0; i < 3; i++)
                c.Children.Add(Pos(new Ellipse { Width = t * .08, Height = t * .08, Fill = Brushes.White, Stroke = new SolidColorBrush(nuvem), StrokeThickness = 1 }, t * (.3 + i * .18), t * (.8 + (i % 2) * .06)));
        }
        else if (g == 95)
        {
            var raio = new Polygon { Fill = Raio };
            foreach (var (x, y) in new[] { (.52, .62), (.4, .82), (.5, .82), (.44, .98), (.62, .74), (.52, .74), (.58, .62) })
                raio.Points.Add(new Point(x * t, y * t));
            c.Children.Add(raio);
        }
        return c;
    }

    public static T Pos<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }
}
