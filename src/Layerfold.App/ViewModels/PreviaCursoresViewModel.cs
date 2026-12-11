using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;
using Layerfold.Modules.Cursor;

namespace Layerfold.App.ViewModels;

/// <summary>Um tema na galeria de cursores: nome e o ponteiro principal.</summary>
public sealed partial class TemaCursorItem(string valor, string nome, ImageSource? seta) : ObservableObject
{
    public string Valor { get; } = valor;
    public string Nome { get; } = nome;
    public ImageSource? Seta { get; } = seta;
    public string Dica { get; init; } = nome;
    [ObservableProperty] private bool _selecionado;
}

/// <summary>Um ponteiro do tema escolhido (normal, ocupado, texto…).</summary>
public sealed record PonteiroCursor(string Rotulo, ImageSource? Imagem);

/// <summary>
/// Prévia visual do módulo Tema de cursor: galeria clicável de todos os temas (Layerfold, pacotes incluídos,
/// importados) e os ponteiros principais do tema escolhido. Só lê imagens; não muda o sistema.
/// </summary>
public sealed partial class PreviaCursoresViewModel : ObservableObject
{
    /// <summary>Ponteiros mostrados (os mais vistos no dia a dia).</summary>
    private static readonly string[] Papeis = ["Arrow", "Help", "AppStarting", "Wait", "IBeam", "Hand", "No", "SizeAll"];
    private static readonly Dictionary<string, Dictionary<string, ImageSource?>> Cache = new();

    private readonly SelecaoViewModel _selecao;

    public PreviaCursoresViewModel(SelecaoViewModel selecao)
    {
        _selecao = selecao;
        // Na miniatura vai só o nome (o autor fica na dica, que mostra o texto completo).
        Temas = selecao.Opcoes.Select(o => new TemaCursorItem(o.Valor, o.Texto.Split(" · ")[0].TrimEnd(' ', '⇣'), Imagens(o.Valor).GetValueOrDefault("Arrow")) { Dica = o.Texto }).ToList();
        selecao.PropertyChanged += AoMudar;
        Atualizar();
    }

    public IReadOnlyList<TemaCursorItem> Temas { get; }
    [ObservableProperty] private IReadOnlyList<PonteiroCursor> _ponteiros = [];

    [RelayCommand]
    private void Escolher(TemaCursorItem item)
    {
        if (_selecao.Opcoes.FirstOrDefault(o => o.Valor == item.Valor) is { } o) _selecao.Selecionada = o;
    }

    private void AoMudar(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelecaoViewModel.Selecionada)) Atualizar();
    }

    private void Atualizar()
    {
        var atual = _selecao.Selecionada.Valor;
        foreach (var t in Temas) t.Selecionado = t.Valor == atual;
        var imgs = Imagens(atual);
        Ponteiros = Papeis.Select(p => new PonteiroCursor(Loc.T("Cursor.Papel." + p), imgs.GetValueOrDefault(p))).ToList();
    }

    /// <summary>Imagens dos ponteiros de um tema (nativo: desenhado em memória; pacote/importado: lido do arquivo).</summary>
    private static Dictionary<string, ImageSource?> Imagens(string valor)
    {
        if (Cache.TryGetValue(valor, out var c)) return c;
        var r = new Dictionary<string, ImageSource?>();
        try
        {
            if (GeradorCursores.Temas.Contains(valor))
            {
                foreach (var (nome, img) in GeradorCursores.DesenharTema(valor, 32))
                {
                    var b = BitmapSource.Create(img.Tamanho, img.Tamanho, 96, 96, PixelFormats.Pbgra32, null, img.Bgra, img.Tamanho * 4);
                    b.Freeze();
                    r[nome] = b;
                }
            }
            else
            {
                Dictionary<string, string>? arquivos = null;
                if (PacotesCursor.DoValor(valor) is { } p) arquivos = PacotesCursor.Arquivos(p);
                else if (ImportadorCursores.Obter(valor) is { } t) arquivos = ImportadorCursores.CaminhosAbsolutos(t);
                foreach (var (nome, arq) in arquivos ?? [])
                    r[nome] = Servicos.ImagemCursor.Carregar(arq)?.Imagem;
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException) { }
        Cache[valor] = r;
        return r;
    }
}
