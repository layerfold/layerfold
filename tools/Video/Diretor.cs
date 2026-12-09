using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Layerfold.App;
using Layerfold.App.Controles;
using Layerfold.App.Servicos;
using Layerfold.App.ViewModels;
using Layerfold.Core;
using Layerfold.Core.Config;
using Layerfold.Core.Modulos;
using Layerfold.Core.Perfis;
using Layerfold.Modules;

namespace Layerfold.Video;

/// <summary>
/// Grava o vídeo de apresentação: roda o painel numa pasta de dados temporária, executa um roteiro
/// (navegar, ligar módulos, mexer em controles — NUNCA aplica nada no sistema) e desenha cada quadro
/// internamente (fundo próprio + janela + cursor animado + legendas). Nada da tela do usuário é capturado.
/// </summary>
public static class Diretor
{
    private const int W = 1920, H = 1080, Fps = 30;
    private const double Escala = 1.3;          // janela 1140×740 → 1482×962
    private static readonly Point Origem = new((W - 1140 * Escala) / 2, 30);

    private static MainWindow _janela = null!;
    private static PrincipalViewModel _vm = null!;
    private static CodificadorMp4 _cod = null!;
    private static readonly Stopwatch Relogio = new();
    private static long _ultimoQuadro = -1;
    private static int _quadros;
    private static bool _gravando;
    private static ImageSource _fundo = null!, _sombra = null!, _logo = null!;

    // cursor
    private static Point _cursor = new(900, 520), _de, _para;
    private static double _movIni, _movDur;
    private static double _clique = -10;

    // legenda e cartões
    private static string _legenda = "";
    private static double _legendaIni;
    private static (string Titulo, string Sub)? _cartao;
    private static double _cartaoIni;
    private static readonly List<(double Ini, double Fim, string Texto)> Legendas = [];

    private static double Agora => Relogio.Elapsed.TotalSeconds;

