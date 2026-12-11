using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Layerfold.Core;
using Layerfold.Interop;

namespace Layerfold.Modules.Cursor;

/// <summary>Um tema de cursor importado pelo usuário (fica em AppData\Layerfold\cursores\importados\&lt;id&gt;).</summary>
public sealed record TemaImportado(string Id, string Nome, Dictionary<string, string> Arquivos)
{
    /// <summary>Valor gravado na configuração do módulo ("importado:&lt;id&gt;").</summary>
    public string Valor => "importado:" + Id;
}

/// <summary>
/// Importa temas de cursor baixados da internet: .zip, pasta com install.inf, ou arquivos .cur/.ani soltos.
/// Só arquivos de cursor com cabeçalho válido são copiados; nada é executado.
/// </summary>
public static partial class ImportadorCursores
{
    private const long LimiteZip = 30 * 1024 * 1024;
    public static string Pasta => Path.Combine(Caminhos.Cursores, "importados");

    /// <summary>Ordem dos cursores na linha [Scheme.Reg] de um install.inf (padrão do Windows).</summary>
    private static readonly string[] OrdemInf =
        ["Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand"];

    /// <summary>Palavras nos nomes de arquivo → cursor (para pacotes sem install.inf). A ordem importa.</summary>
    private static readonly (string Cursor, string[] Palavras)[] Pistas =
    [
        ("AppStarting", ["working", "appstarting", "background", "progress", "segundo"]),
        ("Wait", ["busy", "wait", "ocupado", "loading"]),
        ("Help", ["help", "ajuda", "question"]),
        ("Crosshair", ["precision", "cross", "precisao"]),
        ("IBeam", ["text", "beam", "texto", "ibeam"]),
        ("NWPen", ["handwriting", "pen", "write", "caneta"]),
        ("No", ["unavailable", "unavail", "no", "not"]),
        ("SizeNWSE", ["dgn1", "nwse", "diagonal1", "diag1"]),
        ("SizeNESW", ["dgn2", "nesw", "diagonal2", "diag2"]),
        ("SizeNS", ["vert", "ns", "vertical"]),
        ("SizeWE", ["horz", "we", "horizontal"]),
        ("SizeAll", ["move", "sizeall", "all"]),
        ("UpArrow", ["alternate", "up", "uparrow"]),
        ("Hand", ["link", "hand", "mao", "person"]),
        ("Arrow", ["normal", "arrow", "pointer", "default", "seta", "cursor"]),
    ];

