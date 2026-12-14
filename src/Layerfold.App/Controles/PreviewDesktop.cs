using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Layerfold.Core.Estado;
using Layerfold.Modules;

namespace Layerfold.App.Controles;

/// <summary>Valores que a pré-visualização precisa, derivados do estado dos módulos.</summary>
public sealed record PreviewEstado(
    double RaioJanela,
    bool Flutuante,
    double Margem,
    double RaioBarra,
    string Efeito,
    double Opacidade,
    bool Centralizado,
    string CursorTema,
    double CursorTamanho,
    bool Dividida = false,
    string? Papel = null,
    string? Icones = null)
{
    public static readonly PreviewEstado Original = new(0, false, 0, 0, "nenhum", 1, false, "padrao", 32);

    public static PreviewEstado De(EstadoModulos e)
    {
        var cantos = e.Obter(IdsModulo.Cantos);
        var flut = e.Obter(IdsModulo.BarraFlutuante);
        var trans = e.Obter(IdsModulo.BarraTransparente);
        var cur = e.Obter(IdsModulo.Cursor);
        return new PreviewEstado(
            // Windows 11: cantos nativos (8) que o módulo deixa retos ou menores. Windows 10: retos (módulo bloqueado).
            !Layerfold.Interop.SistemaOperacional.EhWindows11 ? 0
                : !cantos.Ativo ? 8 : cantos.Texto("estilo", "retos") == "pequenos" ? 4 : 0,
            flut.Ativo,
            flut.Ativo ? flut.Numero("margem", 8) : 0,
            flut.Ativo ? flut.Numero("raio", 12) : 0,
            trans.Ativo ? trans.Texto("efeito", "acrilico") : "nenhum",
            trans.Ativo ? trans.Numero("opacidade", 40) / 100.0 : 1,
            e.Obter(IdsModulo.IconesCentralizados).Ativo,
            cur.Ativo ? cur.Texto("tema", "neon") : "padrao",
            cur.Ativo ? cur.Numero("tamanho", 32) : 32,
            flut.Ativo && flut.Texto("estilo", "inteira") == "dividida",
            // Animado ligado manda; senão o papel de parede comum (tema ou "foto:<id>").
            e.Obter(IdsModulo.PapelAnimado) is { Ativo: true } pa && pa.Texto("conteudo", "") is { } c && c.StartsWith("anim:") ? c[5..]
                : e.Obter(IdsModulo.Papel) is { Ativo: true } pp ? pp.Texto("tema", "aurora") : null,
            e.Obter(IdsModulo.IconesSistema) is { Ativo: true } ii ? ii.Texto("tema", "aurora") : null);
    }
}

/// <summary>
/// Simulação fiel de uma área de trabalho (papel de parede, janelas, barra de tarefas e cursor).
/// É só desenho WPF: nunca toca no sistema.
/// </summary>
public sealed class PreviewDesktop : Decorator
{
    private const double L = 640, A = 360, AlturaBarra = 34, Slot = 34;
    private bool _dividida;
    private static readonly Duration Duracao = TimeSpan.FromMilliseconds(260);
    private static readonly IEasingFunction Easing = new CubicEase { EasingMode = EasingMode.EaseOut };

    public static readonly DependencyProperty EstadoProperty = DependencyProperty.Register(
        nameof(Estado), typeof(PreviewEstado), typeof(PreviewDesktop),
        new PropertyMetadata(PreviewEstado.Original, (d, _) => ((PreviewDesktop)d).AoMudarEstado()));

    public static readonly DependencyProperty AnimarProperty = DependencyProperty.Register(
        nameof(Animar), typeof(bool), typeof(PreviewDesktop), new PropertyMetadata(true));

    public PreviewEstado Estado { get => (PreviewEstado)GetValue(EstadoProperty); set => SetValue(EstadoProperty, value); }
    public bool Animar { get => (bool)GetValue(AnimarProperty); set => SetValue(AnimarProperty, value); }

    public static readonly DependencyProperty StretchProperty = DependencyProperty.Register(
        nameof(Stretch), typeof(Stretch), typeof(PreviewDesktop),
        new PropertyMetadata(Stretch.Uniform, (d, e) => ((PreviewDesktop)d)._viewbox.Stretch = (Stretch)e.NewValue));

    public Stretch Stretch { get => (Stretch)GetValue(StretchProperty); set => SetValue(StretchProperty, value); }

    private readonly Viewbox _viewbox;

    // Valores animados internos.
    private static DependencyProperty Anim(string nome, double padrao) => DependencyProperty.Register(
        nome, typeof(double), typeof(PreviewDesktop),
        new PropertyMetadata(padrao, (d, _) => ((PreviewDesktop)d).Atualizar()));

