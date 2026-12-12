using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;
using Layerfold.Modules;
using Layerfold.Modules.Animado;
using Layerfold.Modules.Temas;

namespace Layerfold.App.ViewModels;

/// <summary>
/// Ajustes de exibição do papel de parede (comum e animado): tela, proporção, velocidade e cores.
/// O mesmo objeto alimenta a página "Papéis de parede" e o painel rápido da bandeja; cada mudança
/// é aplicada ao vivo (com uma pequena espera para não reaplicar a cada pixel do slider).
/// </summary>
public sealed partial class AjustesPapelViewModel : ObservableObject
{
    private readonly PrincipalViewModel _principal;
    private readonly DispatcherTimer _espera;
    private bool _carregando;

    public AjustesPapelViewModel(PrincipalViewModel principal)
    {
        _principal = principal;
        _espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _espera.Tick += async (_, _) => { _espera.Stop(); await Aplicar(); };
        var telas = CatalogoModulos.OpcaoTelas("Mod.Telas");
        Telas = telas is null ? [] : telas.Opcoes.Select(o => new Opcao(o, telas.Rotulos?.GetValueOrDefault(o) ?? Loc.T("Mod.Telas." + o))).ToList();
        Proporcoes = ["preencher", "ajustar", "esticar", "centralizar"];
        ProporcoesOpcoes = Proporcoes.Select(p => new Opcao(p, Loc.T("Mod.Imagem.Proporcao." + p))).ToList();
        Recarregar();
    }

    public IReadOnlyList<Opcao> Telas { get; }
    public bool VariasTelas => Telas.Count > 0;
    public IReadOnlyList<string> Proporcoes { get; }
    public IReadOnlyList<Opcao> ProporcoesOpcoes { get; }

    [ObservableProperty] private Opcao? _tela;
    [ObservableProperty] private Opcao? _proporcao;
    [ObservableProperty] private double _velocidade = 100;
    [ObservableProperty] private double _brilho;
    [ObservableProperty] private double _contraste = 100;
    [ObservableProperty] private double _saturacao = 100;
    [ObservableProperty] private double _matiz;
    [ObservableProperty] private string _alvo = "";
    [ObservableProperty] private bool _animadoAtivo;
    [ObservableProperty] private bool _algoAtivo;

    partial void OnTelaChanged(Opcao? value) => Mudou();
    partial void OnProporcaoChanged(Opcao? value) => Mudou();
    partial void OnVelocidadeChanged(double value) => Mudou();
    partial void OnBrilhoChanged(double value) => Mudou();
    partial void OnContrasteChanged(double value) => Mudou();
    partial void OnSaturacaoChanged(double value) => Mudou();
    partial void OnMatizChanged(double value) => Mudou();

    /// <summary>Lê os valores do que está aplicado (animação tem prioridade sobre o papel comum).</summary>
    public void Recarregar()
    {
        if (_espera.IsEnabled) return; // a pessoa ainda está mexendo: não puxa o slider de volta
        _carregando = true;
        try
        {
            var anim = _principal.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
            var papel = _principal.EstadoAplicadoModulo(IdsModulo.Papel);
            AnimadoAtivo = anim.Ativo;
            AlgoAtivo = anim.Ativo || papel.Ativo;
            var e = anim.Ativo || !papel.Ativo ? anim : papel;
            Tela = Telas.FirstOrDefault(t => t.Valor == e.Texto("telas", "todas")) ?? Telas.FirstOrDefault();
            Proporcao = ProporcoesOpcoes.FirstOrDefault(p => p.Valor == e.Texto("proporcao", "preencher")) ?? ProporcoesOpcoes[0];
            Velocidade = anim.Numero("velocidade", 100);
            Brilho = e.Numero("brilho", 0);
            Contraste = e.Numero("contraste", 100);
            Saturacao = e.Numero("saturacao", 100);
            Matiz = e.Numero("matiz", 0);
            Alvo = anim.Ativo ? Loc.F("Ajustes.Alvo.Animado", NomeConteudo(anim.Texto("conteudo", "")))
                 : papel.Ativo ? Loc.F("Ajustes.Alvo.Papel", NomeConteudo(papel.Texto("tema", "")))
                 : Loc.T("Ajustes.Alvo.Nenhum");
        }
        finally { _carregando = false; }
    }

    private static string NomeConteudo(string v)
    {
        if (v.StartsWith("anim:")) v = v[5..];
        if (v.StartsWith("cena:")) return Loc.T("Cena." + v[5..]);
        if (v.StartsWith("midia:") && BibliotecaPapeis.Obter(TipoPapel.Animado, v[6..]) is { } m) return m.Nome;
        if (v.StartsWith("foto:") && BibliotecaPapeis.Obter(TipoPapel.Foto, v[5..]) is { } f) return f.Nome;
        return CatalogoTemas.Todos.FirstOrDefault(t => t.Id == v) is { } t ? Loc.T(t.ChaveNome) : v;
    }

    private void Mudou()
    {
        if (_carregando) return;
        _espera.Stop();
        _espera.Start();
    }

    [RelayCommand]
    private void Padrao()
    {
        _carregando = true;
        Tela = Telas.FirstOrDefault(); Proporcao = ProporcoesOpcoes[0];
        Velocidade = 100; Brilho = 0; Contraste = 100; Saturacao = 100; Matiz = 0;
        _carregando = false;
        Mudou();
    }

    private async Task Aplicar()
    {
        if (_principal.Ocupado) { _espera.Start(); return; } // aplicando outra coisa: tenta logo depois
        var anim = _principal.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
        var papel = _principal.EstadoAplicadoModulo(IdsModulo.Papel);
        var cores = new (string, object)[]
        {
            ("telas", Tela?.Valor ?? "todas"), ("proporcao", Proporcao?.Valor ?? "preencher"),
            ("brilho", Math.Round(Brilho)), ("contraste", Math.Round(Contraste)), ("saturacao", Math.Round(Saturacao)), ("matiz", Math.Round(Matiz)),
        };
        await _principal.AjustarSilencioso(
            (IdsModulo.PapelAnimado, anim.Ativo, [.. cores, ("velocidade", Math.Round(Velocidade))]),
            (IdsModulo.Papel, papel.Ativo, cores));
    }
}
