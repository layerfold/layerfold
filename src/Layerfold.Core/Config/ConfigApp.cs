using System.Text.Json;

namespace Layerfold.Core.Config;

public enum TemaApp { Escuro, Claro }

/// <summary>Material de fundo da janela do próprio app.</summary>
public enum FundoJanela { Desfoque, Acrilico, Solido }

public sealed class ConfigApp
{
    public string CorDestaque { get; set; } = "#4CC2FF";
    public TemaApp Tema { get; set; } = TemaApp.Escuro;
    public FundoJanela Fundo { get; set; } = FundoJanela.Desfoque;
    public bool IniciarComSistema { get; set; }
    public bool IniciarNaBandeja { get; set; } = true;
    /// <summary>Ctrl+Alt+Shift+R (reverter tudo) e Ctrl+Alt+Shift+P (próximo perfil), mesmo com o app na bandeja.</summary>
    public bool AtalhosGlobais { get; set; } = true;
    public string Idioma { get; set; } = "pt-BR";
    public bool AvisoBandejaMostrado { get; set; }
    /// <summary>Procurar versão nova ao abrir (no máximo uma vez por dia).</summary>
    public bool VerificarAtualizacoes { get; set; } = true;
    public DateTime UltimaVerificacao { get; set; }
    /// <summary>Versão nova que a pessoa já foi avisada (não avisa de novo a mesma).</summary>
    public string? VersaoAvisada { get; set; }

    public static ConfigApp Carregar(string caminho)
    {
        try
        {
            if (File.Exists(caminho))
                return JsonSerializer.Deserialize<ConfigApp>(File.ReadAllText(caminho), Json.Opcoes) ?? new();
        }
        catch (JsonException) { }
        return new();
    }

    public void Salvar(string caminho) => ArquivoSeguro.Gravar(caminho, JsonSerializer.Serialize(this, Json.Opcoes));
}
