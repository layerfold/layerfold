using System.Text.Json;

namespace Layerfold.Core.Estado;

/// <summary>
/// Journal de segurança gravado em %APPDATA%\Layerfold\estado.json.
/// Antes de alterar o sistema o app grava aqui o que foi aplicado e os valores originais.
/// Se o app fechar de forma anormal, <see cref="Sujo"/> continua verdadeiro e a próxima abertura reverte tudo.
/// </summary>
public sealed class JournalEstado
{
    public bool Sujo { get; set; }
    public bool EncerramentoLimpo { get; set; } = true;
    public DateTimeOffset? AtualizadoEm { get; set; }
    public EstadoModulos Aplicado { get; set; } = new();

    /// <summary>Backups por módulo (ex.: esquema de cursor original, regiões alteradas). Opaco para o Core.</summary>
    public Dictionary<string, JsonElement> Backups { get; set; } = new();

    public static JournalEstado Carregar(string caminho)
    {
        try
        {
            if (File.Exists(caminho))
                return JsonSerializer.Deserialize<JournalEstado>(File.ReadAllText(caminho), Json.Opcoes) ?? new();
        }
        catch (JsonException) { /* arquivo corrompido: começa do zero, mas o app reverte por segurança */ return new() { Sujo = true }; }
        return new();
    }

    public void Salvar(string caminho)
    {
        AtualizadoEm = DateTimeOffset.Now;
        ArquivoSeguro.Gravar(caminho, JsonSerializer.Serialize(this, Json.Opcoes));
    }
}
