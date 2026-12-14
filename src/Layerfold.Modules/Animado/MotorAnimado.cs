using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Layerfold.Interop;

namespace Layerfold.Modules.Animado;

/// <summary>
/// Mostra conteúdo animado atrás dos ícones da área de trabalho, numa thread própria (o painel pode travar
/// ou fechar sem afetar a animação). Uma janela por monitor. Pausa sozinho quando uma janela maximizada ou
/// em tela cheia cobre o monitor e, se pedido, na bateria.
/// </summary>
public sealed class MotorAnimado
{
    public static MotorAnimado Instancia { get; } = new();

    private Thread? _thread;
    private Dispatcher? _disp;
    private readonly List<(Window Janela, Retangulo Tela)> _janelas = new();
    private DispatcherTimer? _vigia;
    private bool _pausarMaximizada = true, _pausarBateria = true;

    public bool Ativo => _janelas.Count > 0;

    /// <summary>Quantas janelas estão animando agora (diagnóstico).</summary>
    public int Animando => _disp?.Invoke(() => _janelas.Count(j => j.Janela.Visibility == Visibility.Visible)) ?? 0;

    /// <summary>Fator de velocidade compartilhado com os GIFs (o temporizador lê a cada quadro).</summary>
    public sealed class Velocidade { public double Fator = 1; }

    private readonly Velocidade _velocidade = new();
    private readonly List<AnimationClock> _relogios = new();
    private readonly List<FrameworkElement> _conteudos = new();
    private readonly List<Temas.EfeitoCor?> _efeitos = new(); // um por janela (null se o PC não compila o shader)

    /// <param name="criar">Monta o conteúdo para uma tela (largura, altura em pixels e o fator de velocidade).</param>
    public void Iniciar(Func<double, double, Velocidade, FrameworkElement> criar, AjustesAnimado ajustes)
    {
        GarantirThread();
        _disp!.Invoke(() => CriarNaThread(criar, ajustes));
    }

    private Func<double, double, Velocidade, FrameworkElement>? _criar;
    private AjustesAnimado? _ajustes;
    private bool _parando, _perdida;
    private int _recriacoes;

    /// <summary>Quantas vezes a animação foi reanexada porque o Explorer recriou a camada do fundo (diagnóstico).</summary>
    public int Recriacoes => _recriacoes;