    private static readonly DependencyProperty RaioProp = Anim("AnimRaio", 0);
    private static readonly DependencyProperty MargemProp = Anim("AnimMargem", 0);
    private static readonly DependencyProperty RaioBarraProp = Anim("AnimRaioBarra", 0);
    private static readonly DependencyProperty CentroProp = Anim("AnimCentro", 0);
    private static readonly DependencyProperty TintaProp = Anim("AnimTinta", 1);
    private static readonly DependencyProperty DesfoqueProp = Anim("AnimDesfoque", 0);
    private static readonly DependencyProperty RuidoProp = Anim("AnimRuido", 0);
    private static readonly DependencyProperty CursorProp = Anim("AnimCursor", 1);

    private readonly Canvas _papel = new() { Width = L, Height = A };
    private readonly Grid _janelaTras, _janelaFrente;
    private readonly Grid _clipTras = new(), _clipFrente = new();
    private readonly Border _bordaTras = new(), _bordaFrente = new();
    private readonly Canvas _barra = new() { Height = AlturaBarra };
    private readonly Rectangle _barraDesfoque = new();
    private readonly VisualBrush _pincelDesfoque;
    private readonly Rectangle _barraTinta = new() { Fill = new SolidColorBrush(Color.FromRgb(0x10, 0x10, 0x13)) };
    private readonly Rectangle _barraRuido = new();
    private readonly Border _barraContorno = new() { BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)), BorderThickness = new Thickness(1) };
    private readonly Rectangle _barraSombra = new() { Fill = Brushes.Black, Effect = new BlurEffect { Radius = 14 } };
    private readonly Canvas _apps = new();
    private readonly Border _bandeja = new();
    private readonly Path _cursor = new();
    private readonly Image _cursorImagem = new() { Width = 22, Height = 22 };
    private readonly ScaleTransform _cursorEscala = new();
    private string _temaCursor = "";

    public PreviewDesktop()
    {
        var raiz = new Canvas { Width = L, Height = A, ClipToBounds = true };
        raiz.Clip = new RectangleGeometry(new Rect(0, 0, L, A), 10, 10);
        MontarPapel();
        raiz.Children.Add(_papel);

        _janelaTras = MontarJanelaClara();
        Canvas.SetLeft(_janelaTras, 300); Canvas.SetTop(_janelaTras, 40);
        raiz.Children.Add(_janelaTras);

        _janelaFrente = MontarJanelaEscura();
        Canvas.SetLeft(_janelaFrente, 64); Canvas.SetTop(_janelaFrente, 76);
        raiz.Children.Add(_janelaFrente);

        // Barra de tarefas: sombra, desfoque do papel, tinta, ruído (acrílico), conteúdo.
        raiz.Children.Add(_barraSombra);
        _pincelDesfoque = new VisualBrush(_papel) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
        _barraDesfoque.Fill = _pincelDesfoque;
        _barraDesfoque.Effect = ModoLeve
            ? new BlurEffect { Radius = 14, KernelType = KernelType.Box, RenderingBias = RenderingBias.Performance }
            : new BlurEffect { Radius = 22, KernelType = KernelType.Gaussian };
        _barraRuido.Fill = Ruido.Pincel;
        _barra.Children.Add(_barraDesfoque);
        _barra.Children.Add(_barraTinta);
        _barra.Children.Add(_barraRuido);
        MontarConteudoBarra();
        _barra.Children.Add(_barraContorno);
        raiz.Children.Add(_barra);

        _cursor.Data = Geometry.Parse("M0,0 L0,16 L4.2,12.2 L7,18.3 L9.6,17.1 L6.9,11.2 L12.2,11.2 Z");
        _cursor.StrokeThickness = 1.1;
        _cursor.StrokeLineJoin = PenLineJoin.Round;
        _cursor.RenderTransform = _cursorEscala;
        Canvas.SetLeft(_cursor, 318); Canvas.SetTop(_cursor, 178);
        raiz.Children.Add(_cursor);
        // Ponteiro real de pacotes e temas importados (imagem do próprio .cur/.ani).
        _cursorImagem.RenderTransform = _cursorEscala;
        _cursorImagem.Visibility = Visibility.Collapsed;
        RenderOptions.SetBitmapScalingMode(_cursorImagem, BitmapScalingMode.HighQuality);
        raiz.Children.Add(_cursorImagem);

        _viewbox = new Viewbox { Stretch = Stretch.Uniform, Child = raiz };
        Child = _viewbox;
        SnapsToDevicePixels = false;
        AplicarTemaCursor("padrao", false, 1);
        Atualizar();
    }

    private void AoMudarEstado()
    {
        var e = Estado ?? PreviewEstado.Original;
        var (tinta, desfoque, ruido) = e.Efeito switch
        {
            "transparente" => (e.Opacidade, 0.0, 0.0),
            "desfoque" => (e.Opacidade, 1.0, 0.0),
            "acrilico" => (Math.Max(0.08, e.Opacidade), 1.0, 1.0),
            _ => (0.94, 0.0, 0.0),
        };
        // A prévia é ~1/3 da tela real: os valores são ampliados para o efeito ficar legível.
        Ir(RaioProp, e.RaioJanela * 1.6);
        Ir(MargemProp, e.Flutuante ? 3 + e.Margem * 0.9 : 0);
        Ir(RaioBarraProp, e.Flutuante ? Math.Min(AlturaBarra / 2, e.RaioBarra * 1.2) : 0);
        Ir(CentroProp, e.Centralizado ? 1 : 0);
        _dividida = e.Dividida;
        Atualizar(); // trocar só o estilo não anima nenhuma propriedade
        Ir(TintaProp, tinta);
        Ir(DesfoqueProp, desfoque);
        Ir(RuidoProp, ruido);
        Ir(CursorProp, e.CursorTamanho / 32.0);
        AplicarTemaCursor(e.CursorTema, Animar, e.CursorTamanho / 32.0);
        AplicarTema(e.Papel, e.Icones);
    }

    // ---------------- Temas (papel de parede e ícones gerados) ----------------

    private static readonly Dictionary<string, ImageSource> CachePapel = new();
    private readonly Image _imagemTema = new() { Width = L, Height = A, Stretch = Stretch.UniformToFill, Opacity = 0 };
    private readonly List<Rectangle> _iconesPadrao = new();
    private readonly List<Image> _iconesTema = new();
    private string? _papelAtual, _iconesAtuais;

    private void AplicarTema(string? papel, string? icones)
    {
        if (papel != _papelAtual)
        {
            _papelAtual = papel;
            if (papel is not null)
            {
                if (!CachePapel.TryGetValue(papel, out var img))
                    CachePapel[papel] = img = papel.StartsWith("foto:") ? FotoPrevia(papel[5..]) : Layerfold.Modules.Temas.MiniaturaTema.Obter(Layerfold.Modules.Temas.CatalogoTemas.Obter(papel));
                _imagemTema.Source = img;
            }
            Fade(_imagemTema, papel is null ? 0 : 1);
        }
        if (icones != _iconesAtuais)
        {
            _iconesAtuais = icones;
            if (icones is not null)
            {
                var t = Layerfold.Modules.Temas.CatalogoTemas.Obter(icones);
                string[] nomes = ["computador", "usuario", "lixeira-vazia"];
                for (int i = 0; i < _iconesTema.Count; i++)
                    _iconesTema[i].Source = Layerfold.Modules.Temas.Arquivos.Rasterizar(Layerfold.Modules.Temas.GeradorIcones.Desenhar(t, nomes[i], 48), 48, 48);
            }
            foreach (var i in _iconesTema) Fade(i, icones is null ? 0 : 1);
            foreach (var r in _iconesPadrao) Fade(r, icones is null ? 1 : 0);
        }
    }

    /// <summary>Foto guardada (biblioteca 4K) reduzida para a prévia.</summary>
    private static ImageSource FotoPrevia(string id)
    {
        var f = Layerfold.Modules.Animado.BibliotecaPapeis.Obter(Layerfold.Modules.Animado.TipoPapel.Foto, id);
        if (f is null) return Layerfold.Modules.Temas.GeradorPapelParede.Desenhar(Layerfold.Modules.Temas.CatalogoTemas.Todos[0], 320, 180);
        var b = new BitmapImage();
        b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 1280; b.UriSource = new Uri(f.Caminho(Layerfold.Modules.Animado.TipoPapel.Foto)); b.EndInit(); b.Freeze();
        return b;
    }

    private void Fade(UIElement el, double alvo)
    {
        if (!Animar) { el.BeginAnimation(OpacityProperty, null); el.Opacity = alvo; return; }
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(alvo, TimeSpan.FromMilliseconds(320)) { EasingFunction = Easing });
    }

    private void Ir(DependencyProperty p, double alvo)
    {
        if (!Animar)
        {
            BeginAnimation(p, null);
            SetValue(p, alvo);
            return;
        }
        BeginAnimation(p, new DoubleAnimation(alvo, Duracao) { EasingFunction = Easing });
    }

    private double V(DependencyProperty p) => (double)GetValue(p);

    private void Atualizar()
    {
        if (_janelaFrente is null) return; // ainda no construtor

        double r = V(RaioProp);
        ArredondarJanela(_clipTras, _bordaTras, 236, 168, r);
        ArredondarJanela(_clipFrente, _bordaFrente, 300, 196, r);

        double m = V(MargemProp), rb = V(RaioBarraProp);
        // Igual ao sistema: a barra fica encostada embaixo (ali o Windows desenha o traço dos apps abertos);
        // a margem afasta as laterais e há só um pequeno recuo em cima.
        double topo = Math.Min(m, 4);
        double bx = m, by = A - AlturaBarra, bw = L - 2 * m, hb = AlturaBarra - topo;
        Canvas.SetLeft(_barra, bx); Canvas.SetTop(_barra, by);
        _barra.Width = bw;

        // Ícones dos programas: posição padrão (após a busca) ou centralizada.
        double larguraApps = 6 * Slot;
        double xPadrao = 164, xCentro = (bw - larguraApps) / 2;
        double xApps = xPadrao + (xCentro - xPadrao) * V(CentroProp);
        Canvas.SetLeft(_apps, xApps);
        Canvas.SetLeft(_bandeja, bw - 118);

        if (_dividida && m > 0)
        {
            // Estilo dividido: Iniciar+busca, apps e bandeja em pílulas separadas.
            double r2 = Math.Min(rb, hb / 2);
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            g.Children.Add(new RectangleGeometry(new Rect(0, topo, xPadrao - 8, hb), r2, r2));
            g.Children.Add(new RectangleGeometry(new Rect(Math.Max(xPadrao - 4, xApps - 6), topo, larguraApps + 12, hb), r2, r2));
            g.Children.Add(new RectangleGeometry(new Rect(bw - 124, topo, 124, hb), r2, r2));
            _barra.Clip = g;
        }
        else _barra.Clip = new RectangleGeometry(new Rect(0, topo, bw, hb), rb, rb);

        Canvas.SetLeft(_barraSombra, bx + 2); Canvas.SetTop(_barraSombra, by + 3);
        _barraSombra.Width = Math.Max(0, bw - 4); _barraSombra.Height = AlturaBarra;
        _barraSombra.RadiusX = _barraSombra.RadiusY = rb;
        _barraSombra.Opacity = _dividida ? 0 : Math.Min(1, m / 4) * 0.45;

        const double folga = 24;
        _pincelDesfoque.Viewbox = new Rect(bx - folga, by - folga, bw + 2 * folga, AlturaBarra + 2 * folga);
        Canvas.SetLeft(_barraDesfoque, -folga); Canvas.SetTop(_barraDesfoque, -folga);
        _barraDesfoque.Width = bw + 2 * folga; _barraDesfoque.Height = AlturaBarra + 2 * folga;
        _barraDesfoque.Opacity = V(DesfoqueProp);

        _barraTinta.Width = bw; _barraTinta.Height = AlturaBarra;
        _barraTinta.Opacity = V(TintaProp);
        _barraRuido.Width = bw; _barraRuido.Height = AlturaBarra;
        _barraRuido.Opacity = V(RuidoProp) * 0.5;
        _barraContorno.Width = bw; _barraContorno.Height = AlturaBarra;
        _barraContorno.CornerRadius = new CornerRadius(rb);
        _barraContorno.Opacity = _dividida ? 0 : Math.Min(1, m / 3);
        Canvas.SetTop(_barraContorno, topo); _barraContorno.Height = hb;

        _cursorEscala.ScaleX = _cursorEscala.ScaleY = V(CursorProp);
    }

    private static void ArredondarJanela(Grid clip, Border borda, double w, double h, double r)
    {
        clip.Clip = new RectangleGeometry(new Rect(0, 0, w, h), r, r);
        borda.CornerRadius = new CornerRadius(r);
    }

    // ---------------- Montagem dos elementos ----------------

    private void MontarPapel()
    {
        _papel.Children.Add(new Rectangle
        {
            Width = L, Height = A,
            Fill = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromRgb(0x0E, 0x17, 0x38), 0),
                new(Color.FromRgb(0x2A, 0x16, 0x4E), 0.55),
                new(Color.FromRgb(0x0A, 0x35, 0x4A), 1),
            }, new Point(0, 0), new Point(1, 1)),
        });
        var bolhaDestaque = Bolha(330, -70, -90, Colors.White, 0.6);
        bolhaDestaque.SetResourceReference(Shape.FillProperty, "Destaque");
        _papel.Children.Add(bolhaDestaque);
        _papel.Children.Add(Bolha(250, 430, 140, Color.FromRgb(0xFF, 0x4D, 0x8D), 0.42));
        _papel.Children.Add(Bolha(230, 250, -80, Color.FromRgb(0x7C, 0x3A, 0xED), 0.5));
        _papel.Children.Add(Bolha(200, 40, 220, Color.FromRgb(0x06, 0xB6, 0xD4), 0.3));
        _papel.Children.Add(_imagemTema);

        // Ícones da área de trabalho.
        for (int i = 0; i < 3; i++)
        {
            var ic = new Rectangle { Width = 18, Height = 15, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xD2, 0x6B)) };
            Canvas.SetLeft(ic, 15); Canvas.SetTop(ic, 14 + i * 44);
            var rot = new Rectangle { Width = 26, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)) };
            Canvas.SetLeft(rot, 11); Canvas.SetTop(rot, 34 + i * 44);
            _papel.Children.Add(ic);
            _papel.Children.Add(rot);
            _iconesPadrao.Add(ic);
            var it = new Image { Width = 22, Height = 22, Opacity = 0 };
            Canvas.SetLeft(it, 13); Canvas.SetTop(it, 11 + i * 44);
            _papel.Children.Add(it);
            _iconesTema.Add(it);
        }
    }

    private static Ellipse Bolha(double d, double x, double y, Color c, double op)
    {
        // Gradiente radial no lugar de BlurEffect(80): mesmo visual de "bolha" desfocada, muito mais leve.
        var borda = Color.FromArgb(0, c.R, c.G, c.B);
        var pincel = new RadialGradientBrush { GradientStops = { new GradientStop(c, 0), new GradientStop(Color.FromArgb(0x99, c.R, c.G, c.B), 0.45), new GradientStop(borda, 1) } };
        pincel.Freeze();
        var e = new Ellipse { Width = d * 1.5, Height = d * 1.5, Fill = pincel, Opacity = op };
        x -= d * 0.25; y -= d * 0.25;
        Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
        return e;
    }

    /// <summary>Efeitos em modo "desempenho" (gravação do vídeo de apresentação, que desenha por software).</summary>
    public static bool ModoLeve { get; set; }

    private static DropShadowEffect SombraJanela() => new() { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = 0.5, Color = Colors.Black, RenderingBias = ModoLeve ? RenderingBias.Performance : RenderingBias.Quality };

    private static Rectangle Linha(double w, double h, Color c, double x, double y, double raio = 1.5)
    {
        var r = new Rectangle { Width = w, Height = h, RadiusX = raio, RadiusY = raio, Fill = new SolidColorBrush(c), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(x, y, 0, 0) };
        return r;
    }

    private Grid MontarJanelaClara()
    {
        const double w = 236, h = 168;
        var externo = new Grid { Width = w, Height = h, Effect = SombraJanela() };
        _clipTras.Background = new SolidColorBrush(Color.FromRgb(0xF6, 0xF7, 0xF9));
        // Barra de título
        _clipTras.Children.Add(new Rectangle { Height = 24, VerticalAlignment = VerticalAlignment.Top, Fill = Brushes.White });
        _clipTras.Children.Add(Linha(60, 4, Color.FromRgb(0x50, 0x55, 0x60), 12, 10));
        foreach (var (x, i) in new[] { (w - 54, 0), (w - 36, 1), (w - 18, 2) })
            _clipTras.Children.Add(Linha(7, 1.4, Color.FromRgb(0x60, 0x64, 0x70), x, 12));
        // Painel lateral
        _clipTras.Children.Add(new Rectangle { Width = 58, Margin = new Thickness(0, 24, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Fill = new SolidColorBrush(Color.FromRgb(0xEC, 0xEE, 0xF2)) });
        for (int i = 0; i < 5; i++)
            _clipTras.Children.Add(Linha(34 - (i % 2) * 8, 3, Color.FromRgb(0xA6, 0xAB, 0xB6), 10, 38 + i * 14));
        // Pastas
        for (int i = 0; i < 8; i++)
        {
            double x = 72 + (i % 4) * 40, y = 40 + (i / 4) * 52;
            _clipTras.Children.Add(Linha(26, 20, Color.FromRgb(0xFF, 0xC8, 0x3D), x, y, 3));
            _clipTras.Children.Add(Linha(26, 6, Color.FromRgb(0xF2, 0xA6, 0x00), x, y, 2));
            _clipTras.Children.Add(Linha(24, 3, Color.FromRgb(0xA0, 0xA5, 0xB0), x + 1, y + 26));
        }
        _bordaTras.BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0, 0, 0));
        _bordaTras.BorderThickness = new Thickness(1);
        _clipTras.Children.Add(_bordaTras);
        externo.Children.Add(_clipTras);
        return externo;
    }

    private Grid MontarJanelaEscura()
    {
        const double w = 300, h = 196;
        var externo = new Grid { Width = w, Height = h, Effect = SombraJanela() };
        _clipFrente.Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x27));
        _clipFrente.Children.Add(new Rectangle { Height = 26, VerticalAlignment = VerticalAlignment.Top, Fill = new SolidColorBrush(Color.FromRgb(0x16, 0x17, 0x1D)) });
        _clipFrente.Children.Add(Linha(70, 4, Color.FromRgb(0x9A, 0x9E, 0xAD), 12, 11));
        _clipFrente.Children.Add(Linha(7, 1.4, Color.FromRgb(0xC0, 0xC3, 0xCF), w - 58, 13));
        _clipFrente.Children.Add(new Rectangle { Width = 6, Height = 6, Stroke = new SolidColorBrush(Color.FromRgb(0xC0, 0xC3, 0xCF)), StrokeThickness = 1.2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(w - 39, 10, 0, 0) });
        var fechar = new Path { Data = Geometry.Parse("M0,0 L6,6 M6,0 L0,6"), Stroke = new SolidColorBrush(Color.FromRgb(0xC0, 0xC3, 0xCF)), StrokeThickness = 1.2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(w - 20, 10, 0, 0) };
        _clipFrente.Children.Add(fechar);
        // Barra de atividades e painel lateral
        _clipFrente.Children.Add(new Rectangle { Width = 26, Margin = new Thickness(0, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Fill = new SolidColorBrush(Color.FromRgb(0x18, 0x19, 0x20)) });
        for (int i = 0; i < 4; i++)
            _clipFrente.Children.Add(Linha(12, 12, Color.FromArgb((byte)(i == 0 ? 0xEE : 0x55), 0xB8, 0xBC, 0xCC), 7, 36 + i * 22, 3));
        var marcador = Linha(2, 14, Colors.White, 0, 35, 1);
        marcador.SetResourceReference(Shape.FillProperty, "Destaque");
        _clipFrente.Children.Add(marcador);
        _clipFrente.Children.Add(new Rectangle { Width = 70, Margin = new Thickness(26, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Fill = new SolidColorBrush(Color.FromRgb(0x1A, 0x1B, 0x22)) });
        for (int i = 0; i < 7; i++)
            _clipFrente.Children.Add(Linha(44 - (i % 3) * 9, 3, Color.FromRgb(0x6B, 0x70, 0x80), 36 + (i % 2) * 6, 38 + i * 13));
        // "Código"
        Color[] cores = [Color.FromRgb(0xC0, 0x84, 0xFC), Color.FromRgb(0x7D, 0xD3, 0xFC), Color.FromRgb(0xFD, 0xE6, 0x8A), Color.FromRgb(0x94, 0xA3, 0xB8), Color.FromRgb(0x86, 0xEF, 0xAC)];
        double[] larguras = [60, 120, 90, 40, 140, 70, 110, 50, 96, 130, 64];
        for (int i = 0; i < larguras.Length; i++)
        {
            double recuo = (i % 4 == 0) ? 0 : (i % 4 == 3 ? 24 : 12);
            _clipFrente.Children.Add(Linha(12, 3, Color.FromRgb(0x4B, 0x50, 0x60), 106, 38 + i * 13));
            _clipFrente.Children.Add(Linha(larguras[i] * 0.85, 3, cores[i % cores.Length], 126 + recuo, 38 + i * 13));
        }
        _bordaFrente.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
        _bordaFrente.BorderThickness = new Thickness(1);
        _clipFrente.Children.Add(_bordaFrente);
        externo.Children.Add(_clipFrente);
        return externo;
    }

    private void MontarConteudoBarra()
    {
        var branco = new SolidColorBrush(Color.FromArgb(0xF0, 255, 255, 255));
        // Botão iniciar (ícone genérico próprio, sem marcas).
        var iniciar = new Path { Data = Geometry.Parse("M1,5 L8,1.5 L15,5 L8,8.5 Z M1,8.5 L8,12 L15,8.5 M1,11.8 L8,15.3 L15,11.8"), Stroke = branco, StrokeThickness = 1.3, StrokeLineJoin = PenLineJoin.Round };
        Canvas.SetLeft(iniciar, 11); Canvas.SetTop(iniciar, 9);
        _barra.Children.Add(iniciar);

        // Caixa de pesquisa.
        var busca = new Border { Width = 118, Height = 24, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(0x2A, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)), BorderThickness = new Thickness(0.8) };
        var lupa = new Path { Data = Geometry.Parse("M4,0 A4,4 0 1 1 3.99,0 Z M7,7 L10,10"), Stroke = branco, StrokeThickness = 1.1, Margin = new Thickness(8, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var txt = new Rectangle { Width = 50, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(26, 0, 0, 0) };
        busca.Child = new Grid { Children = { lupa, txt } };
        Canvas.SetLeft(busca, 40); Canvas.SetTop(busca, 5);
        _barra.Children.Add(busca);

        // Programas abertos.
        (Color A, Color B, string Forma)[] apps =
        [
            (Color.FromRgb(0xFF, 0xC8, 0x3D), Color.FromRgb(0xF2, 0x9B, 0x00), "pasta"),
            (Color.FromRgb(0x3B, 0x82, 0xF6), Color.FromRgb(0x06, 0xB6, 0xD4), "circulo"),
            (Color.FromRgb(0x8B, 0x5C, 0xF6), Color.FromRgb(0x63, 0x66, 0xF1), "codigo"),
            (Color.FromRgb(0xF4, 0x3F, 0x5E), Color.FromRgb(0xFB, 0x92, 0x3C), "nota"),
            (Color.FromRgb(0x10, 0xB9, 0x81), Color.FromRgb(0x22, 0xD3, 0xEE), "balao"),
            (Color.FromRgb(0x47, 0x55, 0x69), Color.FromRgb(0x1E, 0x29, 0x3B), "terminal"),
        ];
        for (int i = 0; i < apps.Length; i++)
        {
            var (a, b, forma) = apps[i];
            var g = new Grid { Width = 18, Height = 18 };
            g.Children.Add(new Rectangle { RadiusX = 4.5, RadiusY = 4.5, Fill = new LinearGradientBrush(a, b, 45) });
            g.Children.Add(new Path
            {
                Data = Geometry.Parse(forma switch
                {
                    "pasta" => "M4,6 H8 L9,7 H14 V13 H4 Z",
                    "circulo" => "M9,4 A5,5 0 1 1 8.99,4 Z",
                    "codigo" => "M7,6 L4,9 L7,12 M11,6 L14,9 L11,12",
                    "nota" => "M7,13 A1.6,1.6 0 1 1 7,12.99 M8.6,13 V5 L13,4 V11",
                    "balao" => "M4,5 H14 V11 H8 L5.5,13.5 V11 H4 Z",
                    _ => "M5,6 L8,9 L5,12 M9,12 H13",
                }),
                Stroke = Brushes.White,
                StrokeThickness = 1.2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            });
            Canvas.SetLeft(g, i * Slot + 8); Canvas.SetTop(g, 8);
            _apps.Children.Add(g);
            if (i is 0 or 2)
            {
                var ind = new Rectangle { Width = i == 0 ? Slot - 6 : 14, Height = 2, RadiusX = 1, RadiusY = 1 };
                ind.SetResourceReference(Shape.FillProperty, "Destaque");
                Canvas.SetLeft(ind, i * Slot + (i == 0 ? 3 : 10)); Canvas.SetTop(ind, AlturaBarra - 2);
                _apps.Children.Add(ind);
            }
            if (i == 0)
            {
                var ativo = new Rectangle { Width = Slot - 2, Height = AlturaBarra, Fill = new SolidColorBrush(Color.FromArgb(0x1C, 255, 255, 255)) };
                Canvas.SetLeft(ativo, 1); Canvas.SetTop(ativo, 0);
                _apps.Children.Insert(0, ativo);
            }
        }
        _barra.Children.Add(_apps);

        // Bandeja e relógio.
        var bandeja = new StackPanel { Orientation = Orientation.Horizontal, Height = AlturaBarra };
        foreach (var geo in new[] { "M1,6 L4,3 L7,6", "M1,7 A6,6 0 0 1 11,7 M3.2,9 A3,3 0 0 1 8.8,9 M6,11 L6,11.2", "M1,4 H4 L7,1 V11 L4,8 H1 Z M9,4 A3,3 0 0 1 9,8" })
            bandeja.Children.Add(new Path { Data = Geometry.Parse(geo), Stroke = branco, StrokeThickness = 1.1, Width = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) });
        var relogio = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        relogio.Children.Add(new TextBlock { Text = "14:32", FontSize = 8.5, Foreground = branco, HorizontalAlignment = HorizontalAlignment.Center });
        relogio.Children.Add(new TextBlock { Text = "08/12/2026", FontSize = 8.5, Foreground = branco, HorizontalAlignment = HorizontalAlignment.Center });
        bandeja.Children.Add(relogio);
        _bandeja.Child = bandeja;
        _barra.Children.Add(_bandeja);
    }

    /// <summary>Pacotes incluídos e temas importados: mostra a imagem do ponteiro "Arrow" de verdade.</summary>
    private void MostrarPonteiroReal(string tema)
    {
        string? arquivo = null;
        try
        {
            if (Layerfold.Modules.Cursor.PacotesCursor.DoValor(tema) is { } p) Layerfold.Modules.Cursor.PacotesCursor.Arquivos(p).TryGetValue("Arrow", out arquivo);
            else if (Layerfold.Modules.Cursor.ImportadorCursores.Obter(tema) is { } t) Layerfold.Modules.Cursor.ImportadorCursores.CaminhosAbsolutos(t).TryGetValue("Arrow", out arquivo);
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException) { }
        var img = arquivo is null ? null : Layerfold.App.Servicos.ImagemCursor.Carregar(arquivo);
        if (img is { } i)
        {
            _cursorImagem.Source = i.Imagem;
            _cursorEscala.CenterX = 0; _cursorEscala.CenterY = 0;
            Canvas.SetLeft(_cursorImagem, 318 - i.PontaX * _cursorImagem.Width);
            Canvas.SetTop(_cursorImagem, 178 - i.PontaY * _cursorImagem.Height);
            _cursorImagem.Visibility = Visibility.Visible;
            _cursor.Visibility = Visibility.Collapsed;
        }
        else
        {
            _cursorImagem.Visibility = Visibility.Collapsed;
            _cursor.Visibility = Visibility.Visible;
        }
    }

    private void AplicarTemaCursor(string tema, bool animar, double alvo)
    {
        if (tema == _temaCursor) return;
        _temaCursor = tema;
        Brush preenchimento, contorno;
        Effect? efeito = null;
        switch (tema)
        {
            case "neon":
                preenchimento = new SolidColorBrush(Color.FromRgb(0x2B, 0xF5, 0xFF));
                contorno = new SolidColorBrush(Color.FromRgb(0x00, 0x2A, 0x33));
                efeito = new DropShadowEffect { Color = Color.FromRgb(0x2B, 0xF5, 0xFF), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9 };
                break;
            case "oceano":
                preenchimento = new LinearGradientBrush(Color.FromRgb(0x4F, 0xAC, 0xFE), Color.FromRgb(0x00, 0xF2, 0xFE), 60);
                contorno = new SolidColorBrush(Color.FromRgb(0x02, 0x22, 0x40));
                break;
            case "grafite":
                preenchimento = new SolidColorBrush(Color.FromRgb(0x26, 0x27, 0x2C));
                contorno = Brushes.White;
                break;
            case "por-do-sol":
                preenchimento = new LinearGradientBrush(Color.FromRgb(0xFF, 0x9A, 0x44), Color.FromRgb(0xFC, 0x60, 0x76), 60);
                contorno = new SolidColorBrush(Color.FromRgb(0x40, 0x10, 0x18));
                break;
            default:
                preenchimento = Brushes.White;
                contorno = Brushes.Black;
                break;
        }
        _cursor.Fill = preenchimento;
        _cursor.Stroke = contorno;
        MostrarPonteiroReal(tema);
        _cursor.Effect = efeito ?? new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = 0.4, Color = Colors.Black };
        if (animar)
        {
            // Pequeno "pulo" para chamar atenção à troca.

            BeginAnimation(CursorProp, new DoubleAnimation(alvo * 1.35, alvo, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 } });
        }
    }
}

