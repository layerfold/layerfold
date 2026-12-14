using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;
using Layerfold.Core.Estado;
using Layerfold.Modules;
using Layerfold.Modules.Widgets;

namespace Layerfold.App.ViewModels;

/// <summary>Cartão de um widget na página: prévia ao vivo e chave de ligar.</summary>
public sealed partial class WidgetItem(WidgetsViewModel dono, string id) : ObservableObject
{
    public string Id { get; } = id;
    public string Nome => Loc.T("Wid." + IdTexto);
    public string Descricao => Loc.T("Wid." + IdTexto + ".Desc");
    private string IdTexto => char.ToUpper(Id[0]) + Id[1..];

    [ObservableProperty] private FrameworkElement? _previa;
    [ObservableProperty] private bool _ligado;
    internal bool Carregando;

    partial void OnLigadoChanged(bool value) { if (!Carregando) dono.Mudou(imediato: true); }
}

/// <summary>
/// Página "Widgets": liga e desliga cada widget, mostra prévias ao vivo e ajusta aparência e comportamento.
/// Tudo vale na hora (sem "Aplicar"); "Reverter tudo" fecha os widgets.
/// </summary>
public sealed partial class WidgetsViewModel : ObservableObject
{
    private readonly PrincipalViewModel _principal;
    private readonly DispatcherTimer _espera, _previas;
    private readonly LeituraSistema _leitor = new();
    private bool _carregando;
    private Leitura? _leitura;

    public WidgetsViewModel(PrincipalViewModel principal)
    {
        _principal = principal;
        Itens = Widget.Ids.Select(id => new WidgetItem(this, id)).ToList();
        Estilos = ["vidro", "escuro", "claro", "destaque"];
        EstilosOpcoes = Estilos.Select(e => new Opcao(e, Loc.T("Wid.Estilo." + e))).ToList();
        Chips = Estilos.Select(e => new AbaPapel(e, Loc.T("Wid.Estilo." + e))).ToList();
        Camadas = [new("area", Loc.T("Wid.Camada.area")), new("topo", Loc.T("Wid.Camada.topo"))];
        Unidades = [new("c", Loc.T("Wid.Unidade.c")), new("f", Loc.T("Wid.Unidade.f"))];
        _espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _espera.Tick += async (_, _) => { _espera.Stop(); await Aplicar(); };
        _previas = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _previas.Tick += async (_, _) => await AtualizarPrevias();
        Recarregar();
    }

    /// <summary>Cidade só para as capturas da documentação (não grava nada).</summary>
    public static string? CidadeDemonstracao { get; set; }
    /// <summary>Números de desempenho só para as capturas da documentação.</summary>
    public static Leitura? LeituraDemonstracao { get; set; }
    private string CidadePrevia => CidadeDemonstracao ?? Cidade.Trim();

    public IReadOnlyList<WidgetItem> Itens { get; }
    public IReadOnlyList<string> Estilos { get; }
    public IReadOnlyList<Opcao> EstilosOpcoes { get; }
    /// <summary>Os estilos como chips (com o escolhido marcado).</summary>
    public IReadOnlyList<AbaPapel> Chips { get; }
    public IReadOnlyList<Opcao> Camadas { get; }
    public IReadOnlyList<Opcao> Unidades { get; }

    [ObservableProperty] private bool _segundos;
    [ObservableProperty] private bool _h24 = true;
    [ObservableProperty] private string _cidade = "";
    [ObservableProperty] private Opcao? _unidade;
    [ObservableProperty] private Opcao? _estilo;
    [ObservableProperty] private double _opacidade = 85;
    [ObservableProperty] private double _escala = 100;
    [ObservableProperty] private Opcao? _camada;
    [ObservableProperty] private bool _travado;
    [ObservableProperty] private int _ligados;

    partial void OnSegundosChanged(bool value) => Mudou(true);
    partial void OnH24Changed(bool value) => Mudou(true);
    partial void OnUnidadeChanged(Opcao? value) => Mudou(true);
    partial void OnEstiloChanged(Opcao? value)
    {
        foreach (var c in Chips) c.Selecionada = c.Id == value?.Valor;
        Mudou(true);
    }
    partial void OnOpacidadeChanged(double value) => Mudou(false);
    partial void OnEscalaChanged(double value) => Mudou(false);
    partial void OnCamadaChanged(Opcao? value) => Mudou(true);
    partial void OnTravadoChanged(bool value) => Mudou(true);

    /// <summary>A cidade só é aplicada ao confirmar (Enter ou sair do campo), não a cada letra.</summary>
    [RelayCommand]
    private void ConfirmarCidade() => Mudou(true);

    [RelayCommand]
    private void EscolherEstilo(AbaPapel a) => Estilo = EstilosOpcoes.First(o => o.Valor == a.Id);

    [RelayCommand]
    private void RestaurarPosicoes()
    {
        Task.Run(MotorWidgets.Instancia.RestaurarPosicoes);
        _principal.Avisar(Loc.T("Widgets.Restaurado"));
    }

