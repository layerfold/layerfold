using System.Text.Json;

namespace Layerfold.Core.Perfis;

/// <summary>Lê e grava perfis do usuário em %APPDATA%\Layerfold\perfis\*.json.</summary>
public sealed class RepositorioPerfis(string pasta)
{
    public IReadOnlyList<Perfil> CarregarDoUsuario()
    {
        if (!Directory.Exists(pasta)) return [];
        var lista = new List<Perfil>();
        foreach (var arq in Directory.EnumerateFiles(pasta, "*.json"))
        {
            try
            {
                var p = JsonSerializer.Deserialize<Perfil>(File.ReadAllText(arq), Json.Opcoes);
                if (p is not null && !string.IsNullOrWhiteSpace(p.Nome)) lista.Add(p);
            }
            catch (JsonException) { /* ignora arquivo inválido sem derrubar o app */ }
        }
        return lista.OrderBy(p => p.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void Salvar(Perfil perfil)
    {
        if (perfil.Embutido) throw new InvalidOperationException("Perfis embutidos não são gravados.");
        ArquivoSeguro.Gravar(CaminhoDe(perfil), Exportar(perfil));
    }

    public void Excluir(Perfil perfil)
    {
        var c = CaminhoDe(perfil);
        if (File.Exists(c)) File.Delete(c);
    }

    public static string Exportar(Perfil perfil) => JsonSerializer.Serialize(perfil, Json.Opcoes);

    /// <summary>Importa um perfil de JSON. Sempre gera novo Id para não sobrescrever perfis existentes.</summary>
    public static Perfil Importar(string json)
    {
        var p = JsonSerializer.Deserialize<Perfil>(json, Json.Opcoes)
                ?? throw new FormatException("Arquivo de perfil vazio.");
        if (string.IsNullOrWhiteSpace(p.Nome)) throw new FormatException("Perfil sem nome.");
        if (p.Formato > 1) throw new FormatException("Perfil criado por uma versão mais nova do Layerfold.");
        p.Id = Guid.NewGuid().ToString("N");
        p.Embutido = false;
        return p;
    }

    private string CaminhoDe(Perfil p) => Path.Combine(pasta, p.Id + ".json");
}