/// <summary>Textura de ruído usada para imitar o acrílico (na pré-visualização e na janela).</summary>
public static class Ruido
{
    public static readonly ImageBrush Pincel = Criar();

    private static ImageBrush Criar()
    {
        const int t = 128;
        var bmp = new WriteableBitmap(t, t, 96, 96, PixelFormats.Pbgra32, null);
        var px = new byte[t * t * 4];
        var rnd = new Random(7);
        for (int i = 0; i < t * t; i++)
        {
            byte a = (byte)rnd.Next(0, 34);
            byte v = (byte)(rnd.Next(2) == 0 ? 0 : a); // pré-multiplicado: branco ou preto
            px[i * 4] = v; px[i * 4 + 1] = v; px[i * 4 + 2] = v; px[i * 4 + 3] = a;
        }
        bmp.WritePixels(new Int32Rect(0, 0, t, t), px, t * 4, 0);
        bmp.Freeze();
        var b = new ImageBrush(bmp) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, t, t), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        b.Freeze();
        return b;
    }
}

/// <summary>
/// Foto da pré-visualização (para chips e cartões de perfil): a <see cref="PreviewDesktop"/> completa custa
/// caro para montar, e vários cartões ao mesmo tempo deixavam a abertura lenta. Aqui ela é desenhada uma vez,
/// quando a interface está ociosa (depois de a janela aparecer), e a mesma imagem serve a todos os cartões
/// com o mesmo estado.
/// </summary>
public sealed class PreviewFoto : Image
{
    private static readonly Dictionary<PreviewEstado, ImageSource> Cache = new();