    public static int Rodar(string[] args)
    {
        var saida = Path.GetFullPath(args.Length > 0 ? args[0] : "layerfold-tutorial.mp4");
        int iq = Array.IndexOf(args, "--quadros");
        if (iq >= 0 && iq + 1 < args.Length) { PastaQuadros = args[iq + 1]; Directory.CreateDirectory(PastaQuadros); }
        Directory.CreateDirectory(Path.GetDirectoryName(saida)!);
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-video-" + Environment.ProcessId);

        var app = new Layerfold.App.App();
        app.InitializeComponent();
        Loc.Aplicar("pt-BR");
        ServicoTema.Aplicar(TemaApp.Escuro, "#4CC2FF");
        // Lista fixa de "instalados" (não mostra os programas reais do PC no vídeo).
        CatalogoApps.Demonstracao = () => [new("Google Chrome", null), new("Discord", null), new("Steam", null), new("Spotify", null), new("Microsoft Visual Studio Code", null), new("OBS Studio", null)];

        PreviewDesktop.ModoLeve = true; // efeitos mais leves: o vídeo é desenhado por software
        var config = new ConfigApp { Fundo = FundoJanela.Solido };
        var gerenciador = new GerenciadorModulos(CatalogoModulos.Criar(), Path.Combine(Caminhos.Raiz, "estado.json"));
        var configVm = new ConfiguracoesViewModel(config);
        _vm = new PrincipalViewModel(gerenciador, new RepositorioPerfis(Caminhos.Perfis), configVm);
        configVm.Principal = _vm;

        // Janela fora de todas as telas: o usuário não a vê; o desenho é feito internamente.
        // A janela fica dentro da tela (o DWM só desenha janelas visíveis), mas com opacidade 1/255 e transparente
        // ao clique: o usuário praticamente não a vê, e o PrintWindow copia só o conteúdo dela pela GPU.
        _janela = new MainWindow(_vm, config) { ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = 60, Top = 60 };
        _janela.SourceInitialized += (_, _) => Invisivel(new System.Windows.Interop.WindowInteropHelper(_janela).Handle);
        _janela.Show();

        _fundo = CriarFundo();
        _sombra = CriarSombra();
        _logo = Logo.Renderizar(220);

        int ib = Array.IndexOf(args, "--bitrate"); // em Mbps (padrão 12)
        int mbps = ib >= 0 && ib + 1 < args.Length && int.TryParse(args[ib + 1], out var v) ? v : 12;
        _cod = new CodificadorMp4(saida, W, H, Fps, mbps * 1_000_000);
        CompositionTarget.Rendering += AoRenderizar;
        int codigo = 0;
        Dispatcher.CurrentDispatcher.InvokeAsync(async () =>
        {
            try
            {
                await Task.Delay(1500); // a interface termina de carregar (ícones, prévia)
                if (args.Contains("--medir")) { Medir(); return; }
                Relogio.Start();
                _gravando = true;
                await Roteiro();
                _gravando = false;
                _cod.Finalizar();
                EscreverSrt(Path.ChangeExtension(saida, ".pt-BR.srt"));
                EscreverSrt(Path.ChangeExtension(saida, ".en.srt"), Ingles);
                Console.WriteLine($"ok: {_quadros} quadros, {Agora:N1} s");
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); codigo = 1; }
            finally
            {
                CompositionTarget.Rendering -= AoRenderizar;
                _cod.Dispose();
                _janela.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        Dispatcher.Run();
        try { Directory.Delete(Caminhos.Raiz, true); } catch { }
        return codigo;
    }

    // ================================================================ roteiro

    private static async Task Roteiro()
    {
        var f = Flutuante("Layerfold", "Personalize o Windows 10 do seu jeito: simples, bonito e reversível");
        await f; await Esperar(4.2); Fechar();
        await Esperar(0.6);

        // ---- Início
        await Falar("Esta é a tela inicial: o estado atual do sistema e uma pré-visualização ao vivo.", 4.5);
        await Falar("Escolha um perfil pronto e veja como fica. Nada muda no sistema até você aplicar.", 0.5);
        await Clicar(Perfil("embutido-moderno")); await Esperar(3.2);
        await Clicar(Perfil("embutido-noturno")); await Esperar(3.2);
        await Clicar(Perfil("embutido-original")); await Esperar(1.5);

        // ---- Módulos
        await Navegar("Módulos");
        await Falar("Em Módulos você liga e ajusta cada personalização, com a prévia acompanhando tudo.", 3.2);
        await Falar("Cantos arredondados nas janelas, com suavização de verdade.", 0.3);
        await LigarModulo(IdsModulo.Cantos);
        await ArrastarSlider(IdsModulo.Cantos, "raio", 14, 1.6); await Esperar(1.4);

        await Falar("Barra flutuante: inteira ou dividida em pílulas, como no Windows 11.", 0.3);
        await LigarModulo(IdsModulo.BarraFlutuante);
        await Escolher(IdsModulo.BarraFlutuante, "estilo", "dividida"); await Esperar(2.4);

        await Falar("Barra transparente com desfoque ou acrílico, e ícones no centro.", 0.3);
        await LigarModulo(IdsModulo.BarraTransparente);
        await Escolher(IdsModulo.BarraTransparente, "efeito", "desfoque"); await Esperar(1.2);
        await LigarModulo(IdsModulo.IconesCentralizados); await Esperar(2.2);

        await Falar("Itens da barra: relógio com segundos, ícones do sistema, pesquisa e notificações.", 0.3);
        await LigarModulo(IdsModulo.ItensBarra); await Esperar(3);

        await Falar("Temas de cursor prontos, ou importe os que você baixar da internet.", 0.3);
        await LigarModulo(IdsModulo.Cursor);
        await Escolher(IdsModulo.Cursor, "tema", "oceano"); await Esperar(1.3);
        await Escolher(IdsModulo.Cursor, "tema", "por-do-sol"); await Esperar(1.3);
        await Apontar(Achar<Button>(b => b.Content is string s && s == Loc.T("Cursor.Importar"))); await Esperar(1.6);

        await Falar("Cores do sistema: modo escuro, transparência e cor de destaque do Windows.", 0.3);
        await LigarModulo(IdsModulo.Cores); await Esperar(3);

        await Falar("Gostou? Clique em Aplicar. “Reverter tudo” ou Ctrl+Shift+R voltam ao visual original na hora.", 0.3);
        await Apontar(Achar<Button>(b => b.ToolTip as string == "Ctrl+Enter")); await Esperar(2.6);
        await Apontar(Achar<Button>(b => b.Content is string s && s == Loc.T("Acao.ReverterTudo") || b.ToolTip as string == Loc.T("Acao.ReverterTudo.Dica"))); await Esperar(2.2);
        await Clicar(Achar<Button>(b => b.Content is string s && s == Loc.T("Acao.Descartar"))); await Esperar(1.2);

        // ---- Perfis
        await Navegar("Perfis");
        await Falar("Perfis: aplique, crie, duplique, importe e exporte suas combinações.", 4.2);

        // ---- Apps
        await Navegar("Apps");
        await Falar("Formatou o PC? Na aba Apps estão os downloads oficiais, e o que já está instalado aparece marcado.", 3.6);
        await Digitar(Achar<TextBox>(t => t.Text == "" && t.DataContext is AppsViewModel), "disc"); await Esperar(2);
        _vm.Apps.Busca = ""; await Esperar(0.6);
        await Clicar(Achar<Button>(b => b.DataContext is FiltroApps fa && fa.Valor == "faltando")); await Esperar(2.4);
        await Clicar(Achar<Button>(b => b.DataContext is FiltroApps fa && fa.Valor == "todos")); await Esperar(0.8);

        // ---- Configurações
        await Navegar("Configurações");
        await Falar("Escolha a cor de destaque do painel, o tema e se ele inicia com o Windows.", 0.3);
        await Clicar(Achar<Button>(b => b.DataContext?.GetType().Name == "AmostraCor" && Equals(b.DataContext?.GetType().GetProperty("Hex")?.GetValue(b.DataContext), "#C084FC")) ?? Achar<Button>(b => b.DataContext?.GetType().Name == "AmostraCor", 2));
        await Esperar(2.4);
        await Clicar(Achar<Button>(b => b.DataContext?.GetType().Name == "AmostraCor", 0)); await Esperar(1.6);
        await Falar("Atalhos globais funcionam até com o Layerfold na bandeja.", 3);

        // ---- Sobre
        await Navegar("Sobre");
        await Falar("Projeto independente e de código aberto (licença MIT), com crédito aos projetos que inspiraram.", 3.8);
        _legenda = "";

        await Flutuante("Layerfold", "Gratuito e de código aberto · baixe no GitHub");
        await Esperar(4.5);
    }

    // ================================================================ ações

    private static Task Esperar(double s) => Task.Delay(TimeSpan.FromSeconds(s));

    private static async Task Falar(string texto, double depois)
    {
        if (Legendas.Count > 0 && Legendas[^1].Fim < 0) Legendas[^1] = (Legendas[^1].Ini, Agora, Legendas[^1].Texto);
        _legenda = texto; _legendaIni = Agora;
        Legendas.Add((Agora, -1, texto));
        await Esperar(depois);
    }

    private static Task Flutuante(string titulo, string sub)
    {
        _cartao = (titulo, sub); _cartaoIni = Agora;
        return Task.CompletedTask;
    }

    private static void Fechar() => _cartao = null;

    private static async Task Navegar(string nome)
    {
        var rb = Achar<RadioButton>(r => r.Content as string == nome);
        await Apontar(rb);
        Click();
        rb!.IsChecked = true;
        await Esperar(0.7);
    }

    private static PerfilViewModel? PerfilVm(string id) => _vm.Perfis.FirstOrDefault(p => p.Perfil.Id == id);
    private static Button? Perfil(string id) => Achar<Button>(b => b.DataContext is PerfilViewModel p && p.Perfil.Id == id && b.Command is not null);

    private static async Task Clicar(FrameworkElement? el)
    {
        if (el is null) return;
        await RolarAte(el);
        await Apontar(el);
        Click();
        if (el is ButtonBase b && UIElementAutomationPeer.CreatePeerForElement(b)?.GetPattern(PatternInterface.Invoke) is IInvokeProvider inv) inv.Invoke();
        await Esperar(0.25);
    }

    private static ModuloViewModel Modulo(string id) => _vm.Modulos.First(m => m.Id == id);

    private static async Task LigarModulo(string id)
    {
        var chk = Achar<CheckBox>(c => c.DataContext is ModuloViewModel m && m.Id == id);
        await RolarAte(chk);
        await Apontar(chk);
        Click();
        Modulo(id).Ativo = true;
        await Esperar(0.6);
    }

    private static async Task ArrastarSlider(string modulo, string chave, double alvo, double segundos)
    {
        var item = Modulo(modulo).Itens.OfType<SliderViewModel>().First(i => i.Chave == chave);
        var sl = Achar<Slider>(s => ReferenceEquals(s.DataContext, item));
        await RolarAte(sl);
        await Apontar(sl);
        double ini = item.Valor, t0 = Agora;
        while (Agora - t0 < segundos)
        {
            double t = (Agora - t0) / segundos, e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
            item.Valor = Math.Round(ini + (alvo - ini) * e);
            if (sl is not null) _cursor = PontoDoPolegar(sl);
            await Esperar(0.03);
        }
        item.Valor = alvo;
    }

    private static Point PontoDoPolegar(Slider s)
    {
        var thumb = Achar<Thumb>(t => true, raiz: s);
        return thumb is null ? Centro(s) : Centro(thumb);
    }

    private static async Task Escolher(string modulo, string chave, string valor)
    {
        var item = Modulo(modulo).Itens.OfType<SelecaoViewModel>().First(i => i.Chave == chave);
        var cb = Achar<ComboBox>(c => ReferenceEquals(c.DataContext, item));
        await RolarAte(cb);
        await Apontar(cb);
        Click();
        item.Selecionada = item.Opcoes.First(o => o.Valor == valor);
        await Esperar(0.3);
    }

    private static async Task Digitar(TextBox? caixa, string texto)
    {
        if (caixa is null) return;
        await Apontar(caixa);
        Click();
        foreach (var c in texto) { caixa.Text += c; await Esperar(0.16); }
    }

    private static async Task Apontar(FrameworkElement? el, double dur = 0.75)
    {
        if (el is null) return;
        await RolarAte(el);
        var alvo = Centro(el);
        _de = _cursor; _para = alvo; _movIni = Agora; _movDur = dur;
        await Esperar(dur + 0.08);
        _cursor = alvo;
    }

    private static void Click() => _clique = Agora;

    /// <summary>Rola a página (com animação) para o elemento ficar visível.</summary>
    private static async Task RolarAte(FrameworkElement? el)
    {
        if (el is null) return;
        var sv = Ancestral<ScrollViewer>(el);
        if (sv is null) return;
        var pos = el.TransformToAncestor(sv).Transform(new Point(0, 0)).Y;
        double alvo = Math.Clamp(sv.VerticalOffset + pos - sv.ViewportHeight * 0.32, 0, sv.ScrollableHeight);
        double ini = sv.VerticalOffset, t0 = Agora, dur = 0.7;
        if (Math.Abs(alvo - ini) < 4) return;
        while (Agora - t0 < dur)
        {
            double t = (Agora - t0) / dur, e = 1 - Math.Pow(1 - t, 3);
            sv.ScrollToVerticalOffset(ini + (alvo - ini) * e);
            await Esperar(0.016);
        }
        sv.ScrollToVerticalOffset(alvo);
        await Esperar(0.15);
    }

    // ================================================================ árvore visual

    private static FrameworkElement Raiz => (FrameworkElement)_janela.Content;

    private static T? Achar<T>(Func<T, bool> criterio, int indice = 0, DependencyObject? raiz = null) where T : FrameworkElement
    {
        int n = 0;
        foreach (var e in Descendentes(raiz ?? Raiz))
            if (e is T t && t.IsVisible && criterio(t) && n++ == indice) return t;
        return null;
    }

    private static IEnumerable<DependencyObject> Descendentes(DependencyObject d)
    {
        int c = VisualTreeHelper.GetChildrenCount(d);
        for (int i = 0; i < c; i++)
        {
            var f = VisualTreeHelper.GetChild(d, i);
            yield return f;
            foreach (var x in Descendentes(f)) yield return x;
        }
    }

    private static T? Ancestral<T>(DependencyObject d) where T : DependencyObject
    {
        for (var p = VisualTreeHelper.GetParent(d); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is T t) return t;
        return null;
    }

    private static Point Centro(FrameworkElement el)
    {
        var p = el.TransformToAncestor(Raiz).Transform(new Point(el.ActualWidth / 2, el.ActualHeight / 2));
        return new Point(Origem.X + p.X * Escala, Origem.Y + p.Y * Escala);
    }

    // ================================================================ desenho dos quadros

    /// <summary>Se definido, salva um PNG do quadro a cada 5 s (para revisar o vídeo).</summary>
    private static string? PastaQuadros;

    private static void SalvarPng(byte[] px, string arq)
    {
        var bs = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, px, W * 4);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bs));
        using var fs = File.Create(arq); enc.Save(fs);
    }

    private static void AoRenderizar(object? s, EventArgs e)
    {
        if (!_gravando) return;
        long agora = Relogio.ElapsedTicks * 10_000_000L / Stopwatch.Frequency; // 100 ns
        if (_ultimoQuadro >= 0 && agora - _ultimoQuadro < 10_000_000L / Fps) return;
        var px = DesenharQuadro();
        _cod.Quadro(px, agora, 10_000_000L / Fps);
        if (PastaQuadros is not null && agora / 50_000_000L != _ultimoQuadro / 50_000_000L) SalvarPng(px, Path.Combine(PastaQuadros, $"q{agora / 10_000_000L:000}.png"));
        _ultimoQuadro = agora;
        _quadros++;
    }

    // ---- Montagem rápida: a janela é desenhada em 1x pelo WPF; fundo, sombra e camadas são misturados em código.

    private static byte[]? _base;
    private static readonly byte[] _quadro = new byte[W * H * 4];
    private static byte[] _janelaPx = new byte[1140 * 740 * 4];
    private static uint _corSolida;
    private static (byte[] Px, int W, int H)? _cursorImg;
    private static string? _legendaCache;
    private static (byte[] Px, int W, int H) _legendaImg;
    private static (string, string)? _cartaoCacheChave;
    private static byte[]? _cartaoImg;

    private static byte[] DesenharQuadro()
    {
        _base ??= CriarBase();
        Buffer.BlockCopy(_base, 0, _quadro, 0, _quadro.Length);

        int jw = (int)Raiz.ActualWidth, jh = (int)Raiz.ActualHeight;
        if (_janelaPx.Length != jw * jh * 4) _janelaPx = new byte[jw * jh * 4];
        var rtb = new RenderTargetBitmap(jw, jh, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(Raiz);
        rtb.CopyPixels(_janelaPx, jw * 4, 0);
        AmpliarJanela(jw, jh);

        DesenharCursor();
        DesenharLegenda();
        DesenharCartao();
        return _quadro;
    }

    /// <summary>Amplia a janela (bilinear) para a posição final, sobre o fundo sólido, com cantos arredondados.</summary>
    private static void AmpliarJanela(int jw, int jh)
    {
        int ox = (int)Origem.X, oy = (int)Origem.Y;
        int ow = (int)(jw * Escala), oh = (int)(jh * Escala);
        double raio = 10 * Escala;
        byte sb = (byte)_corSolida, sg = (byte)(_corSolida >> 8), sr = (byte)(_corSolida >> 16);
        var src = _janelaPx; var dst = _quadro;
        Parallel.For(0, oh, y =>
        {
            double fy = Math.Min(jh - 1.001, y / Escala);
            int y0 = (int)fy; double ty = fy - y0;
            for (int x = 0; x < ow; x++)
            {
                // cobertura dos cantos arredondados
                double cx = x < raio ? raio - x - 0.5 : x > ow - raio ? x - (ow - raio) + 0.5 : 0;
                double cy = y < raio ? raio - y - 0.5 : y > oh - raio ? y - (oh - raio) + 0.5 : 0;
                double m = 1;
                if (cx > 0 && cy > 0) m = Math.Clamp(raio + 0.5 - Math.Sqrt(cx * cx + cy * cy), 0, 1);
                if (m <= 0) continue;
                double fx = Math.Min(jw - 1.001, x / Escala);
                int x0 = (int)fx; double tx = fx - x0;
                int i00 = (y0 * jw + x0) * 4, i10 = i00 + 4, i01 = i00 + jw * 4, i11 = i01 + 4;
                int d = ((oy + y) * W + ox + x) * 4;
                double a = Bil(src, i00 + 3, i10 + 3, i01 + 3, i11 + 3, tx, ty) / 255.0;
                for (int c = 0; c < 3; c++)
                {
                    double v = Bil(src, i00 + c, i10 + c, i01 + c, i11 + c, tx, ty);
                    double solido = c == 0 ? sb : c == 1 ? sg : sr;
                    v += solido * (1 - a); // conteúdo pré-multiplicado sobre o fundo sólido da janela
                    dst[d + c] = (byte)Math.Clamp(dst[d + c] * (1 - m) + v * m, 0, 255);
                }
                dst[d + 3] = 255;
            }
        });
    }

    private static double Bil(byte[] p, int a, int b, int c, int d, double tx, double ty) =>
        (p[a] * (1 - tx) + p[b] * tx) * (1 - ty) + (p[c] * (1 - tx) + p[d] * tx) * ty;

    /// <summary>Mistura uma imagem BGRA pré-multiplicada no quadro, na posição (x, y), com opacidade.</summary>
    private static void Misturar(byte[] src, int sw, int sh, int x, int y, double op)
    {
        if (op <= 0) return;
        var dst = _quadro;
        Parallel.For(Math.Max(0, -y), Math.Min(sh, H - y), j =>
        {
            for (int i = Math.Max(0, -x); i < Math.Min(sw, W - x); i++)
            {
                int s = (j * sw + i) * 4;
                double a = src[s + 3] * op / 255.0;
                if (a <= 0) continue;
                int d = ((y + j) * W + x + i) * 4;
                for (int c = 0; c < 3; c++) dst[d + c] = (byte)Math.Clamp(src[s + c] * op + dst[d + c] * (1 - a), 0, 255);
            }
        });
    }

    private static (byte[] Px, int W, int H) Rasterizar(Visual v, int w, int h)
    {
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(v);
        var px = new byte[w * h * 4];
        rtb.CopyPixels(px, w * 4, 0);
        return (px, w, h);
    }

    private static byte[] CriarBase()
    {
        var c = ((SolidColorBrush)Application.Current.FindResource("FundoSolido")).Color;
        _corSolida = (uint)(c.R << 16 | c.G << 8 | c.B);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawImage(_fundo, new Rect(0, 0, W, H));
            var janela = new Rect(Origem.X, Origem.Y, 1140 * Escala, 740 * Escala);
            dc.DrawImage(_sombra, new Rect(janela.X - 60, janela.Y - 40, janela.Width + 120, janela.Height + 120));
        }
        return Rasterizar(dv, W, H).Px;
    }

    private static readonly Geometry Seta = Geometry.Parse("M0,0 L0,23 L5.6,17.6 L9.5,26.4 L13.2,24.8 L9.4,16.3 L16.8,16.3 Z");

    private static void DesenharCursor()
    {
        if (_cartao is not null) return;
        var p = _cursor;
        if (Agora - _movIni < _movDur)
        {
            double t = (Agora - _movIni) / _movDur, e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            p = new Point(_de.X + (_para.X - _de.X) * e, _de.Y + (_para.Y - _de.Y) * e);
        }
        double dc0 = Agora - _clique;
        if (dc0 is >= 0 and < 0.5)
        {
            double r = 10 + 34 * dc0 / 0.5;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(200 * (1 - dc0 / 0.5)), 0x4C, 0xC2, 0xFF)), 3), new Point(50, 50), r, r);
            var (px, w, h) = Rasterizar(dv, 100, 100);
            Misturar(px, w, h, (int)p.X - 50, (int)p.Y - 50, 1);
        }
        if (_cursorImg is null)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(3, 3));
                dc.PushTransform(new ScaleTransform(1.15, 1.15));
                dc.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.4) { LineJoin = PenLineJoin.Round }, Seta);
                dc.Pop(); dc.Pop();
            }
            _cursorImg = Rasterizar(dv, 32, 40);
        }
        var ci = _cursorImg.Value;
        Misturar(ci.Px, ci.W, ci.H, (int)p.X - 3, (int)p.Y - 3, 1);
    }

    private static void DesenharLegenda()
    {
        if (string.IsNullOrEmpty(_legenda) || _cartao is not null) return;
        if (_legendaCache != _legenda)
        {
            var ft = Texto(_legenda, 30, FontWeights.SemiBold, Brushes.White, 1500);
            int w = (int)(ft.Width + 66), h = (int)(ft.Height + 32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xE8, 0x10, 0x12, 0x1A)), new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0x4C, 0xC2, 0xFF)), 1.5),
                    new Rect(1, 1, w - 2, h - 2), (h - 2) / 2.0, (h - 2) / 2.0);
                dc.DrawText(ft, new Point(33, 16));
            }
            _legendaImg = Rasterizar(dv, w, h);
            _legendaCache = _legenda;
        }
        double a = Math.Min(1, (Agora - _legendaIni) / 0.25);
        var (px, lw, lh) = _legendaImg;
        Misturar(px, lw, lh, (W - lw) / 2, H - lh - 18 + (int)((1 - a) * 12), a);
    }

    private static void DesenharCartao()
    {
        if (_cartao is not { } c) return;
        if (_cartaoCacheChave != c || _cartaoImg is null)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x0B, 0x0C, 0x12)), null, new Rect(0, 0, W, H));
                dc.DrawImage(_logo, new Rect((W - 220) / 2.0, 240, 220, 220));
                var t = Texto(c.Titulo, 96, FontWeights.Bold, Brushes.White, 1600);
                dc.DrawText(t, new Point((W - t.Width) / 2, 490));
                var s2 = Texto(c.Sub, 34, FontWeights.Normal, new SolidColorBrush(Color.FromRgb(0xB8, 0xBF, 0xD4)), 1500);
                dc.DrawText(s2, new Point((W - s2.Width) / 2, 630));
            }
            _cartaoImg = Rasterizar(dv, W, H).Px;
            _cartaoCacheChave = c;
        }
        Misturar(_cartaoImg, W, H, 0, 0, Math.Min(1, (Agora - _cartaoIni) / 0.6));
    }

    private static FormattedText Texto(string s, double tam, FontWeight peso, Brush cor, double max)
    {
        var ft = new FormattedText(s, System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, peso, FontStretches.Normal), tam, cor, 1.0) { MaxTextWidth = max };
        return ft;
    }

    private static ImageSource CriarFundo()
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x0B, 0x0D, 0x18), Color.FromRgb(0x16, 0x10, 0x2A), 35), null, new Rect(0, 0, W, H));
            void Bolha(double x, double y, double r, Color c) =>
                dc.DrawEllipse(new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(x, y), r, r);
            Bolha(260, 180, 620, Color.FromArgb(0x70, 0x4C, 0x6C, 0xFF));
            Bolha(1700, 260, 560, Color.FromArgb(0x60, 0x2E, 0xC8, 0xF0));
            Bolha(1500, 1000, 640, Color.FromArgb(0x55, 0xE0, 0x4F, 0x9A));
            Bolha(300, 1000, 480, Color.FromArgb(0x40, 0x3D, 0xDC, 0x97));
        }
        var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv); rtb.Freeze();
        return rtb;
    }

    private static ImageSource CriarSombra()
    {
        int w = (int)(1140 * Escala + 120), h = (int)(740 * Escala + 120);
        var r = new System.Windows.Shapes.Rectangle { Width = w - 120, Height = h - 120, RadiusX = 14, RadiusY = 14, Fill = Brushes.Black, Effect = new BlurEffect { Radius = 50 }, Opacity = 0.6 };
        var g = new Grid { Width = w, Height = h };
        r.Margin = new Thickness(60, 70, 60, 50);
        g.Children.Add(r);
        g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h));
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(g); rtb.Freeze();
        return rtb;
    }

    private static void Medir()
    {
        foreach (var pg in Enum.GetValues<Pagina>())
        {
            _vm.PaginaAtual = pg;
            _janela.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            var s0 = Stopwatch.StartNew();
            DesenharQuadro(); s0.Restart();
            for (int i = 0; i < 3; i++) DesenharQuadro();
            Console.WriteLine($"pagina {pg}: quadro {s0.ElapsedMilliseconds / 3} ms");
        }
        _vm.PaginaAtual = Pagina.Inicio;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) DesenharQuadro();
        Console.WriteLine($"quadro completo 1080p: {sw.ElapsedMilliseconds / 5} ms");
        sw.Restart();
        for (int i = 0; i < 5; i++) { var r = new RenderTargetBitmap(1140, 740, 96, 96, PixelFormats.Pbgra32); r.Render(Raiz); }
        Console.WriteLine($"só a janela 1x: {sw.ElapsedMilliseconds / 5} ms");
        sw.Restart();
        for (int i = 0; i < 5; i++) { var r = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); var dv = new DrawingVisual(); using (var dc = dv.RenderOpen()) dc.DrawImage(_fundo, new Rect(0, 0, W, H)); r.Render(dv); var px = new byte[W * H * 4]; r.CopyPixels(px, W * 4, 0); }
        Console.WriteLine($"só fundo 1080p + cópia: {sw.ElapsedMilliseconds / 5} ms");
        sw.Restart();
        var b = new byte[W * H * 4];
        for (int i = 0; i < 5; i++) _cod.Quadro(b, i * 333333L, 333333L);
        Console.WriteLine($"codificar: {sw.ElapsedMilliseconds / 5} ms");
        var hwnd = new System.Windows.Interop.WindowInteropHelper(_janela).Handle;
        int jw = (int)_janela.ActualWidth, jh = (int)_janela.ActualHeight;
        sw.Restart();
        byte[]? c = null;
        for (int i = 0; i < 10; i++) c = CopiaJanela.Copiar(hwnd, jw, jh);
        Console.WriteLine($"PrintWindow {jw}x{jh}: {sw.ElapsedMilliseconds / 10} ms, ok={c is not null}");
        if (c is not null)
        {
            var bs = BitmapSource.Create(jw, jh, 96, 96, PixelFormats.Bgra32, null, c, jw * 4);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bs));
            using var fs = File.Create(Path.Combine(Path.GetTempPath(), "printwindow-teste.png")); enc.Save(fs);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr h, uint cor, byte alfa, uint f);

    private static void Invisivel(IntPtr h)
    {
        long ex = GetWindowLongPtr(h, -20).ToInt64() | 0x80000 /*LAYERED*/ | 0x20 /*TRANSPARENT*/ | 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/;
        SetWindowLongPtr(h, -20, new IntPtr(ex));
        SetLayeredWindowAttributes(h, 0, 1, 2 /*LWA_ALPHA*/);
    }

    // ================================================================ legendas .srt

    /// <summary>Legendas em inglês para o YouTube (mesmas falas do roteiro).</summary>
    private static readonly Dictionary<string, string> Ingles = new()
    {
        ["Esta é a tela inicial: o estado atual do sistema e uma pré-visualização ao vivo."] = "This is the home screen: the current state of your system and a live preview.",
        ["Escolha um perfil pronto e veja como fica. Nada muda no sistema até você aplicar."] = "Pick a ready-made profile and see how it looks. Nothing changes on your system until you apply.",
        ["Em Módulos você liga e ajusta cada personalização, com a prévia acompanhando tudo."] = "In Modules you turn on and tweak each customization, with the preview following along.",
        ["Cantos arredondados nas janelas, com suavização de verdade."] = "Rounded window corners, with real anti-aliasing.",
        ["Barra flutuante: inteira ou dividida em pílulas, como no Windows 11."] = "Floating taskbar: whole or split into pills, like Windows 11.",
        ["Barra transparente com desfoque ou acrílico, e ícones no centro."] = "Transparent taskbar with blur or acrylic, and centered icons.",
        ["Itens da barra: relógio com segundos, ícones do sistema, pesquisa e notificações."] = "Taskbar items: clock with seconds, system icons, search and notifications.",
        ["Temas de cursor prontos, ou importe os que você baixar da internet."] = "Ready-made cursor themes, or import the ones you download from the internet.",
        ["Cores do sistema: modo escuro, transparência e cor de destaque do Windows."] = "System colors: dark mode, transparency and the Windows accent color.",
        ["Gostou? Clique em Aplicar. “Reverter tudo” ou Ctrl+Shift+R voltam ao visual original na hora."] = "Like it? Click Apply. “Revert all” or Ctrl+Shift+R bring back the original look instantly.",
        ["Perfis: aplique, crie, duplique, importe e exporte suas combinações."] = "Profiles: apply, create, duplicate, import and export your combinations.",
        ["Formatou o PC? Na aba Apps estão os downloads oficiais, e o que já está instalado aparece marcado."] = "Just reinstalled Windows? The Apps tab has the official downloads, and what's already installed is marked.",
        ["Escolha a cor de destaque do painel, o tema e se ele inicia com o Windows."] = "Choose the panel's accent color, its theme and whether it starts with Windows.",
        ["Atalhos globais funcionam até com o Layerfold na bandeja."] = "Global shortcuts work even with Layerfold in the tray.",
        ["Projeto independente e de código aberto (licença MIT), com crédito aos projetos que inspiraram."] = "An independent open-source project (MIT license), crediting the projects that inspired it.",
    };

    private static void EscreverSrt(string arquivo, IReadOnlyDictionary<string, string>? traducao = null)
    {
        var sb = new StringBuilder();
        int n = 1;
        foreach (var (ini, fim, texto) in Legendas)
        {
            double f = fim < 0 ? Agora : fim;
            var linha = traducao is not null && traducao.TryGetValue(texto, out var tr) ? tr : texto;
            sb.AppendLine((n++).ToString()).AppendLine($"{T(ini)} --> {T(f)}").AppendLine(linha).AppendLine();
        }
        File.WriteAllText(arquivo, sb.ToString(), new UTF8Encoding(false));
        static string T(double s) => TimeSpan.FromSeconds(s).ToString(@"hh\:mm\:ss\,fff");
    }
}

