using System.IO;
using System.Text.Json;
using Layerfold.Core;

namespace Layerfold.Modules.Animado;

/// <summary>Um papel de parede guardado (importado pela pessoa ou baixado da biblioteca), com crédito.</summary>
public sealed record ItemPapel(string Id, string Nome, string Arquivo, string Credito, string Licenca, string Origem)
{
    public string Caminho(TipoPapel tipo) => Path.Combine(BibliotecaPapeis.Pasta(tipo), Arquivo);
}

public enum TipoPapel { Foto, Animado }

/// <summary>Papéis de parede guardados em AppData\Layerfold\papeis (fotos e animados), cada um com um .json de crédito.</summary>
public static class BibliotecaPapeis
{
    public static readonly string[] ExtensoesFoto = [".jpg", ".jpeg", ".png", ".bmp"];

    public static string Pasta(TipoPapel tipo) => Path.Combine(Caminhos.Raiz, "papeis", tipo == TipoPapel.Foto ? "fotos" : "animados");

    public static List<ItemPapel> Listar(TipoPapel tipo)
    {
        var p = Pasta(tipo);
        if (!Directory.Exists(p)) return [];
        var lista = new List<ItemPapel>();
        foreach (var j in Directory.GetFiles(p, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<ItemPapel>(File.ReadAllText(j)) is { } i && File.Exists(i.Caminho(tipo))) lista.Add(i);
            }
            catch (Exception ex) when (ex is IOException or JsonException) { }
        }
        return lista.OrderBy(i => i.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static ItemPapel? Obter(TipoPapel tipo, string id) => Listar(tipo).FirstOrDefault(i => i.Id == id);

    /// <summary>Copia um arquivo da pessoa para a biblioteca.</summary>
    public static ItemPapel Importar(TipoPapel tipo, string arquivo, string credito)
    {
        var ext = Path.GetExtension(arquivo).ToLowerInvariant();
        bool ok = tipo == TipoPapel.Foto ? ExtensoesFoto.Contains(ext) : ext == ".gif" || Midias.ExtensoesVideo.Contains(ext);
        if (!ok) throw new InvalidDataException("Formato não suportado: " + ext);
        return Guardar(tipo, Path.GetFileNameWithoutExtension(arquivo), ext, credito, "", "", destino => File.Copy(arquivo, destino, true));
    }

    /// <summary>Guarda um arquivo (escrito por <paramref name="escrever"/>) com seus dados de crédito.</summary>
    public static ItemPapel Guardar(TipoPapel tipo, string nome, string extensao, string credito, string licenca, string origem, Action<string> escrever)
    {
        var pasta = Pasta(tipo);
        Directory.CreateDirectory(pasta);
        var id = Guid.NewGuid().ToString("N")[..10];
        var item = new ItemPapel(id, nome.Trim(), id + extensao, credito, licenca, origem);
        escrever(item.Caminho(tipo));
        File.WriteAllText(Path.Combine(pasta, id + ".json"), JsonSerializer.Serialize(item));
        return item;
    }

    public static void Remover(TipoPapel tipo, ItemPapel item)
    {
        try { File.Delete(item.Caminho(tipo)); File.Delete(Path.Combine(Pasta(tipo), item.Id + ".json")); }
        catch (IOException) { }
    }
}