    public static List<TemaImportado> Listar()
    {
        var lista = new List<TemaImportado>();
        if (!Directory.Exists(Pasta)) return lista;
        foreach (var d in Directory.GetDirectories(Pasta))
        {
            try
            {
                var t = JsonSerializer.Deserialize<TemaImportado>(File.ReadAllText(Path.Combine(d, "tema.json")));
                if (t is not null && t.Arquivos.Count > 0) lista.Add(t);
            }
            catch (Exception ex) when (ex is IOException or JsonException) { }
        }
        return lista.OrderBy(t => t.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static TemaImportado? Obter(string valor) =>
        valor.StartsWith("importado:") ? Listar().FirstOrDefault(t => t.Valor == valor) : null;

    public static void Remover(TemaImportado t)
    {
        var d = Path.Combine(Pasta, t.Id);
        if (Directory.Exists(d)) Directory.Delete(d, true);
    }

    /// <summary>Importa a partir de um .zip, um .inf, ou um conjunto de arquivos .cur/.ani.</summary>
    /// <exception cref="InvalidDataException">Nada aproveitável no que foi escolhido.</exception>
    /// <param name="pastaBase">Onde guardar (padrão: importados). Pacotes embutidos usam outra pasta.</param>
    /// <param name="idFixo">Id fixo (pacotes embutidos); sem ele, o id vem do nome e não sobrescreve.</param>
    public static TemaImportado Importar(IReadOnlyList<string> caminhos, string? pastaBase = null, string? idFixo = null, string? nomeFixo = null)
    {
        string? temp = null;
        try
        {
            string origem;
            string? nome = null;
            if (caminhos.Count == 1 && caminhos[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var zip = new FileInfo(caminhos[0]);
                using (var arq = ZipFile.OpenRead(zip.FullName))
                    if (arq.Entries.Sum(e => e.Length) > LimiteZip) throw new InvalidDataException("O arquivo .zip é grande demais para um tema de cursor.");
                temp = Path.Combine(Path.GetTempPath(), "layerfold-import-" + Guid.NewGuid().ToString("N")[..8]);
                ZipFile.ExtractToDirectory(zip.FullName, temp, overwriteFiles: true); // bloqueia caminhos que escapam da pasta; tolera nomes repetidos
                origem = temp;
                nome = Path.GetFileNameWithoutExtension(zip.Name);
            }
            else if (caminhos.Count == 1 && caminhos[0].EndsWith(".inf", StringComparison.OrdinalIgnoreCase))
            {
                origem = Path.GetDirectoryName(caminhos[0])!;
            }
            else
            {
                origem = "";
            }

            Dictionary<string, string> mapa; // cursor → caminho de origem
            if (origem != "")
            {
                var inf = Directory.EnumerateFiles(origem, "*.inf", SearchOption.AllDirectories).FirstOrDefault();
                var crs = Directory.EnumerateFiles(origem, "*.crs", SearchOption.AllDirectories).FirstOrDefault();
                var cursores = Directory.EnumerateFiles(origem, "*.*", SearchOption.AllDirectories).Where(EhCursor).ToList();
                // Ordem de confiança: install.inf > esquema .crs (RW Designer) > nomes dos arquivos.
                mapa = inf is not null ? LerInf(inf, cursores, ref nome) : crs is not null ? LerCrs(crs, cursores) : new();
                foreach (var (k, v) in PorNome(cursores)) mapa.TryAdd(k, v); // completa o que faltar
                // Sem ponteiro principal: usa o primeiro cursor que sobrou sem papel.
                if (!mapa.ContainsKey("Arrow") && cursores.FirstOrDefault(c => !mapa.ContainsValue(c)) is { } livre) mapa["Arrow"] = livre;
            }
            else
            {
                var cursores = caminhos.Where(EhCursor).ToList();
                mapa = cursores.Count == 1 ? new() { ["Arrow"] = cursores[0] } : PorNome(cursores);
                nome = cursores.Count == 1 ? Path.GetFileNameWithoutExtension(cursores[0]) : Path.GetFileName(Path.GetDirectoryName(cursores.FirstOrDefault() ?? "")) ;
            }
            if (mapa.Count == 0) throw new InvalidDataException("Nenhum arquivo de cursor (.cur ou .ani) válido foi encontrado.");

            nome = nomeFixo ?? (string.IsNullOrWhiteSpace(nome) ? "Tema importado" : nome.Trim());
            var baseDir = pastaBase ?? Pasta;
            var id = idFixo ?? Slug(nome);
            var destino = Path.Combine(baseDir, id);
            if (idFixo is not null) { if (Directory.Exists(destino)) Directory.Delete(destino, true); }
            else for (int i = 2; Directory.Exists(destino); i++) destino = Path.Combine(baseDir, id = Slug(nome) + "-" + i);
            Directory.CreateDirectory(destino);
            var arquivos = new Dictionary<string, string>();
            foreach (var (cursor, caminho) in mapa)
            {
                var alvo = cursor + Path.GetExtension(caminho).ToLowerInvariant();
                File.Copy(caminho, Path.Combine(destino, alvo), true);
                arquivos[cursor] = alvo;
            }
            var tema = new TemaImportado(id, nome, arquivos);
            File.WriteAllText(Path.Combine(destino, "tema.json"), JsonSerializer.Serialize(tema));
            return tema;
        }
        finally
        {
            if (temp is not null) try { Directory.Delete(temp, true); } catch (IOException) { }
        }
    }

    /// <summary>Caminhos absolutos dos arquivos de um tema importado (cursor → arquivo).</summary>
    public static Dictionary<string, string> CaminhosAbsolutos(TemaImportado t, string? pastaBase = null) =>
        t.Arquivos.ToDictionary(kv => kv.Key, kv => Path.Combine(pastaBase ?? Pasta, t.Id, kv.Value));

    /// <summary>Esquema .crs do RW Designer: seções [Papel] com Path=arquivo.</summary>
    private static Dictionary<string, string> LerCrs(string crs, List<string> cursores)
    {
        var mapa = new Dictionary<string, string>();
        var porNome = cursores.GroupBy(c => Path.GetFileName(c), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        string? papel = null;
        foreach (var linha in File.ReadAllLines(crs).Select(l => l.Trim()))
        {
            if (linha.StartsWith('[') && linha.EndsWith(']')) { papel = linha[1..^1]; continue; }
            if (papel is null || !linha.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) continue;
            var arq = Path.GetFileName(linha[5..].Trim().Replace('/', '\\'));
            var oficial = OrdemInf.FirstOrDefault(o => o.Equals(papel, StringComparison.OrdinalIgnoreCase));
            if (oficial is not null && porNome.TryGetValue(arq, out var c)) mapa[oficial] = c;
        }
        return mapa;
    }

    /// <summary>Confere o cabeçalho: .cur = 00 00 02 00; .ani = "RIFF" .... "ACON".</summary>
    private static bool EhCursor(string caminho)
    {
        var ext = Path.GetExtension(caminho).ToLowerInvariant();
        if (ext is not (".cur" or ".ani")) return false;
        try
        {
            var fi = new FileInfo(caminho);
            if (fi.Length < 12 || fi.Length > 4 * 1024 * 1024) return false;
            var h = new byte[12];
            using var fs = fi.OpenRead();
            fs.ReadExactly(h);
            return ext == ".cur"
                ? h[0] == 0 && h[1] == 0 && h[2] == 2 && h[3] == 0
                : Encoding.ASCII.GetString(h, 0, 4) == "RIFF" && Encoding.ASCII.GetString(h, 8, 4) == "ACON";
        }
        catch (IOException) { return false; }
    }

    /// <summary>Lê o install.inf padrão: a linha de [Scheme.Reg] lista os 15 cursores, com variáveis de [Strings].</summary>
    private static Dictionary<string, string> LerInf(string inf, List<string> cursores, ref string? nome)
    {
        var mapa = new Dictionary<string, string>();
        var texto = File.ReadAllText(inf);
        var strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var secao = Regex.Match(texto, @"^\s*\[Strings\](.*?)(^\s*\[|\z)", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.IgnoreCase);
        foreach (Match m in RegexLinhaString().Matches(secao.Groups[1].Value))
            strings[m.Groups[1].Value.Trim()] = m.Groups[2].Value.Trim().Trim('"');
        string Expandir(string s) => Regex.Replace(s, "%([^%]+)%", m => strings.TryGetValue(m.Groups[1].Value, out var v) ? v : "");

        var reg = Regex.Match(texto, @"^\s*\[Scheme\.Reg\](.*?)(^\s*\[|\z)", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var linha = reg.Groups[1].Value.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase));
        if (linha is null) return mapa;
        var aspas = Regex.Matches(linha, "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();
        if (aspas.Count >= 2 && Expandir(aspas[1]) is { Length: > 0 } n) nome = n;
        var lista = Expandir(aspas.LastOrDefault() ?? "").Split(',');
        var porNome = cursores.GroupBy(c => Path.GetFileName(c), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Math.Min(lista.Length, OrdemInf.Length); i++)
        {
            var arq = Path.GetFileName(lista[i].Trim().Replace('/', '\\').Split('\\').Last());
            if (arq.Length > 0 && porNome.TryGetValue(arq, out var caminho)) mapa[OrdemInf[i]] = caminho;
        }
        return mapa;
    }

    private static Dictionary<string, string> PorNome(List<string> cursores)
    {
        var mapa = new Dictionary<string, string>();
        foreach (var c in cursores)
        {
            var n = Regex.Replace(Path.GetFileNameWithoutExtension(c).ToLowerInvariant(), "[^a-z0-9]+", " ");
            var palavras = n.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // "Diagonal Resize 1/2", "dgn1", "diag2": o número diz a direção.
            var junto = n.Replace(" ", "");
            if ((junto.Contains("diagonal") || junto.Contains("dgn") || junto.Contains("diag")) && (junto.EndsWith('1') || junto.EndsWith('2')))
            {
                var dir = junto.EndsWith('1') ? "SizeNWSE" : "SizeNESW";
                if (!mapa.ContainsKey(dir)) { mapa[dir] = c; continue; }
            }
            foreach (var (cursor, pistas) in Pistas)
            {
                if (mapa.ContainsKey(cursor)) continue;
                if (pistas.Any(p => p.Length <= 3 ? palavras.Contains(p) : n.Contains(p))) { mapa[cursor] = c; break; }
            }
        }
        return mapa;
    }

    private static string Slug(string s)
    {
        var n = Regex.Replace(s.Normalize(NormalizationForm.FormD), @"\p{Mn}", "").ToLowerInvariant();
        n = Regex.Replace(n, "[^a-z0-9]+", "-").Trim('-');
        return n.Length == 0 ? "tema" : n[..Math.Min(n.Length, 40)];
    }

    [GeneratedRegex(@"^\s*([^=;\[\r\n]+?)\s*=\s*(.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex RegexLinhaString();
}
