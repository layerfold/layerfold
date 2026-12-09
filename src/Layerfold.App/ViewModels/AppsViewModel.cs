using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;

namespace Layerfold.App.ViewModels;

/// <summary>Um app da lista "depois de formatar".</summary>
public sealed partial class AppItemViewModel(AppCatalogo app, Brush cor) : ObservableObject
{
    public AppCatalogo App { get; } = app;
    public string Nome => App.Nome;
    public string? Nota => App.Nota is { } k ? Loc.T(k) : null;
    public string Categoria => App.Categoria;
    public string Inicial => App.Nome.TrimStart('.')[..1].ToUpperInvariant();
    public Brush Cor { get; } = cor;
    public bool PodeWinget => App.Winget is not null && CatalogoApps.TemWinget();
    /// <summary>"Abrir" para versões web; "Baixar" para instaladores.</summary>
    public string TextoAcao => App.Url.Contains("chat.") || App.Nota == "Apps.Nota.Web" ? Loc.T("Apps.Abrir") : Loc.T("Apps.Baixar");

    [ObservableProperty] private bool _instalado;
    /// <summary>Ícone real do app (null = mostra a letra colorida).</summary>
    [ObservableProperty] private ImageSource? _icone;
    [ObservableProperty] private bool _favorito = CatalogoApps.Favorito(app.Nome);
    [ObservableProperty] private bool _visitado = CatalogoApps.Visitado(app.Nome);
}

/// <summary>Chip de filtro da página.</summary>
public sealed partial class FiltroApps(string valor, string texto) : ObservableObject
{
    public string Valor { get; } = valor;
    public string Texto { get; } = texto;
    [ObservableProperty] private bool _selecionado;
}

/// <summary>Grupo de apps exibido na página (uma categoria).</summary>
public sealed record SecaoApps(string Titulo, int Quantidade, IReadOnlyList<AppItemViewModel> Itens);

/// <summary>Página "Apps": lista de downloads oficiais para depois de formatar o PC.</summary>
public sealed partial class AppsViewModel : ObservableObject
{
    private static readonly Color[] Cores =
        [Color.FromRgb(0x6C, 0x5C, 0xE7), Color.FromRgb(0xE8, 0x4F, 0x72), Color.FromRgb(0x17, 0xA6, 0x73), Color.FromRgb(0xE0, 0x8A, 0x1E),
         Color.FromRgb(0x1D, 0x9B, 0xC9), Color.FromRgb(0x9B, 0x5D, 0xE5), Color.FromRgb(0xE8, 0x66, 0x3C)];

    public AppsViewModel()
    {
        Itens = CatalogoApps.Todos.Select((a, i) =>
        {
            var b = new SolidColorBrush(Cores[i % Cores.Length]); b.Freeze();
            return new AppItemViewModel(a, b);
        }).ToList();
        Filtros = new[] { "todos", "favoritos", "faltando" }.Concat(CatalogoApps.Categorias)
            .Select(f => new FiltroApps(f, f switch
            {
                "todos" => Loc.T("Apps.Filtro.Todos"),
                "favoritos" => Loc.T("Apps.Filtro.Favoritos"),
                "faltando" => Loc.T("Apps.Filtro.Faltando"),
                _ => Loc.T("Apps.Cat." + f),
            })).ToList();
        Atualizar();
        _ = DetectarInstalados();
    }

    public IReadOnlyList<AppItemViewModel> Itens { get; }
    public IReadOnlyList<FiltroApps> Filtros { get; }
    public ObservableCollection<SecaoApps> Secoes { get; } = [];

    [ObservableProperty] private string _busca = "";
    [ObservableProperty] private string _filtro = "todos";
    [ObservableProperty] private string _resumo = "";
    [ObservableProperty] private bool _vazio;
    [ObservableProperty] private bool _detectando;

    partial void OnBuscaChanged(string value) => Atualizar();
    partial void OnFiltroChanged(string value) => Atualizar();

