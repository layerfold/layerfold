using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;
using Layerfold.Modules;
using Layerfold.Modules.Animado;
using Layerfold.Modules.Temas;
using Microsoft.Win32;

namespace Layerfold.App.ViewModels;

/// <summary>Aba da página (chip).</summary>
public sealed partial class AbaPapel(string id, string texto) : ObservableObject
{
    public string Id { get; } = id;
    public string Texto { get; } = texto;
    [ObservableProperty] private bool _selecionada;
}

/// <summary>Animação da galeria: tema animado ("anim:…") ou cena ("cena:…").</summary>
public sealed partial class AnimacaoItem(string valor, string nome) : ObservableObject
{
    public string Valor { get; } = valor;
    public string Nome { get; } = nome;
    [ObservableProperty] private ImageSource? _miniatura;
    [ObservableProperty] private bool _ativo;
}

/// <summary>Item da biblioteca online.</summary>
public sealed partial class ItemOnlineViewModel(ItemOnline item) : ObservableObject
{
    public ItemOnline Item { get; } = item;
    public string Titulo => Item.Titulo;
    public string Credito => Item.Autor.Length > 0 ? $"{Item.Autor} · {Item.Licenca}" : Item.Licenca;
    public string Resolucao => Item.Largura > 0 ? $"{Item.Largura}×{Item.Altura}" : (Item.Video ? "Vídeo" : "");
    [ObservableProperty] private ImageSource? _miniatura;
    [ObservableProperty] private string? _progresso;
}

/// <summary>Papel de parede guardado no PC (baixado ou importado).</summary>
public sealed class ItemLocalViewModel(ItemPapel item, TipoPapel tipo)
{
    public ItemPapel Item { get; } = item;
    public TipoPapel Tipo { get; } = tipo;
    public string Nome => Item.Nome;
    public string Credito => Item.Credito.Length > 0 ? Item.Credito + (Item.Licenca.Length > 0 ? " · " + Item.Licenca : "") : "";
    public string TipoTexto => Tipo == TipoPapel.Foto ? Loc.T("Papeis.Foto") : Path.GetExtension(Item.Arquivo).Equals(".gif", StringComparison.OrdinalIgnoreCase) ? "GIF" : Loc.T("Papeis.Video");
}

/// <summary>
/// Página "Papéis de parede": temas animados, fotos 4K e vídeos do espaço (biblioteca online livre) e os
/// arquivos da pessoa. Tudo é aplicado na hora e volta com "Reverter tudo".
/// </summary>
public sealed partial class PapeisViewModel : ObservableObject
{
    private readonly PrincipalViewModel _principal;
    private string? _continuar;

    public PapeisViewModel(PrincipalViewModel principal)
    {
        _principal = principal;
        Abas = [new("animados", Loc.T("Papeis.Aba.Animados")), new("fotos", Loc.T("Papeis.Aba.Fotos")),
                new("videos", Loc.T("Papeis.Aba.Videos")), new("meus", Loc.T("Papeis.Aba.Meus"))];
        Generos = BibliotecaOnline.Generos.Where(g => !g.Video).Select(g => new AbaPapel(g.Id, Loc.T(g.ChaveTexto))).ToList();
        TemasAnimados = CatalogoTemas.Todos.Select(t => new AnimacaoItem("anim:" + t.Id, Loc.T(t.ChaveNome)) { Miniatura = GeradorPapelParede.Desenhar(t, 480, 270) }).ToList();
        Cenas = CenasExtras.Todas.Select(c => new AnimacaoItem("cena:" + c.Id, Loc.T(c.ChaveNome))).ToList();
        _ = CarregarMiniaturasCenas();
        AtualizarAnimadoAtivo();
        Abrir(Abas[0]);
    }

    public IReadOnlyList<AbaPapel> Abas { get; }
    public IReadOnlyList<AbaPapel> Generos { get; }
    public IReadOnlyList<AnimacaoItem> TemasAnimados { get; }
    public IReadOnlyList<AnimacaoItem> Cenas { get; }

