using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using Layerfold.Core;
using Layerfold.Modules.Animado;

namespace Layerfold.App.Servicos;

/// <summary>Um gênero da biblioteca e de onde ele vem.</summary>
public sealed record GeneroPapel(string Id, string ChaveTexto, string Fonte, string Consulta, bool Video = false);

/// <summary>Um item encontrado online (foto ou vídeo), com crédito.</summary>
public sealed record ItemOnline(string Id, string Titulo, string Miniatura, string Download, string Autor, string Licenca, string Pagina, int Largura, int Altura, bool Video);

/// <summary>
/// Biblioteca de papéis de parede livres, sem chave de API:
/// - Wikimedia Commons: "Featured pictures" por gênero (licenças livres; autor e licença vêm da própria API).
///   Só entram fotos horizontais com 3840 px ou mais; o download é a versão de 3840 px (4K).
/// - NASA Image and Video Library: fotos e vídeos do espaço (em geral, domínio público).
/// Só é usada quando a pessoa abre a biblioteca; o que é baixado fica em AppData\Layerfold\papeis.
/// </summary>
public static class BibliotecaOnline
{
    private static readonly HttpClient Http = CriarHttp();

    private static HttpClient CriarHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        // A Wikimedia pede um User-Agent que identifique o app (sem dados pessoais).
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Layerfold/0.4 (+https://github.com/layerfold/layerfold)");
        return h;
    }

    public static readonly IReadOnlyList<GeneroPapel> Generos =
    [
        new("paisagens", "Bib.Genero.Paisagens", "commons", "Featured_pictures_of_landscapes"),
        new("espaco", "Bib.Genero.Espaco", "commons", "Featured_pictures_of_astronomy"),
        new("animais", "Bib.Genero.Animais", "commons", "Featured_pictures_of_animals"),
        new("arquitetura", "Bib.Genero.Arquitetura", "commons", "Featured_pictures_of_architecture"),
        new("plantas", "Bib.Genero.Plantas", "commons", "Featured_pictures_of_plants"),
        new("nasa", "Bib.Genero.Nasa", "nasa", "hubble galaxy nebula"),
        new("nasa-video", "Bib.Genero.NasaVideo", "nasa", "hubble", Video: true),
    ];

    /// <summary>Busca uma página do gênero. <paramref name="continuar"/> vem da página anterior (null na primeira).</summary>
    public static async Task<(List<ItemOnline> Itens, string? Continuar)> Buscar(GeneroPapel g, string? continuar)
        => g.Fonte == "commons" ? await Commons(g, continuar) : await Nasa(g, continuar);

    // ------------------------------------------------------------------ Wikimedia Commons

    private static async Task<(List<ItemOnline>, string?)> Commons(GeneroPapel g, string? continuar)
    {
        // Busca com deepcat (entra nas subcategorias) e filew (só 4K ou mais).
        var busca = $"deepcat:\"{g.Consulta}\" filew:>3839";
        var url = "https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=40" +
                  "&gsrsearch=" + Uri.EscapeDataString(busca) + "&prop=imageinfo&iiprop=url|size|extmetadata" +
                  "&iiextmetadatafilter=LicenseShortName|Artist|ObjectName&iiurlwidth=480" +
                  (continuar is null ? "" : "&gsroffset=" + Uri.EscapeDataString(continuar));
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        var itens = new List<ItemOnline>();
        if (doc.RootElement.TryGetProperty("query", out var q) && q.TryGetProperty("pages", out var paginas))
            foreach (var p in paginas.EnumerateObject())
            {
                if (!p.Value.TryGetProperty("imageinfo", out var ii) || ii.GetArrayLength() == 0) continue;
                var info = ii[0];
                int w = info.GetProperty("width").GetInt32(), h = info.GetProperty("height").GetInt32();
                if (w < 3840 || w < h * 1.2) continue; // 4K e horizontal
                var thumb = info.GetProperty("thumburl").GetString() ?? "";
                // A URL da miniatura tem "/480px-": a de 3840 px é a mesma com outro número.
                var download = Regex.Replace(thumb, @"/\d+px-", "/3840px-");
                string Meta(string k) => info.TryGetProperty("extmetadata", out var em) && em.TryGetProperty(k, out var v) ? SemHtml(v.GetProperty("value").GetString()) : "";
                var titulo = Curto(Meta("ObjectName"), 90, false);
                if (titulo.Length == 0) titulo = Path.GetFileNameWithoutExtension(p.Value.GetProperty("title").GetString()!.Replace("File:", ""));
                itens.Add(new ItemOnline("commons-" + p.Name, titulo, thumb, download, Curto(Meta("Artist"), 60), Curto(Meta("LicenseShortName"), 40, false),
                    info.GetProperty("descriptionurl").GetString() ?? "", w, h, false));
            }
        string? prox = doc.RootElement.TryGetProperty("continue", out var c) && c.TryGetProperty("gsroffset", out var off) ? off.ToString() : null;
        return (itens, prox);
    }

    // ------------------------------------------------------------------ NASA

