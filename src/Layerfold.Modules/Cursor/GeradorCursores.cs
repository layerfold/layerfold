using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Layerfold.Interop;

namespace Layerfold.Modules.Cursor;

/// <summary>
/// Desenha os cursores dos temas do Layerfold (vetoriais, desenho próprio) e grava os .cur.
/// Cada forma é desenhada numa caixa de 32×32 unidades e escalada para cada resolução.
/// </summary>
public static class GeradorCursores
{
    private sealed record Forma(string Caminho, double X, double Y, double Rotacao = 0, string? Extra = null, bool ExtraVazado = false);

    private const string Seta = "M3,2 L3,24.5 L8.6,19.2 L12.4,27.6 L16.1,26 L12.4,17.8 L19.8,17.8 Z";
    private const string SetaDupla = "M16,2.5 L23,10 H18.6 V22 H23 L16,29.5 L9,22 H13.4 V10 H9 Z";
    private const string Anel = "M16,4.5 A11.5,11.5 0 1 1 15.99,4.5 Z M16,9 A7,7 0 1 0 16.01,9 Z";

    private static readonly Dictionary<string, Forma> Formas = new()
    {
        ["Arrow"] = new(Seta, 3, 2),
        ["Help"] = new(Seta, 3, 2, Extra: "M23,19 A6,6 0 1 1 22.99,19 Z", ExtraVazado: true),
        ["AppStarting"] = new(Seta, 3, 2, Extra: "M24,18 A5.5,5.5 0 1 1 23.99,18 Z M24,21 A2.5,2.5 0 1 0 24.01,21 Z"),
        ["Wait"] = new(Anel, 16, 16),
        ["Crosshair"] = new("M15,3 H17 V13 H15 Z M15,19 H17 V29 H15 Z M3,15 H13 V17 H3 Z M19,15 H29 V17 H19 Z", 16, 16),
        ["IBeam"] = new("M10,4 H14 L16,5.6 L18,4 H22 V6.6 H18.6 C17.6,6.6 17.3,7 17.3,7.9 V24.1 C17.3,25 17.6,25.4 18.6,25.4 H22 V28 H18 L16,26.4 L14,28 H10 V25.4 H13.4 C14.4,25.4 14.7,25 14.7,24.1 V7.9 C14.7,7 14.4,6.6 13.4,6.6 H10 Z", 16, 16),
        ["NWPen"] = new("M4,28 L6,20.5 L21.5,5 A2.5,2.5 0 0 1 25,5 L27,7 A2.5,2.5 0 0 1 27,10.5 L11.5,26 Z", 4, 28),
        ["No"] = new("M16,3.5 A12.5,12.5 0 1 1 15.99,3.5 Z M16,7.5 A8.5,8.5 0 0 0 9.3,21.2 L21.2,9.3 A8.5,8.5 0 0 0 16,7.5 Z M22.7,10.8 L10.8,22.7 A8.5,8.5 0 0 0 22.7,10.8 Z", 16, 16),
        ["SizeNS"] = new(SetaDupla, 16, 16),
        ["SizeWE"] = new(SetaDupla, 16, 16, 90),
        ["SizeNWSE"] = new(SetaDupla, 16, 16, -45),
        ["SizeNESW"] = new(SetaDupla, 16, 16, 45),
        ["SizeAll"] = new("M16,2 L21,7.5 H17.6 V14.4 H24.5 V11 L30,16 L24.5,21 V17.6 H17.6 V24.5 H21 L16,30 L11,24.5 H14.4 V17.6 H7.5 V21 L2,16 L7.5,11 V14.4 H14.4 V7.5 H11 Z", 16, 16),
        ["UpArrow"] = new("M16,2 L26,13.5 H19.6 V30 H12.4 V13.5 H6 Z", 16, 2),
        ["Hand"] = new("M11.5,4.5 A2,2 0 0 1 15.5,4.5 V13 H16.3 V11 A2,2 0 0 1 20.3,11 V13.2 H20.8 V12 A2,2 0 0 1 24.8,12 V14 H25.2 V13.6 A2,2 0 0 1 29,13.6 V21 C29,26 26,29.5 21,29.5 H18 C15,29.5 13,28 11.5,25.6 L7,18.8 A2,2 0 0 1 10.2,16.4 L11.5,18 Z", 13.5, 2.5),
    };

    public static readonly string[] Temas = ["neon", "oceano", "grafite", "por-do-sol"];