    private void CriarNaThread(Func<double, double, Velocidade, FrameworkElement> criar, AjustesAnimado ajustes)
    {
        {
            PararNaThread();
            _criar = criar; _ajustes = ajustes; _perdida = false;
            _pausarMaximizada = ajustes.PausarMaximizada; _pausarBateria = ajustes.PausarBateria;
            var destino = FundoDesktop.Encontrar() ?? throw new InvalidOperationException("Não foi possível encontrar a camada da área de trabalho.");
            var telas = Telas.Listar().Where(t => ajustes.Telas is null or "" or "todas" || (ajustes.Telas == "principal" ? t.Principal : string.Equals(t.Dispositivo, ajustes.Telas, StringComparison.OrdinalIgnoreCase))).ToList();
            if (telas.Count == 0) telas = Telas.Listar().Where(t => t.Principal).ToList(); // monitor escolhido saiu
            foreach (var tela in telas)
            {
                var a = tela.Area;
                var janela = new Window
                {
                    WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
                    Background = Brushes.Black, Title = "Layerfold.PapelAnimado", Width = a.Largura, Height = a.Altura, Left = a.Esquerda, Top = a.Topo,
                };
                var h = new WindowInteropHelper(janela).EnsureHandle();
                // Conteúdo em pixels físicos: a escala DPI do monitor é compensada pelo Viewbox.
                CenasAnimadas.Relogios = _relogios;
                var conteudo = criar(a.Largura, a.Altura, _velocidade);
                CenasAnimadas.Relogios = null;
                _conteudos.Add(conteudo);
                var caixa = new System.Windows.Controls.Viewbox { Stretch = Stretch.UniformToFill, Child = conteudo };
                _efeitos.Add(Temas.EfeitoCor.Shader is not null ? new Temas.EfeitoCor() : null);
                janela.Content = caixa;
                FundoDesktop.Anexar(h, destino, a);
                janela.Show();
                FundoDesktop.Anexar(h, destino, a); // de novo: Show pode reposicionar
                // O Explorer destrói a camada do fundo ao reiniciar (e às vezes numa transição de papel de parede),
                // levando nossas janelas junto. O vigia percebe e reanexa.
                janela.Closed += (_, _) => { if (!_parando) _perdida = true; };
                _janelas.Add((janela, a));
            }
            _vigia = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => Vigiar(), _disp);
            _vigia.Start();
            AjustarNaThread(ajustes);
        }
    }

    /// <summary>Muda velocidade, proporção, cores e pausas sem recriar as janelas.</summary>
    public void AjustarAoVivo(AjustesAnimado a) => _disp?.Invoke(() => AjustarNaThread(a));

    private void AjustarNaThread(AjustesAnimado a)
    {
        _ajustes = a;
        _pausarMaximizada = a.PausarMaximizada; _pausarBateria = a.PausarBateria;
        _velocidade.Fator = Math.Clamp(a.Velocidade, 0.1, 5);
        foreach (var c in _relogios) c.Controller?.SpeedRatio = _velocidade.Fator;
        for (int i = 0; i < _janelas.Count; i++)
        {
            if (_janelas[i].Janela.Content is not System.Windows.Controls.Viewbox v || _efeitos[i] is not { } ef) continue;
            ef.Definir(a.Cor);
            v.Effect = a.Cor.EhNeutro ? null : ef; // sem ajuste, sem custo de shader
        }
        var stretch = a.Proporcao switch { "ajustar" => Stretch.Uniform, "esticar" => Stretch.Fill, "centralizar" => Stretch.None, _ => Stretch.UniformToFill };
        foreach (var c in _conteudos) Midias.DefinirProporcao(c, stretch, _velocidade.Fator);
        Vigiar();
    }

    public void Parar() => _disp?.Invoke(PararNaThread);

    private void PararNaThread()
    {
        _vigia?.Stop(); _vigia = null;
        _parando = true;
        try { foreach (var (j, _) in _janelas) j.Close(); } finally { _parando = false; }
        _janelas.Clear(); _relogios.Clear(); _conteudos.Clear(); _efeitos.Clear();
    }

    /// <summary>Pausa (esconde) a animação das telas cobertas por janela maximizada/tela cheia, ou todas na bateria.</summary>
    private void Vigiar()
    {
        if (_perdida && _criar is not null && _ajustes is not null)
        {
            _recriacoes++;
            try { CriarNaThread(_criar, _ajustes); }
            catch (InvalidOperationException)
            {
                // A camada ainda não voltou (Explorer reiniciando): tenta de novo no próximo ciclo.
                _perdida = true;
                _vigia = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => Vigiar(), _disp);
                _vigia.Start();
            }
            return;
        }
        bool bateria = _pausarBateria && JanelasExtra.NaBateria();
        var frente = JanelasExtra.Frente();
        foreach (var (j, tela) in _janelas)
        {
            bool coberta = false;
            if (_pausarMaximizada && frente != IntPtr.Zero && Janelas.EhRaiz(frente) && !JanelasExtra.EhDesktopOuBarra(frente))
            {
                var r = Janelas.Retangulo(frente);
                bool naTela = r.Esquerda + r.Largura / 2 >= tela.Esquerda && r.Esquerda + r.Largura / 2 < tela.Direita
                              && r.Topo + r.Altura / 2 >= tela.Topo && r.Topo + r.Altura / 2 < tela.Base;
                coberta = naTela && (Janelas.IsZoomed(frente) || Janelas.TelaCheia(frente));
            }
            var alvo = bateria || coberta ? Visibility.Hidden : Visibility.Visible;
            if (j.IsLoaded && j.Visibility != alvo) j.Visibility = alvo;
        }
    }

    private void GarantirThread()
    {
        if (_disp is not null) return;
        using var pronto = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _disp = Dispatcher.CurrentDispatcher;
            ErrosThread.Proteger(_disp, "papel animado");
            pronto.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Layerfold.PapelAnimado" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        pronto.Wait();
    }
}

/// <summary>Ajustes do papel de parede animado que podem mudar ao vivo.</summary>
public sealed record AjustesAnimado(string Telas, string Proporcao, double Velocidade, Temas.AjusteCor Cor, bool PausarMaximizada, bool PausarBateria);