    [RelayCommand] private void Filtrar(FiltroApps f) { Busca = ""; Filtro = f.Valor; }

    private static string Normalizar(string s) =>
        new string(s.Normalize(System.Text.NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

    private void Atualizar()
    {
        var b = Normalizar(Busca.Trim());
        IEnumerable<AppItemViewModel> lista = Itens;
        // A busca procura em todas as categorias, como na página original.
        if (b.Length > 0) lista = lista.Where(a => Normalizar(a.Nome + " " + a.Nota + " " + Loc.T("Apps.Cat." + a.Categoria)).Contains(b));
        else lista = Filtro switch
        {
            "todos" => lista,
            "favoritos" => lista.Where(a => a.Favorito),
            "faltando" => lista.Where(a => !a.Instalado),
            var cat => lista.Where(a => a.Categoria == cat),
        };
        foreach (var f in Filtros) f.Selecionado = b.Length == 0 && f.Valor == Filtro;
        var l = lista.ToList();
        Secoes.Clear();
        foreach (var cat in CatalogoApps.Categorias)
        {
            var itens = l.Where(a => a.Categoria == cat).ToList();
            if (itens.Count > 0) Secoes.Add(new SecaoApps(Loc.T("Apps.Cat." + cat), itens.Count, itens));
        }
        Vazio = Secoes.Count == 0;
        int inst = Itens.Count(a => a.Instalado);
        Resumo = Loc.F("Apps.Resumo", inst, Itens.Count, Itens.Count(a => a.Visitado));
    }

    /// <summary>Lê os programas instalados (em segundo plano) e marca os cartões.</summary>
    [RelayCommand]
    private async Task DetectarInstalados()
    {
        Detectando = true;
        var nomes = await Task.Run(CatalogoApps.ProgramasInstalados);
        var encontrados = Itens.ToDictionary(a => a, a => CatalogoApps.Encontrar(a.App, nomes));
        foreach (var (a, p) in encontrados) a.Instalado = p is not null;
        Detectando = false;
        Atualizar();
        // Ícones: em paralelo (no máximo 6 por vez), sem travar a página.
        using var limite = new SemaphoreSlim(6);
        await Task.WhenAll(Itens.Where(a => a.Icone is null).Select(async a =>
        {
            await limite.WaitAsync();
            try { a.Icone = await IconesApps.Obter(a.App, encontrados[a]?.Icone); }
            finally { limite.Release(); }
        }));
    }

    [RelayCommand]
    private void Abrir(AppItemViewModel a)
    {
        if (!a.App.Url.StartsWith("https://", StringComparison.Ordinal)) return;
        Process.Start(new ProcessStartInfo(a.App.Url) { UseShellExecute = true });
        CatalogoApps.MarcarVisitado(a.Nome);
        a.Visitado = true;
        Atividade.Registrar($"Apps: abriu {a.Nome}");
        Atualizar();
    }

    /// <summary>Instala pelo winget numa janela visível (o usuário acompanha e pode cancelar).</summary>
    [RelayCommand]
    private void Instalar(AppItemViewModel a)
    {
        if (a.App.Winget is not { } id || !CatalogoApps.TemWinget()) return;
        Process.Start(new ProcessStartInfo("cmd.exe", $"/k winget install --id {id} -e --source winget") { UseShellExecute = true });
        CatalogoApps.MarcarVisitado(a.Nome);
        a.Visitado = true;
        Atividade.Registrar($"Apps: winget {id}");
    }

    [RelayCommand]
    private void Favoritar(AppItemViewModel a)
    {
        a.Favorito = !a.Favorito;
        CatalogoApps.DefinirFavorito(a.Nome, a.Favorito);
        if (Filtro == "favoritos") Atualizar();
    }

    [RelayCommand]
    private void LimparVisitados()
    {
        CatalogoApps.LimparVisitados();
        foreach (var a in Itens) a.Visitado = false;
        Atualizar();
    }
}