    /// <summary>Gera (se preciso) os .cur do tema no tamanho base e devolve nome do cursor → arquivo.</summary>
    public static Dictionary<string, string> Gerar(string pasta, string tema, int tamanhoBase)
    {
        var destino = Path.Combine(pasta, $"{tema}-{tamanhoBase}");
        var arquivos = Formas.Keys.ToDictionary(n => n, n => Path.Combine(destino, n + ".cur"));
        if (arquivos.Values.All(File.Exists)) return arquivos;

        Exception? erro = null;
        var t = new Thread(() =>
        {
            try
            {
                // Resoluções para 100%, 125%, 150% e 200% de escala.
                int[] tamanhos = new[] { 1.0, 1.25, 1.5, 2.0 }.Select(f => (int)Math.Round(tamanhoBase * f)).Where(s => s <= 256).Distinct().ToArray();
                foreach (var (nome, forma) in Formas)
                    Cursores.SalvarCur(arquivos[nome], tamanhos.Select(s => Desenhar(forma, tema, s)).ToList());
            }
            catch (Exception ex) { erro = ex; }
            finally { System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown(); }
        });
        t.SetApartmentState(ApartmentState.STA); // o desenho do WPF exige STA
        t.Start();
        t.Join();
        if (erro is not null) throw new InvalidOperationException("Falha ao gerar os cursores.", erro);
        return arquivos;
    }

    /// <summary>Desenha todos os cursores do tema em memória (para pré-visualização e testes).</summary>
    public static List<(string Nome, ImagemCursor Imagem)> DesenharTema(string tema, int tam)
    {
        var lista = new List<(string, ImagemCursor)>();
        // Já numa thread STA (a da interface): desenha aqui mesmo. Esperar outra thread de desenho com Join
        // bloqueia a interface e pode travá-la se outra geração estiver em andamento.
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            foreach (var (n, f) in Formas) lista.Add((n, Desenhar(f, tema, tam)));
            return lista;
        }
        var t = new Thread(() =>
        {
            try { foreach (var (n, f) in Formas) lista.Add((n, Desenhar(f, tema, tam))); }
            finally { System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown(); }
        });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        return lista;
    }

    private static ImagemCursor Desenhar(Forma f, string tema, int tam)
    {
        var (preench, contorno, brilho) = Cores(tema);
        double esc = tam / 32.0;
        var geo = Geometry.Parse(f.Caminho).Clone();
        geo.Transform = new RotateTransform(f.Rotacao, 16, 16);

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(esc, esc));
            var caneta = new Pen(contorno, 1.4) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(preench, caneta, geo);
            if (f.Extra is not null)
            {
                var extra = Geometry.Parse(f.Extra);
                dc.DrawGeometry(f.ExtraVazado ? contorno : preench, caneta, extra);
                if (f.ExtraVazado) // "?" dentro do círculo de ajuda
                {
                    var ft = new FormattedText("?", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 9, preench, 1.0);
                    dc.DrawText(ft, new Point(23 - ft.Width / 2, 25 - ft.Height / 2));
                }
            }
            dc.Pop();
        }
        // Brilho (neon) ou sombra discreta (demais), para o cursor se destacar em qualquer fundo.
        visual.Effect = brilho is { } c
            ? new DropShadowEffect { Color = c, BlurRadius = 6 * esc, ShadowDepth = 0, Opacity = 0.85 }
            : new DropShadowEffect { Color = Colors.Black, BlurRadius = 3 * esc, ShadowDepth = 1.2 * esc, Direction = 300, Opacity = 0.35 };

        var rtb = new RenderTargetBitmap(tam, tam, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var px = new byte[tam * tam * 4];
        rtb.CopyPixels(px, tam * 4, 0);
        // .cur usa alfa direto: desfaz a pré-multiplicação.
        for (int i = 0; i < px.Length; i += 4)
        {
            byte a = px[i + 3];
            if (a is 0 or 255) continue;
            px[i] = (byte)Math.Min(255, px[i] * 255 / a);
            px[i + 1] = (byte)Math.Min(255, px[i + 1] * 255 / a);
            px[i + 2] = (byte)Math.Min(255, px[i + 2] * 255 / a);
        }
        int hx = Math.Clamp((int)Math.Round(f.X * esc), 0, tam - 1), hy = Math.Clamp((int)Math.Round(f.Y * esc), 0, tam - 1);
        return new ImagemCursor(tam, px, hx, hy);
    }

    /// <summary>Mesmas cores da pré-visualização do app (PreviewDesktop).</summary>
    private static (Brush Preenchimento, Brush Contorno, Color? Brilho) Cores(string tema) => tema switch
    {
        "neon" => (new SolidColorBrush(Color.FromRgb(0x2B, 0xF5, 0xFF)), new SolidColorBrush(Color.FromRgb(0x00, 0x2A, 0x33)), Color.FromRgb(0x2B, 0xF5, 0xFF)),
        "oceano" => (new LinearGradientBrush(Color.FromRgb(0x4F, 0xAC, 0xFE), Color.FromRgb(0x00, 0xF2, 0xFE), 60), new SolidColorBrush(Color.FromRgb(0x02, 0x22, 0x40)), null),
        "grafite" => (new SolidColorBrush(Color.FromRgb(0x26, 0x27, 0x2C)), Brushes.White, null),
        "por-do-sol" => (new LinearGradientBrush(Color.FromRgb(0xFF, 0x9A, 0x44), Color.FromRgb(0xFC, 0x60, 0x76), 60), new SolidColorBrush(Color.FromRgb(0x40, 0x10, 0x18)), null),
        _ => (Brushes.White, Brushes.Black, null),
    };
}
