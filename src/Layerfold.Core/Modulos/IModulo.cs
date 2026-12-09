using System.Text.Json;

namespace Layerfold.Core.Modulos;

/// <summary>
/// Contrato comum de todos os módulos de personalização.
/// Regras: nenhuma chamada pode travar o Explorer; <see cref="Reverter"/> deve ser idempotente
/// e funcionar mesmo que o módulo nunca tenha sido ativado.
/// </summary>
public interface IModulo
{
    DescritorModulo Descritor { get; }

    /// <summary>Falso quando o módulo não se aplica a este sistema (ex.: Windows 11).</summary>
    bool SuportadoNesteSistema { get; }

    bool Ativo { get; }

    Task Ativar();
    Task Desativar();
    Task Configurar(IReadOnlyDictionary<string, JsonElement> valores);
    Task Reverter();
}
