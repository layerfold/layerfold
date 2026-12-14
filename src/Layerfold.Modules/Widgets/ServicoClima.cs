using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace Layerfold.Modules.Widgets;

public sealed record DiaClima(DateTime Data, int Codigo, double Max, double Min);

public sealed record Clima(string Lugar, double Temperatura, int Codigo, bool Dia, double Max, double Min, IReadOnlyList<DiaClima> Proximos, DateTime Lido);

/// <summary>
/// Clima pelo Open-Meteo (open-meteo.com): gratuito, sem conta e sem chave. Só a cidade digitada pela pessoa
/// sai do PC. Resultado guardado por 20 minutos.
/// </summary>
public static class ServicoClima
{
    private static readonly HttpClient Http = Criar();
    private static (string Chave, Clima Dados)? _cache;
    private static (string Cidade, double Lat, double Lon, string Nome)? _lugar;

    private static HttpClient Criar()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Layerfold (+https://github.com/layerfold/layerfold)");
        return h;
    }

    /// <summary>Clima atual e dos próximos 3 dias. Null se a cidade não existe.</summary>
    public static async Task<Clima?> Obter(string cidade, bool fahrenheit)
    {
        cidade = cidade.Trim();
        var chave = cidade.ToLowerInvariant() + (fahrenheit ? "|f" : "|c");
        if (_cache is { } c && c.Chave == chave && DateTime.UtcNow - c.Dados.Lido < TimeSpan.FromMinutes(20)) return c.Dados;

        if (_lugar is not { } l || !string.Equals(l.Cidade, cidade, StringComparison.OrdinalIgnoreCase))
        {
            var idioma = TextosWidget.Ingles ? "en" : "pt";
            using var g = JsonDocument.Parse(await Http.GetStringAsync(
                $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(cidade)}&count=1&language={idioma}&format=json"));
            if (!g.RootElement.TryGetProperty("results", out var r) || r.GetArrayLength() == 0) return null;
            var p = r[0];
            l = (cidade, p.GetProperty("latitude").GetDouble(), p.GetProperty("longitude").GetDouble(), p.GetProperty("name").GetString() ?? cidade);
            _lugar = l;
        }

        string Num(double v) => v.ToString(CultureInfo.InvariantCulture);
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={Num(l.Lat)}&longitude={Num(l.Lon)}" +
                  "&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min" +
                  "&timezone=auto&forecast_days=4" + (fahrenheit ? "&temperature_unit=fahrenheit" : "");
        using var d = JsonDocument.Parse(await Http.GetStringAsync(url));
        var atual = d.RootElement.GetProperty("current");
        var dias = d.RootElement.GetProperty("daily");
        var datas = dias.GetProperty("time"); var codigos = dias.GetProperty("weather_code");
        var maximas = dias.GetProperty("temperature_2m_max"); var minimas = dias.GetProperty("temperature_2m_min");
        var lista = new List<DiaClima>();
        for (int i = 0; i < datas.GetArrayLength(); i++)
            lista.Add(new DiaClima(DateTime.Parse(datas[i].GetString()!, CultureInfo.InvariantCulture), codigos[i].GetInt32(), maximas[i].GetDouble(), minimas[i].GetDouble()));
        var clima = new Clima(l.Nome, atual.GetProperty("temperature_2m").GetDouble(), atual.GetProperty("weather_code").GetInt32(),
            atual.GetProperty("is_day").GetInt32() == 1, lista[0].Max, lista[0].Min, lista.Skip(1).ToList(), DateTime.UtcNow);
        _cache = (chave, clima);
        return clima;
    }
}