    /// <summary>Miniaturas das cenas: desenhadas uma vez em segundo plano e guardadas em disco.</summary>
    private async Task CarregarMiniaturasCenas()
    {
        var pasta = Path.Combine(Layerfold.Core.Caminhos.Temas, "miniaturas");
        foreach (var item in Cenas)
        {
            var cena = CenasExtras.Obter(item.Valor[5..])!;
            try
            {
                var arq = await Task.Run(() => FotoCena.Gerar(cena, 480, 270, pasta));
                var img = new System.Windows.Media.Imaging.BitmapImage();
                img.BeginInit(); img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; img.UriSource = new Uri(arq); img.EndInit(); img.Freeze();
                item.Miniatura = img;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
    public ObservableCollection<ItemOnlineViewModel> Online { get; } = [];
    public ObservableCollection<ItemLocalViewModel> Locais { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmAnimados), nameof(EmOnline), nameof(EmFotos), nameof(EmMeus))]
    private string _abaAtual = "animados";
    public bool EmAnimados => AbaAtual == "animados";
    public bool EmOnline => AbaAtual is "fotos" or "videos";
    public bool EmFotos => AbaAtual == "fotos";
    public bool EmMeus => AbaAtual == "meus";
    [ObservableProperty] private bool _carregando;
    [ObservableProperty] private bool _temMais;
    [ObservableProperty] private string? _erro;
    [ObservableProperty] private bool _animadoLigado;
    private GeneroPapel _genero = BibliotecaOnline.Generos[0];

    [RelayCommand]
    private void Abrir(AbaPapel aba)
    {
        foreach (var a in Abas) a.Selecionada = a == aba;
        AbaAtual = aba.Id;
        if (aba.Id == "fotos") EscolherGenero(Generos.First(g => g.Id == (_genero.Video ? Generos[0].Id : _genero.Id)));
        else if (aba.Id == "videos") { _genero = BibliotecaOnline.Generos.First(g => g.Video); _ = Carregar(true); }
        else if (aba.Id == "meus") AtualizarLocais();
    }

    [RelayCommand]
    private void EscolherGenero(AbaPapel g)
    {
        foreach (var x in Generos) x.Selecionada = x == g;
        _genero = BibliotecaOnline.Generos.First(x => x.Id == g.Id);
        _ = Carregar(true);
    }

    [RelayCommand]
    private Task CarregarMais() => Carregar(false);

    private async Task Carregar(bool doZero)
    {
        if (Carregando) return;
        if (doZero) { Online.Clear(); _continuar = null; }
        Carregando = true; Erro = null;
        try
        {
            // Algumas páginas da Commons não têm nenhuma foto 4K horizontal: busca mais até achar algumas.
            int tentativas = 0;
            do
            {
                var (itens, prox) = await BibliotecaOnline.Buscar(_genero, _continuar);
                _continuar = prox;
                foreach (var i in itens)
                {
                    var vm = new ItemOnlineViewModel(i);
                    Online.Add(vm);
                    _ = CarregarMiniatura(vm);
                }
            } while (Online.Count < 12 && _continuar is not null && ++tentativas < 6);
            TemMais = _continuar is not null;
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidDataException)
        {
            Erro = Loc.T("Papeis.SemInternet");
        }
        finally { Carregando = false; }
    }

    private static async Task CarregarMiniatura(ItemOnlineViewModel vm) => vm.Miniatura = await BibliotecaOnline.Miniatura(vm.Item);

    // ------------------------------------------------------------------ ações

    [RelayCommand]
    private async Task Animar(AnimacaoItem t)
    {
        await _principal.AplicarAjuste((IdsModulo.PapelAnimado, true, [("conteudo", t.Valor)]));
        AtualizarAnimadoAtivo();
    }

    [RelayCommand]
    private async Task PararAnimacao()
    {
        await _principal.AplicarAjuste((IdsModulo.PapelAnimado, false, []));
        AtualizarAnimadoAtivo();
    }

    /// <summary>Baixa (se preciso) e aplica: foto como papel de parede; vídeo como papel animado.</summary>
    [RelayCommand]
    private async Task Usar(ItemOnlineViewModel vm)
    {
        if (vm.Progresso is not null) return;
        vm.Progresso = "0%";
        try
        {
            var item = await BibliotecaOnline.Baixar(vm.Item, new Progress<double>(p => vm.Progresso = $"{p * 100:0}%"));
            Atividade.Registrar($"Papel de parede baixado: {vm.Item.Id}");
            await AplicarLocal(new ItemLocalViewModel(item, vm.Item.Video ? TipoPapel.Animado : TipoPapel.Foto));
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            _principal.Avisar(Loc.F("Toast.Erro", Loc.T("Papeis.SemInternet")), TipoAviso.Erro);
        }
        finally { vm.Progresso = null; }
    }

    [RelayCommand]
    private async Task AplicarLocal(ItemLocalViewModel l)
    {
        if (l.Tipo == TipoPapel.Foto)
            // Foto: papel de parede comum; a animação (se houver) sai para a foto aparecer.
            await _principal.AplicarAjuste((IdsModulo.Papel, true, [("tema", "foto:" + l.Item.Id)]), (IdsModulo.PapelAnimado, false, []));
        else
            await _principal.AplicarAjuste((IdsModulo.PapelAnimado, true, [("conteudo", "midia:" + l.Item.Id)]));
        AtualizarAnimadoAtivo();
        AtualizarLocais();
    }

    [RelayCommand]
    private void Remover(ItemLocalViewModel l)
    {
        BibliotecaPapeis.Remover(l.Tipo, l.Item);
        AtualizarLocais();
    }

    [RelayCommand]
    private async Task Importar()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Papeis.Filtro"), Multiselect = false, Title = Loc.T("Papeis.Importar") };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            var tipo = BibliotecaPapeis.ExtensoesFoto.Contains(ext) ? TipoPapel.Foto : TipoPapel.Animado;
            var item = await Task.Run(() => BibliotecaPapeis.Importar(tipo, dlg.FileName, Loc.T("Papeis.SeuArquivo")));
            await AplicarLocal(new ItemLocalViewModel(item, tipo));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _principal.Avisar(Loc.F("Toast.Erro", ex.Message), TipoAviso.Erro);
        }
    }

    [RelayCommand]
    private static void AbrirPagina(ItemOnlineViewModel vm)
    {
        if (vm.Item.Pagina.StartsWith("https://")) Process.Start(new ProcessStartInfo(vm.Item.Pagina) { UseShellExecute = true });
    }

    private void AtualizarLocais()
    {
        Locais.Clear();
        foreach (var i in BibliotecaPapeis.Listar(TipoPapel.Animado)) Locais.Add(new ItemLocalViewModel(i, TipoPapel.Animado));
        foreach (var i in BibliotecaPapeis.Listar(TipoPapel.Foto)) Locais.Add(new ItemLocalViewModel(i, TipoPapel.Foto));
    }

    private void AtualizarAnimadoAtivo()
    {
        var e = _principal.EstadoAplicadoModulo(IdsModulo.PapelAnimado);
        AnimadoLigado = e.Ativo;
        var atual = e.Ativo ? e.Texto("conteudo", "") : "";
        foreach (var t in TemasAnimados.Concat(Cenas)) t.Ativo = atual == t.Valor;
    }
}
