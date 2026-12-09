using System.Text.Json;
using System.Text.Json.Serialization;

namespace Layerfold.Core.Estado;

/// <summary>Estado de um módulo: ligado/desligado e valores de configuração.</summary>
public sealed class EstadoModulo
{
    public bool Ativo { get; set; }
    public Dictionary<string, JsonElement> Valores { get; set; } = new();

    public EstadoModulo Clonar() => new()
    {
        Ativo = Ativo,
        Valores = Valores.ToDictionary(kv => kv.Key, kv => kv.Value.Clone()),
    };

    public double Numero(string chave, double padrao) =>
        Valores.TryGetValue(chave, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : padrao;

    public string Texto(string chave, string padrao) =>
        Valores.TryGetValue(chave, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : padrao;

    public bool Logico(string chave, bool padrao) =>
        Valores.TryGetValue(chave, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : padrao;
}

/// <summary>Fotografia do estado de todos os módulos (usada por perfis, rascunho e estado aplicado).</summary>
public sealed class EstadoModulos
{
    [JsonPropertyName("modulos")]
    public Dictionary<string, EstadoModulo> Modulos { get; set; } = new();

    public EstadoModulo Obter(string id) => Modulos.TryGetValue(id, out var e) ? e : new EstadoModulo();

    public int QuantidadeAtivos => Modulos.Values.Count(m => m.Ativo);

    public EstadoModulos Clonar() => new()
    {
        Modulos = Modulos.ToDictionary(kv => kv.Key, kv => kv.Value.Clonar()),
    };

    /// <summary>Compara de forma semântica. Valores de módulos desligados não contam.</summary>
    public bool Equivalente(EstadoModulos outro)
    {
        var ids = Modulos.Keys.Union(outro.Modulos.Keys);
        foreach (var id in ids)
        {
            var a = Obter(id);
            var b = outro.Obter(id);
            if (a.Ativo != b.Ativo) return false;
            if (!a.Ativo) continue;
            var chaves = a.Valores.Keys.Union(b.Valores.Keys);
            foreach (var c in chaves)
            {
                var ta = a.Valores.TryGetValue(c, out var va) ? va.GetRawText() : null;
                var tb = b.Valores.TryGetValue(c, out var vb) ? vb.GetRawText() : null;
                if (ta != tb) return false;
            }
        }
        return true;
    }
}