    private static async Task<(List<ItemOnline>, string?)> Nasa(GeneroPapel g, string? continuar)
    {
        int pagina = int.TryParse(continuar, out var n) ? n : 1;
        var url = $"https://images-api.nasa.gov/search?q={Uri.EscapeDataString(g.Consulta)}&media_type={(g.Video ? "video" : "image")}&page={pagina}&page_size=24";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        var itens = new List<ItemOnline>();
        foreach (var it in doc.RootElement.GetProperty("collection").GetProperty("items").EnumerateArray())
        {
            if (!it.TryGetProperty("data", out var data) || data.GetArrayLength() == 0) continue;
            var d = data[0];
            var id = d.GetProperty("nasa_id").GetString() ?? "";
            var thumb = it.TryGetProperty("links", out var links) && links.GetArrayLength() > 0 ? links[0].GetProperty("href").GetString() ?? "" : "";
            if (thumb.Length == 0) continue;
            string centro = d.TryGetProperty("center", out var ce) ? ce.GetString() ?? "" : "";
            itens.Add(new ItemOnline("nasa-" + id, d.GetProperty("title").GetString() ?? id, thumb, id,
                "NASA" + (centro.Length > 0 ? " / " + centro : ""), "Domínio público (NASA)", $"https://images.nasa.gov/details/{Uri.EscapeDataString(id)}", 0, 0, g.Video));
        }
        return (itens, itens.Count > 0 ? (pagina + 1).ToString() : null);
    }

    /// <summary>NASA: escolhe o arquivo do item (foto original/grande, ou vídeo "large").</summary>
    private static async Task<string> UrlNasa(string nasaId, bool video)
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://images-api.nasa.gov/asset/{Uri.EscapeDataString(nasaId)}"));
        var hrefs = doc.RootElement.GetProperty("collection").GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("href").GetString() ?? "").ToList();
        string[] preferidos = video ? ["~large.mp4", "~medium.mp4", "~orig.mp4", ".mp4"] : ["~orig.jpg", "~large.jpg", ".jpg", ".png"];
        foreach (var p in preferidos)
            if (hrefs.FirstOrDefault(h => h.EndsWith(p, StringComparison.OrdinalIgnoreCase)) is { } h) return h.Replace("http://", "https://");
        throw new InvalidDataException("Arquivo não encontrado na NASA.");
    }

    // ------------------------------------------------------------------ download e miniaturas

    /// <summary>Baixa o item para a biblioteca local (com crédito) e devolve o item guardado.</summary>
    public static async Task<ItemPapel> Baixar(ItemOnline i, IProgress<double>? progresso = null)
    {
        var url = i.Download.StartsWith("http") ? i.Download : await UrlNasa(i.Download, i.Video);
        var ext = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant();
        if (ext.Length is 0 or > 5) ext = i.Video ? ".mp4" : ".jpg";
        var tipo = i.Video ? TipoPapel.Animado : TipoPapel.Foto;
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? 0;
        var temp = Path.GetTempFileName();
        try
        {
            await using (var src = await resp.Content.ReadAsStreamAsync())
            await using (var dst = File.Create(temp))
            {
                var buf = new byte[81920]; long lido = 0; int n;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n));
                    lido += n;
                    if (total > 0) progresso?.Report(lido / (double)total);
                }
            }
            return BibliotecaPapeis.Guardar(tipo, i.Titulo, ext, i.Autor, i.Licenca, i.Pagina, destino => File.Copy(temp, destino, true));
        }
        finally { File.Delete(temp); }
    }

    private static string PastaMiniaturas => Path.Combine(Caminhos.Raiz, "papeis", "miniaturas");

    /// <summary>Miniatura (com cache em disco).</summary>
    public static async Task<BitmapImage?> Miniatura(ItemOnline i)
    {
        try
        {
            Directory.CreateDirectory(PastaMiniaturas);
            var arq = Path.Combine(PastaMiniaturas, Regex.Replace(i.Id, @"[^\w\-]", "_") + ".jpg");
            if (!File.Exists(arq)) await File.WriteAllBytesAsync(arq, await Http.GetByteArrayAsync(i.Miniatura));
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 360;
            img.UriSource = new Uri(arq);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or NotSupportedException) { return null; }
    }

    private static string SemHtml(string? s) => Regex.Replace(Regex.Replace(s ?? "", "<[^>]+>", ""), @"\s+", " ").Trim();

    /// <summary>
    /// Alguns autores da Commons põem um parágrafo inteiro no campo de autor (pedidos de contato, regras de uso).
    /// Fica só o começo (até o primeiro ponto, vírgula longa ou o limite), com reticências.
    /// </summary>
    private static string Curto(string s, int max, bool cortarFrase = true)
    {
        int corte = !cortarFrase || s.Length <= 3 ? -1 : s.IndexOfAny(['.', ';', '('], 3);
        if (corte > 0 && corte < max) s = s[..corte].TrimEnd();
        return s.Length <= max ? s : s[..max].TrimEnd() + "…";
    }
}