    public static readonly DependencyProperty EstadoProperty = DependencyProperty.Register(
        nameof(Estado), typeof(PreviewEstado), typeof(PreviewFoto),
        new PropertyMetadata(null, (d, _) => ((PreviewFoto)d).Pedir()));

    public PreviewEstado? Estado { get => (PreviewEstado?)GetValue(EstadoProperty); set => SetValue(EstadoProperty, value); }

    public PreviewFoto()
    {
        Stretch = Stretch.UniformToFill;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    private void Pedir()
    {
        if (Estado is not { } e) { Source = null; return; }
        if (Cache.TryGetValue(e, out var pronta)) { Source = pronta; return; }
        Source = null;
        Dispatcher.BeginInvoke(() =>
        {
            if (!Equals(Estado, e)) return; // mudou enquanto esperava
            Source = Desenhar(e);
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Desenha (ou reaproveita) a foto de um estado.</summary>
    public static ImageSource Desenhar(PreviewEstado e)
    {
        if (Cache.TryGetValue(e, out var img)) return img;
        const double w = 640, h = 360, escala = 1.25;
        var p = new PreviewDesktop { Animar = false, Estado = e, Width = w, Height = h };
        p.Measure(new Size(w, h));
        p.Arrange(new Rect(0, 0, w, h));
        p.UpdateLayout();
        var rtb = new RenderTargetBitmap((int)(w * escala), (int)(h * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        rtb.Render(p);
        rtb.Freeze();
        return Cache[e] = rtb;
    }
}
