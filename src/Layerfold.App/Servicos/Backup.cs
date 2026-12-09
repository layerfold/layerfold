using System.IO;
using System.IO.Compression;
using Layerfold.Core;

namespace Layerfold.App.Servicos;

/// <summary>Cópia de segurança de configurações, perfis e journal em um .zip.</summary>
public static class Backup
{
    public static void Criar(string destino)
    {
        if (File.Exists(destino)) File.Delete(destino);
        using var zip = ZipFile.Open(destino, ZipArchiveMode.Create);
        foreach (var arq in new[] { Caminhos.Config, Caminhos.Journal })
            if (File.Exists(arq)) zip.CreateEntryFromFile(arq, Path.GetFileName(arq));
        if (Directory.Exists(Caminhos.Perfis))
            foreach (var arq in Directory.EnumerateFiles(Caminhos.Perfis, "*.json"))
                zip.CreateEntryFromFile(arq, "perfis/" + Path.GetFileName(arq));
    }

    /// <summary>Restaura somente arquivos conhecidos (nada fora da pasta de dados).</summary>
    public static void Restaurar(string origem)
    {
        using var zip = ZipFile.OpenRead(origem);
        Directory.CreateDirectory(Caminhos.Perfis);
        foreach (var e in zip.Entries)
        {
            string? destino = e.FullName switch
            {
                "config.json" => Caminhos.Config,
                "estado.json" => null, // o estado aplicado não é restaurado: o usuário reaplica conscientemente
                _ when e.FullName.StartsWith("perfis/") && e.Name.EndsWith(".json") && e.Name == Path.GetFileName(e.Name)
                    => Path.Combine(Caminhos.Perfis, e.Name),
                _ => null,
            };
            if (destino is not null) e.ExtractToFile(destino, overwrite: true);
        }
    }
}
