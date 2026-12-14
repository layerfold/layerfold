using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Layerfold.App.Servicos;
using Layerfold.App.ViewModels;
using Layerfold.App.Views;
using Layerfold.Core.Config;
using Layerfold.Interop;

namespace Layerfold.App;

/// <summary>
/// Janela principal: sem moldura do sistema, fundo de vidro via SetWindowCompositionAttribute
/// e cantos arredondados por região (ver docs/tecnico/interface.md).
/// </summary>
public partial class MainWindow : Window
{
    private const double RaioJanela = 8;
    private readonly PrincipalViewModel _vm;
    private readonly ConfigApp _config;
    private readonly Dictionary<Pagina, UserControl> _paginas = new();
    private IntPtr _hwnd;
    private bool _fecharDeVerdade;

    public event Action? FecharParaBandeja;

    /// <summary>O ícone acompanha a cor de destaque escolhida.</summary>
    private void AtualizarIcone() => Icon = IconeApp.Janela();

    public MainWindow(PrincipalViewModel vm, ConfigApp config)
    {
        InitializeComponent();
        _vm = vm;
        _config = config;
        DataContext = vm;

        Icon = IconeApp.Janela();
        ServicoTema.Mudou += AtualizarIcone;
        vm.PropertyChanged += AoMudarVm;
        vm.Configuracoes.AparenciaMudou += AplicarFundo;
        ServicoTema.Mudou += AtualizarBrilho;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            var fonte = HwndSource.FromHwnd(_hwnd);
            fonte.CompositionTarget.BackgroundColor = Colors.Transparent;
            AplicarFundo();
            AtualizarRegiao();
        };
        SizeChanged += (_, _) => AtualizarRegiao();
        StateChanged += (_, _) => AtualizarRegiao();
        DpiChanged += (_, _) => AtualizarRegiao();

        AtualizarBrilho();
        MostrarPagina();
    }

    private void AoMudarVm(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrincipalViewModel.PaginaAtual)) MostrarPagina();
    }

    private void MostrarPagina()
    {
        var p = _vm.PaginaAtual;
        if (!_paginas.TryGetValue(p, out var view))
        {
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            view = p switch
            {
                Pagina.Inicio => new InicioView(),
                Pagina.Temas => new TemasView(),
                Pagina.Papeis => new PapeisView(),
                Pagina.Widgets => new WidgetsView(),
                Pagina.Modulos => new ModulosView(),
                Pagina.Perfis => new PerfisView(),
                Pagina.Apps => new AppsView(),
                Pagina.Configuracoes => new ConfiguracoesView(),
                _ => new SobreView(),
            };
            _paginas[p] = view;
            var montada = relogio.ElapsedMilliseconds;
            view.Dispatcher.BeginInvoke(() => Atividade.Registrar($"Página {p}: montada em {montada} ms, desenhada em {relogio.ElapsedMilliseconds} ms"), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        conteudo.Content = view;
    }

    /// <summary>
    /// Escolha do fundo. No Windows 10, o acrílico (ACCENT 4) deixa o arrasto lento; por isso o padrão é
    /// o desfoque (ACCENT 3) com uma camada de tinta e ruído desenhada pelo WPF, que tem aparência parecida.
    /// </summary>
    private void AplicarFundo()
    {
        if (_hwnd == IntPtr.Zero) return;
        var modo = _config.Fundo;
        if (!SistemaOperacional.TransparenciaHabilitada) modo = FundoJanela.Solido;

        switch (modo)
        {
            case FundoJanela.Desfoque:
                EfeitosJanela.DefinirFundo(_hwnd, EfeitoFundo.Desfoque);
                fundo.SetResourceReference(Border.BackgroundProperty, "FundoTintaVidro");
                ruido.SetResourceReference(OpacityProperty, "OpacidadeRuido");
                break;
            case FundoJanela.Acrilico:
                var tinta = (Color)FindResource("CorTintaVidro");
                uint argb = (uint)(tinta.A << 24 | tinta.R << 16 | tinta.G << 8 | tinta.B);
                EfeitosJanela.DefinirFundo(_hwnd, EfeitoFundo.Acrilico, argb);
                fundo.Background = Brushes.Transparent;
                ruido.Opacity = 0;
                break;
            default:
                EfeitosJanela.DefinirFundo(_hwnd, EfeitoFundo.Nenhum);
                fundo.SetResourceReference(Border.BackgroundProperty, "FundoSolido");
                ruido.Opacity = 0;
                break;
        }
    }

    private void AtualizarBrilho()
    {
        var c = (Color)FindResource("CorDestaque");
        bool escuro = ServicoTema.TemaAtual == TemaApp.Escuro;
        brilhoCentro.Color = Color.FromArgb(escuro ? (byte)0x30 : (byte)0x22, c.R, c.G, c.B);
        brilhoBorda.Color = Color.FromArgb(0, c.R, c.G, c.B);
    }

    /// <summary>Recorta os cantos (em pixels físicos). Maximizada fica reta, como no sistema.</summary>
    private void AtualizarRegiao()
    {
        if (_hwnd == IntPtr.Zero) return;
        bool max = WindowState == WindowState.Maximized;
        btnMaximizar.Content = max ? "" : "";

        // Com WindowChrome a janela maximizada passa um pouco da tela; compensamos com margem.
        var borda = SystemParameters.WindowResizeBorderThickness;
        raiz.Margin = max ? new Thickness(borda.Left + 1, borda.Top + 1, borda.Right + 1, borda.Bottom + 1) : new Thickness(0);
        contorno.Visibility = max ? Visibility.Collapsed : Visibility.Visible;

        if (max)
        {
            EfeitosJanela.RemoverRegiao(_hwnd);
            return;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)Math.Round(ActualWidth * dpi.DpiScaleX);
        int h = (int)Math.Round(ActualHeight * dpi.DpiScaleY);
        int r = (int)Math.Round(RaioJanela * dpi.DpiScaleX);
        EfeitosJanela.DefinirRegiaoArredondada(_hwnd, w, h, r);
    }

    private void Minimizar(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximizar(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Fechar(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        // Fechar a janela não encerra o app: ele continua na bandeja. A janela é destruída
        // (e recriada ao abrir) para liberar memória enquanto o app fica só na bandeja.
        _vm.PropertyChanged -= AoMudarVm;
        _vm.Configuracoes.AparenciaMudou -= AplicarFundo;
        ServicoTema.Mudou -= AtualizarBrilho;
        ServicoTema.Mudou -= AtualizarIcone;
        base.OnClosing(e);
        if (!_fecharDeVerdade) FecharParaBandeja?.Invoke();
    }

    public void FecharDeVerdade()
    {
        _fecharDeVerdade = true;
        Close();
    }
}
