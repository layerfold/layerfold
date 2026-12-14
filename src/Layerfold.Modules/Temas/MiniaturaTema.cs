using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Layerfold.Core;

namespace Layerfold.Modules.Temas;

/// <summary>
/// Miniaturas dos temas (960×540) com cache em disco: desenhadas uma vez (normalmente em segundo plano, pelo
/// <see cref="PreparoTemas"/>) e depois só decodificadas do PNG, o que é bem mais rápido que redesenhar.
/// Usadas no Início, em Temas, em Papéis de parede e na pré-visualização.
/// </summary>
public static class MiniaturaTema
{
    public const int Largura = 960, Altura = 540;
    private const string Versao = "v1"; // muda quando o desenho dos temas mudar
    private static readonly Dictionary<string, ImageSource> Memoria = new();
    private static readonly Dictionary<string, IReadOnlyList<ImageSource>> Icones = new();

    public static string Arquivo(Tema t) => Path.Combine(Caminhos.Temas, "miniaturas", $"tema-{t.Id}-{Largura}-{Versao}.png");

    /// <summary>Gera o PNG se faltar (qualquer thread).</summary>
    public static void Gerar(Tema t)
    {
        var a = Arquivo(t);
        if (File.Exists(a)) return;
        var png = Arquivos.EmSta(() => Arquivos.Png(GeradorPapelParede.Desenhar(t, Largura, Altura)));
        Gravar(a, png);
    }

    /// <summary>Miniatura pronta para a interface (thread da interface).</summary>
    public static ImageSource Obter(Tema t)
    {
        if (Memoria.TryGetValue(t.Id, out var img)) return img;
        var a = Arquivo(t);
        if (File.Exists(a))
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(a); bi.EndInit(); bi.Freeze();
                return Memoria[t.Id] = bi;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException) { }
        }
        // Primeira vez sem o preparo pronto: desenha agora e grava o PNG para as próximas aberturas.
        var b = GeradorPapelParede.Desenhar(t, Largura, Altura);
        var bytes = Arquivos.Png(b);
        Task.Run(() => Gravar(a, bytes));
        return Memoria[t.Id] = b;
    }

    /// <summary>Os quatro primeiros ícones da área de trabalho do tema (desenhados uma vez por sessão).</summary>
    public static IReadOnlyList<ImageSource> IconesDoTema(Tema t)
    {
        if (!Icones.TryGetValue(t.Id, out var l))
            Icones[t.Id] = l = GeradorIcones.Nomes.Take(4).Select(n => (ImageSource)Arquivos.Rasterizar(GeradorIcones.Desenhar(t, n, 48), 48, 48)).ToList();
        return l;
    }

    private static void Gravar(string a, byte[] png)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(a)!);
            var temp = a + ".tmp";
            File.WriteAllBytes(temp, png);
            File.Move(temp, a, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
