using System.Text.Json.Serialization;
using Layerfold.Core.Estado;

namespace Layerfold.Core.Perfis;

public sealed class Perfil
{
    /// <summary>Versão do formato do arquivo, para migrações futuras.</summary>
    public int Formato { get; set; } = 1;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nome { get; set; } = "";
    public string Descricao { get; set; } = "";
    public bool Destaque { get; set; }

    /// <summary>Se este perfil é um tema completo (id do tema), mostrado na página Temas.</summary>
    public string? Tema { get; set; }
    public EstadoModulos Estado { get; set; } = new();

    /// <summary>Perfis embutidos não podem ser excluídos nem sobrescritos (podem ser duplicados).</summary>
    [JsonIgnore]
    public bool Embutido { get; set; }

    public Perfil Duplicar(string novoNome) => new()
    {
        Nome = novoNome,
        Descricao = Descricao,
        Estado = Estado.Clonar(),
    };
}
