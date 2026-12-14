using System.Windows;
using System.Windows.Media.Animation;
using Layerfold.App.Servicos;
using Layerfold.App.ViewModels;
using Layerfold.Modules;
using Layerfold.Modules.Animado;
using Layerfold.Modules.Temas;

namespace Layerfold.App.Views;

/// <summary>
/// Painel rápido da bandeja: abre ao clicar no ícone, perto do relógio. Troca e pausa a animação e ajusta
/// tela, proporção, velocidade e cores ao vivo. Fecha ao clicar fora.
/// </summary>
public partial class PainelRapido : Window
{
    private readonly PrincipalViewModel _vm;
    private readonly Action _abrirPainel;
    private bool _fechando;

    /// <summary>Todas as animações, na ordem da galeria (temas e cenas).</summary>
    private static readonly string[] Animacoes =
        [.. CatalogoTemas.Todos.Select(t => "anim:" + t.Id), .. CenasExtras.Todas.Select(c => "cena:" + c.Id)];

    public PainelRapido(PrincipalViewModel vm, Action abrirPainel)
    {
        InitializeComponent();
        _vm = vm;
        _abrirPainel = abrirPainel;
        ajustes.DataContext = vm.AjustesPapel;
        Deactivated += (_, _) => Fechar();
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Fechar(); };
    }

    /// <summary>Mostra no canto da área de trabalho da tela onde está o mouse (perto da bandeja).</summary>
    public void Mostrar()
    {
        _vm.AjustesPapel.Recarregar();
        AtualizarEstado();
        Show();
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        var tela = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        var fonte = PresentationSource.FromVisual(this);
        double fx = fonte?.CompositionTarget.TransformFromDevice.M11 ?? 1, fy = fonte?.CompositionTarget.TransformFromDevice.M22 ?? 1;
        Left = tela.Right * fx - ActualWidth + 2;
        Top = tela.Bottom * fy - ActualHeight + 2;
        if (Left < area.Left - 10000) Left = area.Right - ActualWidth;
        Activate();
        // Entra deslizando de baixo (180 ms)
        deslize.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
    }

    private void Fechar()
    {
        if (_fechando || !IsVisible) return;
        _fechando = true;
        Hide();
        _fechando = false;
    }

    private void AtualizarEstado()
    {
        var anim = _vm.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
        var atual = anim.Texto("conteudo", Animacoes[0]);
        animacao.Text = Nome(Animacoes.Contains(atual) ? atual : Animacoes[0]) + (anim.Ativo ? "" : " · " + Loc.T("Rapido.Parada"));
        botaoAnimar.Content = anim.Ativo ? "" : "";
        botaoAnimar.ToolTip = Loc.T(anim.Ativo ? "Papeis.Parar" : "Papeis.Animar");
        System.Windows.Automation.AutomationProperties.SetName(botaoAnimar, (string)botaoAnimar.ToolTip);
        widgets.IsChecked = _vm.EstadoAplicadoModulo(IdsModulo.Widgets).Ativo;
        int ativos = _vm.Modulos.Count(m => m.Ativo);
        estado.Text = Loc.F("Rapido.Estado", ativos);
    }

    private static string Nome(string v) =>
        v.StartsWith("cena:") ? Loc.T("Cena." + v[5..]) :
        CatalogoTemas.Todos.FirstOrDefault(t => "anim:" + t.Id == v) is { } t ? Loc.T(t.ChaveNome) : v;

    private async Task Trocar(int passo)
    {
        var anim = _vm.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
        int i = Array.IndexOf(Animacoes, anim.Texto("conteudo", ""));
        int novo = i < 0 ? 0 : (i + passo + Animacoes.Length) % Animacoes.Length;
        await _vm.AjustarSilencioso((IdsModulo.PapelAnimado, true, [("conteudo", Animacoes[novo])]));
        AtualizarEstado();
    }

    private async void Anterior_Click(object sender, RoutedEventArgs e) => await Trocar(-1);
    private async void Proxima_Click(object sender, RoutedEventArgs e) => await Trocar(1);

    private async void Alternar_Click(object sender, RoutedEventArgs e)
    {
        var anim = _vm.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
        await _vm.AjustarSilencioso((IdsModulo.PapelAnimado, !anim.Ativo, []));
        AtualizarEstado();
    }

    private async void Widgets_Click(object sender, RoutedEventArgs e)
    {
        bool ligar = widgets.IsChecked == true;
        var e0 = _vm.EstadoAplicadoModulo(IdsModulo.Widgets);
        // Primeira vez: relógio e desempenho, os mais usados.
        bool algum = Layerfold.Modules.Widgets.Widget.Ids.Any(id => e0.Logico(id, id is "relogio" or "desempenho"));
        (string, object)[] valores = ligar && !algum ? [("relogio", true), ("desempenho", true)] : [];
        await _vm.AjustarSilencioso((IdsModulo.Widgets, ligar, valores));
        AtualizarEstado();
    }

    private void Abrir_Click(object sender, RoutedEventArgs e) { Fechar(); _abrirPainel(); }

    private async void Reverter_Click(object sender, RoutedEventArgs e)
    {
        await _vm.ReverterTudo();
        _vm.AjustesPapel.Recarregar();
        AtualizarEstado();
    }
}
