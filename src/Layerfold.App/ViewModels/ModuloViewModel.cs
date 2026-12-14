using System.Collections.ObjectModel;
using System.Windows;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Layerfold.App.Servicos;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;

namespace Layerfold.App.ViewModels;

/// <summary>Cartão de um módulo. Guarda o RASCUNHO (o que a pré-visualização mostra), não o estado do sistema.</summary>
public sealed partial class ModuloViewModel : ObservableObject
{
    private bool _carregando;

    public ModuloViewModel(IModulo modulo)
    {
        Modulo = modulo;
        Itens = new ObservableCollection<ItemConfigViewModel>();
        CriarItens();
    }

    private void CriarItens()
    {
        Itens.Clear();
        foreach (var i in Modulo.Descritor.Configuracoes.Select(ItemConfigViewModel.Criar))
        {
            i.Alterado += () => { if (!_carregando) Alterado?.Invoke(); };
            Itens.Add(i);
        }
    }

    /// <summary>Recria os controles quando o descritor muda (ex.: tema de cursor importado), mantendo os valores.</summary>
    public void RecriarItens()
    {
        var atual = Exportar();
        CriarItens();
        Carregar(atual);
        _previa = null;
        OnPropertyChanged(nameof(PreviaCursores));
        OnPropertyChanged(nameof(Expandido));
    }

    /// <summary>Por que o módulo não se aplica a este sistema (texto específico, ou o genérico).</summary>
    public string MotivoIndisponivel => Application.Current?.TryFindResource(Modulo.Descritor.ChaveTexto + ".Indisponivel") as string
        ?? Loc.T("Modulos.Indisponivel");

    /// <summary>Só o cartão de cursor tem a área de importar temas.</summary>
    public bool EhCursor => Id == "cursor";

    /// <summary>Galeria e ponteiros do tema de cursor (só no cartão do cursor).</summary>
    public PreviaCursoresViewModel? PreviaCursores => !EhCursor ? null
        : _previa ??= Itens.OfType<SelecaoViewModel>().FirstOrDefault(i => i.Chave == "tema") is { } s ? new PreviaCursoresViewModel(s) : null;
    private PreviaCursoresViewModel? _previa;

    public event Action? Alterado;

    public IModulo Modulo { get; }
    public string Id => Modulo.Descritor.Id;
    public string Nome => Loc.T(Modulo.Descritor.ChaveTexto + ".Nome");
    public string Descricao => Loc.T(Modulo.Descritor.ChaveTexto + ".Desc");
    public string Etiqueta => Loc.T(Modulo.Descritor.Etiqueta);
    public string Icone => Modulo.Descritor.Icone;
    public bool Suportado => Modulo.SuportadoNesteSistema;
    public ObservableCollection<ItemConfigViewModel> Itens { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Expandido))]
    private bool _ativo;

    /// <summary>Se o módulo está ligado no sistema neste momento (estado aplicado).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Pendente))]
    private bool _aplicadoNoSistema;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Pendente))]
    private bool _diferenteDoSistema;

    public bool Pendente => DiferenteDoSistema;
    public bool Expandido => Ativo && Itens.Count > 0;

    partial void OnAtivoChanged(bool value)
    {
        if (!_carregando) Alterado?.Invoke();
    }

    public bool Corresponde(string busca) =>
        string.IsNullOrWhiteSpace(busca)
        || Nome.Contains(busca, StringComparison.CurrentCultureIgnoreCase)
        || Descricao.Contains(busca, StringComparison.CurrentCultureIgnoreCase)
        || Etiqueta.Contains(busca, StringComparison.CurrentCultureIgnoreCase);

    public void Carregar(EstadoModulo e)
    {
        _carregando = true;
        try
        {
            Ativo = Suportado && e.Ativo;
            foreach (var i in Itens)
                i.Definir(e.Valores.TryGetValue(i.Chave, out var v) ? v : i.Definicao.ValorPadrao);
        }
        finally { _carregando = false; }
    }

    public EstadoModulo Exportar() => new()
    {
        Ativo = Ativo,
        Valores = Itens.ToDictionary(i => i.Chave, i => i.ValorJson()),
    };
}