    internal void Mudou(bool imediato)
    {
        if (_carregando) return;
        Ligados = Itens.Count(i => i.Ligado);
        RecriarPrevias();
        _espera.Stop();
        _espera.Interval = TimeSpan.FromMilliseconds(imediato ? 30 : 250);
        _espera.Start();
    }

    private (string, object)[] Valores() =>
    [
        .. Itens.Select(i => (i.Id, (object)i.Ligado)),
        ("segundos", Segundos), ("h24", H24), ("cidade", Cidade.Trim()), ("unidade", Unidade?.Valor ?? "c"),
        ("estilo", Estilo?.Valor ?? "vidro"), ("opacidade", Math.Round(Opacidade)), ("escala", Math.Round(Escala)),
        ("camada", Camada?.Valor ?? "area"), ("travado", Travado),
    ];

    private async Task Aplicar()
    {
        if (_principal.Ocupado) { _espera.Start(); return; }
        await _principal.AjustarSilencioso((IdsModulo.Widgets, Itens.Any(i => i.Ligado), Valores()));
    }

    /// <summary>Lê o que está aplicado (ao abrir a página e depois de "Reverter tudo" ou de um perfil).</summary>
    public void Recarregar()
    {
        if (_espera.IsEnabled) return;
        _carregando = true;
        try
        {
            var e = _principal.EstadoAplicadoModulo(IdsModulo.Widgets);
            var o = ModuloWidgets.Ler(e);
            foreach (var i in Itens) { i.Carregando = true; i.Ligado = e.Ativo && o.Ligado(i.Id); i.Carregando = false; }
            Segundos = o.Segundos; H24 = o.H24; Cidade = o.Cidade;
            Unidade = Unidades[o.Fahrenheit ? 1 : 0];
            Estilo = EstilosOpcoes.FirstOrDefault(x => x.Valor == o.Estilo) ?? EstilosOpcoes[0];
            foreach (var c in Chips) c.Selecionada = c.Id == Estilo.Valor;
            Opacidade = o.Opacidade * 100; Escala = o.Escala * 100;
            Camada = Camadas.FirstOrDefault(x => x.Valor == o.Camada) ?? Camadas[0];
            Travado = o.Travado;
            Ligados = Itens.Count(i => i.Ligado);
        }
        finally { _carregando = false; }
        RecriarPrevias();
    }

    // ------------------------------------------------------------------ prévias

    /// <summary>As prévias só rodam com a página aberta (sem custo quando ela está fechada).</summary>
    public void PaginaVisivel(bool visivel)
    {
        if (visivel) { _ = AtualizarPrevias(); _previas.Start(); }
        else _previas.Stop();
    }

    private OpcoesWidgets OpcoesAtuais()
    {
        uint cor = ModuloCores.CorDoApp;
        // Na prévia a escala fica fixa: o tamanho real aparece na área de trabalho.
        return new OpcoesWidgets(true, true, true, true, true, true, Segundos, H24, CidadePrevia, Unidade?.Valor == "f",
            Estilo?.Valor ?? "vidro", Opacidade / 100, 1, "area", Travado, Color.FromRgb((byte)(cor >> 16), (byte)(cor >> 8), (byte)cor));
    }

    private void RecriarPrevias()
    {
        var o = OpcoesAtuais();
        foreach (var i in Itens)
        {
            var w = Widget.Criar(i.Id, o);
            if (w is WidgetNotas n) n.SomenteLeitura = true;
            w.IsHitTestVisible = i.Id == "midia"; // na prévia, só os botões de mídia funcionam
            i.Previa = w;
        }
        _ = AtualizarPrevias(forcar: true);
    }

    private Clima? _clima;
    private string? _estadoClima;
    private InfoMidia? _midia;
    private bool _buscando;

    private async Task AtualizarPrevias(bool forcar = false)
    {
        if (!forcar || _leitura is null) _leitura = LeituraDemonstracao ?? _leitor.Ler();
        // Desenha já com o que tem; clima (internet) e mídia (Windows) chegam depois, sem segurar as prévias.
        Desenhar();
        if (_buscando) return;
        _buscando = true;
        try
        {
            Clima? clima = null; string? estado = null;
            if (CidadePrevia.Length > 0)
            {
                try { clima = await ServicoClima.Obter(CidadePrevia, Unidade?.Valor == "f"); if (clima is null) estado = Loc.T("Wid.Cidade.NaoAchou"); }
                catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException) { estado = Loc.T("Papeis.SemInternet"); }
            }
            _clima = clima; _estadoClima = estado;
            try { _midia = FonteMidia.Atual is { } f ? await f.Ler() : null; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { _midia = null; }
        }
        finally { _buscando = false; }
        Desenhar();
    }

    private void Desenhar()
    {
        var ctx = new ContextoWidget { Agora = DateTime.Now, Sistema = _leitura, Clima = _clima, EstadoClima = _estadoClima, Midia = _midia };
        foreach (var i in Itens)
            if (i.Previa is Widget w) { try { w.Atualizar(ctx); } catch (Exception ex) when (ex is not OutOfMemoryException) { } }
    }
}
