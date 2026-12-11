using System.IO;
using System.Text.Json;
using Layerfold.Core;

namespace Layerfold.Modules.Cursor;

/// <summary>Um pacote de cursores de terceiros que acompanha o app (licença livre, com crédito no NOTICE.md).</summary>
public sealed record PacoteCursor(string Id, string Nome, string Autor, string Licenca, string Url)
{
    public string Valor => "pacote:" + Id;
}

/// <summary>
/// Pacotes de cursores incluídos no Layerfold (embutidos no executável). Só entram pacotes com licença que
/// permite redistribuição (CC BY ou domínio público). Na primeira vez são extraídos para AppData.
/// </summary>
public static class PacotesCursor
{
    public static readonly IReadOnlyList<PacoteCursor> Todos =
    [
        new("mechtafork-clear-light", "MechtaFork Clear Light", "MechtaFork", "CC BY 4.0", "https://www.rw-designer.com/cursor-set/mechtafork-clear-light"),
        new("mechtafork-clear-light-plain", "MechtaFork Clear Light Plain", "MechtaFork", "CC BY 4.0", "https://www.rw-designer.com/cursor-set/mechtafork-clear-light-plain"),
        new("mechtafork-gradient-light", "MechtaFork Gradient Light", "MechtaFork", "CC BY 4.0", "https://www.rw-designer.com/cursor-set/mechtafork-gradient-light"),
        new("star", "Star", "The Sword of the Heart", "CC BY", "http://www.rw-designer.com/cursor-set/star"),
        new("dove", "Dove", "The Sword of the Heart", "CC BY", "http://www.rw-designer.com/cursor-set/dove"),
        new("red-transparent-1", "Red Transparent", "†_ujeumer_†", "Domínio público", "http://www.rw-designer.com/cursor-set/red-transparent-1"),
        new("accessability-lh", "Accessibility (canhotos)", "Mr. Zidgel", "CC BY", "http://www.rw-designer.com/cursor-set/accessability-lh"),
    ];

    public static string Pasta => Path.Combine(Caminhos.Cursores, "pacotes");

    public static PacoteCursor? DoValor(string valor) =>
        valor.StartsWith("pacote:") ? Todos.FirstOrDefault(p => p.Valor == valor) : null;

    /// <summary>Cursores do pacote prontos para uso (extrai do executável na primeira vez).</summary>
    public static Dictionary<string, string> Arquivos(PacoteCursor p)
    {
        var json = Path.Combine(Pasta, p.Id, "tema.json");
        TemaImportado? tema = null;
        if (File.Exists(json))
            try { tema = JsonSerializer.Deserialize<TemaImportado>(File.ReadAllText(json)); } catch (JsonException) { }
        if (tema is null)
        {
            var tmp = Path.Combine(Path.GetTempPath(), $"layerfold-pacote-{p.Id}.zip");
            using (var s = typeof(PacotesCursor).Assembly.GetManifestResourceStream($"Pacote.{p.Id}.zip")
                           ?? throw new InvalidDataException($"Pacote {p.Id} não encontrado no executável."))
            using (var f = File.Create(tmp)) s.CopyTo(f);
            try { tema = ImportadorCursores.Importar([tmp], Pasta, p.Id, p.Nome); }
            finally { File.Delete(tmp); }
        }
        return ImportadorCursores.CaminhosAbsolutos(tema, Pasta);
    }
}
