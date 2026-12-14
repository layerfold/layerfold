using System.Globalization;

namespace Layerfold.Modules.Widgets;

/// <summary>
/// Textos dos widgets. Eles rodam numa thread própria, longe dos dicionários da interface, então os poucos
/// textos que precisam ficam aqui, nos dois idiomas do painel.
/// </summary>
internal static class TextosWidget
{
    private static readonly Dictionary<string, (string Pt, string En)> Textos = new()
    {
        ["cpu"] = ("Processador", "CPU"),
        ["ram"] = ("Memória", "Memory"),
        ["disco"] = ("Disco", "Disk"),
        ["rede"] = ("Rede", "Network"),
        ["desempenho"] = ("Desempenho", "Performance"),
        ["notas"] = ("Notas", "Notes"),
        ["notas.dica"] = ("Escreva aqui…", "Type here…"),
        ["midia.nada"] = ("Nada tocando", "Nothing playing"),
        ["midia.dica"] = ("Toque uma música ou vídeo", "Play some music or a video"),
        ["clima.semcidade"] = ("Digite a cidade em Widgets", "Type your city in Widgets"),
        ["clima.carregando"] = ("Buscando o clima…", "Loading weather…"),
        ["clima.erro"] = ("Sem conexão", "Offline"),
        ["clima.naoachou"] = ("Cidade não encontrada", "City not found"),
        ["clima.max"] = ("máx", "high"),
        ["clima.min"] = ("mín", "low"),
        ["c.0"] = ("Céu limpo", "Clear sky"),
        ["c.1"] = ("Poucas nuvens", "Mostly clear"),
        ["c.2"] = ("Parcialmente nublado", "Partly cloudy"),
        ["c.3"] = ("Nublado", "Overcast"),
        ["c.45"] = ("Neblina", "Fog"),
        ["c.51"] = ("Garoa", "Drizzle"),
        ["c.61"] = ("Chuva", "Rain"),
        ["c.65"] = ("Chuva forte", "Heavy rain"),
        ["c.71"] = ("Neve", "Snow"),
        ["c.80"] = ("Pancadas de chuva", "Rain showers"),
        ["c.95"] = ("Trovoadas", "Thunderstorm"),
    };

    public static bool Ingles => TextosModulos.Idioma.StartsWith("en", StringComparison.OrdinalIgnoreCase);
    public static CultureInfo Cultura => CultureInfo.GetCultureInfo(Ingles ? "en-US" : "pt-BR");

    public static string T(string chave) => Textos.TryGetValue(chave, out var t) ? (Ingles ? t.En : t.Pt) : chave;

    /// <summary>Descrição do código de tempo da OMM usado pelo Open-Meteo (agrupado).</summary>
    public static string Tempo(int codigo) => T("c." + Grupo(codigo));

    public static int Grupo(int c) => c switch
    {
        0 => 0, 1 => 1, 2 => 2, 3 => 3,
        45 or 48 => 45,
        >= 51 and <= 57 => 51,
        61 or 63 or 66 => 61,
        65 or 67 => 65,
        >= 71 and <= 77 or 85 or 86 => 71,
        >= 80 and <= 82 => 80,
        >= 95 => 95,
        _ => 3,
    };
}
