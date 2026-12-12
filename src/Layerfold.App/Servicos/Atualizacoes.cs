using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace Layerfold.App.Servicos;

/// <summary>Versão publicada no GitHub.</summary>
public sealed record Lancamento(Version Versao, string Tag, string Pagina, string Notas, DateTime Data);

/// <summary>
/// Procura versões novas na página de lançamentos do projeto no GitHub (API pública, sem conta e sem chave).
/// Só consulta e avisa: nunca baixa nem instala nada sozinho. Nenhum dado da pessoa é enviado.
/// </summary>
public static class Atualizacoes
{
    private const string Api = "https://api.github.com/repos/layerfold/layerfold/releases/latest";
    public const string PaginaLancamentos = "https://github.com/layerfold/layerfold/releases/latest";

    public static Version Atual { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
    public static string AtualTexto => $"{Atual.Major}.{Atual.Minor}.{Atual.Build}";

    private static readonly HttpClient Http = CriarCliente();

    private static HttpClient CriarCliente()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd($"Layerfold/{AtualTexto} (+https://github.com/layerfold/layerfold)");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// <summary>Última versão publicada (null se não houver nenhuma).</summary>
    public static async Task<Lancamento?> Ultima(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(Api, ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var r = doc.RootElement;
        var tag = r.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V').Split('-')[0], out var v)) return null;
        var pagina = r.TryGetProperty("html_url", out var u) ? u.GetString() ?? PaginaLancamentos : PaginaLancamentos;
        if (!pagina.StartsWith("https://github.com/layerfold/", StringComparison.OrdinalIgnoreCase)) pagina = PaginaLancamentos;
        var notas = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        var data = r.TryGetProperty("published_at", out var d) && d.TryGetDateTime(out var dt) ? dt : DateTime.MinValue;
        // As notas do lançamento só explicam como baixar; as novidades estão no CHANGELOG do repositório.
        try { if (await Novidades(v, ct) is { Length: > 0 } n) notas = n; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
        return new Lancamento(Normalizar(v), tag, pagina, notas, data);
    }

    /// <summary>Seção "## [x.y.z]" do CHANGELOG (só as linhas de item).</summary>
    private static async Task<string?> Novidades(Version v, CancellationToken ct)
    {
        var texto = await Http.GetStringAsync("https://raw.githubusercontent.com/layerfold/layerfold/main/CHANGELOG.md", ct);
        var linhas = texto.Replace("\r", "").Split('\n');
        int i = Array.FindIndex(linhas, l => l.StartsWith($"## [{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}]"));
        if (i < 0) return null;
        var itens = linhas.Skip(i + 1).TakeWhile(l => !l.StartsWith("## ")).Where(l => l.TrimStart().StartsWith("- ")).ToList();
        return itens.Count == 0 ? null : string.Join("\n", itens);
    }

    /// <summary>A versão publicada é mais nova que esta?</summary>
    public static bool EhNova(Lancamento l) => l.Versao > Normalizar(Atual);

    private static Version Normalizar(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <summary>Primeiras linhas das notas, sem marcação, para mostrar no painel.</summary>
    public static string Resumo(string notas, int linhas = 5) =>
        string.Join("\n", notas.Replace("\r", "").Split('\n')
            .Select(l => l.Trim().TrimStart('#', '-', '*', ' ').Replace("**", "").Replace("`", ""))
            .Where(l => l.Length > 0).Take(linhas).Select(l => "• " + l));
}
