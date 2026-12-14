using System.Text.Json;

namespace Layerfold.Core.Modulos;

/// <summary>Metadados de um módulo, usados pela interface para montar o cartão e os controles.</summary>
/// <param name="Id">Identificador estável (usado nos perfis JSON).</param>
/// <param name="ChaveTexto">Prefixo das chaves de tradução (ex.: "Mod.Cantos" → "Mod.Cantos.Nome").</param>
/// <param name="Etiqueta">Chave de tradução da etiqueta exibida no cartão.</param>
public sealed record DescritorModulo(
    string Id,
    string ChaveTexto,
    string Icone,
    string Etiqueta,
    IReadOnlyList<DefinicaoConfig> Configuracoes);

public abstract record DefinicaoConfig(string Chave, string ChaveTexto)
{
    public abstract JsonElement ValorPadrao { get; }

    /// <summary>Chave de tradução de um aviso curto mostrado sob o controle (limitações do sistema), ou null.</summary>
    public string? ChaveAviso { get; init; }
}

public sealed record ConfigSlider(string Chave, string ChaveTexto, double Minimo, double Maximo, double Padrao,
    double Passo = 1, string Unidade = "px") : DefinicaoConfig(Chave, ChaveTexto)
{
    public override JsonElement ValorPadrao => JsonSerializer.SerializeToElement(Padrao);
}

/// <param name="Opcoes">Valores gravados no JSON; o texto exibido vem de "{ChaveTexto}.{opcao}".</param>
public sealed record ConfigSelecao(string Chave, string ChaveTexto, IReadOnlyList<string> Opcoes, string Padrao)
    : DefinicaoConfig(Chave, ChaveTexto)
{
    public override JsonElement ValorPadrao => JsonSerializer.SerializeToElement(Padrao);

    /// <summary>Textos prontos para opções geradas na hora (ex.: nomes de monitores); vencem a tradução.</summary>
    public IReadOnlyDictionary<string, string>? Rotulos { get; init; }
}

public sealed record ConfigAlternar(string Chave, string ChaveTexto, bool Padrao) : DefinicaoConfig(Chave, ChaveTexto)
{
    public override JsonElement ValorPadrao => JsonSerializer.SerializeToElement(Padrao);
}

/// <summary>Campo de texto curto (ex.: cidade do clima).</summary>
public sealed record ConfigTexto(string Chave, string ChaveTexto, string Padrao, int Maximo = 60) : DefinicaoConfig(Chave, ChaveTexto)
{
    public override JsonElement ValorPadrao => JsonSerializer.SerializeToElement(Padrao);

    /// <summary>Texto de exemplo mostrado no campo vazio (chave de tradução).</summary>
    public string? ChaveDica { get; init; }
}