/// <summary>Controle de configuração dentro de um cartão de módulo.</summary>
public abstract partial class ItemConfigViewModel : ObservableObject
{
    protected ItemConfigViewModel(DefinicaoConfig def) => Definicao = def;

    public event Action? Alterado;
    public DefinicaoConfig Definicao { get; }
    public string Chave => Definicao.Chave;
    public string Rotulo => Loc.T(Definicao.ChaveTexto);
    /// <summary>Limitação do sistema explicada sob o controle (ou null).</summary>
    public string? Aviso => Definicao.ChaveAviso is { } k ? Loc.T(k) : null;

    public abstract JsonElement ValorJson();
    public abstract void Definir(JsonElement valor);
    protected void Avisar() => Alterado?.Invoke();

    public static ItemConfigViewModel Criar(DefinicaoConfig d) => d switch
    {
        ConfigSlider s => new SliderViewModel(s),
        ConfigSelecao s => new SelecaoViewModel(s),
        ConfigAlternar a => new AlternarViewModel(a),
        ConfigTexto t => new TextoViewModel(t),
        _ => throw new NotSupportedException(d.GetType().Name),
    };
}

public sealed partial class SliderViewModel(ConfigSlider def) : ItemConfigViewModel(def)
{
    public double Minimo => def.Minimo;
    public double Maximo => def.Maximo;
    public double Passo => def.Passo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Texto))]
    private double _valor = def.Padrao;

    public string Texto => $"{Valor:0}{(def.Unidade == "%" ? "" : " ")}{def.Unidade}";

    partial void OnValorChanged(double value) => Avisar();
    public override JsonElement ValorJson() => JsonSerializer.SerializeToElement(Valor);
    public override void Definir(JsonElement v) => Valor = v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), Minimo, Maximo) : def.Padrao;
}

public sealed record Opcao(string Valor, string Texto)
{
    public override string ToString() => Texto;
}

public sealed partial class SelecaoViewModel : ItemConfigViewModel
{
    private readonly ConfigSelecao _def;

    public SelecaoViewModel(ConfigSelecao def) : base(def)
    {
        _def = def;
        Opcoes = def.Opcoes.Select(o => new Opcao(o, def.Rotulos?.GetValueOrDefault(o) ?? Loc.T($"{def.ChaveTexto}.{o}"))).ToList();
        _selecionada = Opcoes.First(o => o.Valor == def.Padrao);
    }

    public IReadOnlyList<Opcao> Opcoes { get; }

    [ObservableProperty]
    private Opcao _selecionada;

    partial void OnSelecionadaChanged(Opcao value) => Avisar();
    public override JsonElement ValorJson() => JsonSerializer.SerializeToElement(Selecionada.Valor);
    public override void Definir(JsonElement v)
    {
        var s = v.ValueKind == JsonValueKind.String ? v.GetString() : _def.Padrao;
        Selecionada = Opcoes.FirstOrDefault(o => o.Valor == s) ?? Opcoes.First(o => o.Valor == _def.Padrao);
    }
}

public sealed partial class AlternarViewModel(ConfigAlternar def) : ItemConfigViewModel(def)
{
    [ObservableProperty]
    private bool _valor = def.Padrao;

    partial void OnValorChanged(bool value) => Avisar();
    public override JsonElement ValorJson() => JsonSerializer.SerializeToElement(Valor);
    public override void Definir(JsonElement v) => Valor = v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : def.Padrao;
}

public sealed partial class TextoViewModel(ConfigTexto def) : ItemConfigViewModel(def)
{
    public int Maximo => def.Maximo;
    public string? Dica => def.ChaveDica is { } k ? Loc.T(k) : null;

    [ObservableProperty]
    private string _valor = def.Padrao;

    partial void OnValorChanged(string value) => Avisar();
    public override JsonElement ValorJson() => JsonSerializer.SerializeToElement(Valor.Trim());
    public override void Definir(JsonElement v) => Valor = v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : def.Padrao;
}