/// <summary>Cópia do conteúdo de UMA janela pela GPU/DWM (PrintWindow com PW_RENDERFULLCONTENT). Não lê a tela.</summary>
internal static class CopiaJanela
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref Bih bi, uint uso, out IntPtr bits, IntPtr s, uint o);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Bih { public int Size, W, H; public short Planos, Bits; public int Comp, Img, Xp, Yp, Usadas, Imp; }

    private static IntPtr _dc, _bmp, _bits;
    private static int _w, _h;

    /// <summary>Pixels BGRA da janela (largura×altura×4), ou null se falhar.</summary>
    public static byte[]? Copiar(IntPtr hwnd, int w, int h)
    {
        if (_dc == IntPtr.Zero || w != _w || h != _h)
        {
            if (_dc != IntPtr.Zero) { DeleteObject(_bmp); DeleteDC(_dc); }
            _dc = CreateCompatibleDC(IntPtr.Zero);
            var bi = new Bih { Size = 40, W = w, H = -h, Planos = 1, Bits = 32 };
            _bmp = CreateDIBSection(_dc, ref bi, 0, out _bits, IntPtr.Zero, 0);
            SelectObject(_dc, _bmp);
            _w = w; _h = h;
        }
        if (!PrintWindow(hwnd, _dc, 2 /*PW_RENDERFULLCONTENT*/)) return null;
        var px = new byte[w * h * 4];
        System.Runtime.InteropServices.Marshal.Copy(_bits, px, 0, px.Length);
        return px;
    }
}
