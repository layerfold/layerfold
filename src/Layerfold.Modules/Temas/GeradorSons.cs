using System.IO;

namespace Layerfold.Modules.Temas;

/// <summary>
/// Sons do sistema de cada tema, sintetizados em código (curtos, suaves, sem amostras de terceiros).
/// Cada evento é uma pequena frase melódica tocada no timbre do tema.
/// </summary>
public static class GeradorSons
{
    private const int Taxa = 44_100;

    /// <summary>Evento do Windows (HKCU\AppEvents\Schemes\Apps\.Default\&lt;evento&gt;) → frase (notas MIDI, duração em batidas).</summary>
    public static readonly (string Evento, (int Nota, double Dur)[] Frase)[] Eventos =
    [
        (".Default", [(76, 1)]),                                  // bipe padrão
        ("SystemAsterisk", [(72, 0.5), (79, 1)]),                 // informação
        ("SystemExclamation", [(79, 0.5), (74, 1)]),              // aviso
        ("SystemHand", [(70, 0.5), (65, 0.5), (60, 1.2)]),        // erro
        ("SystemNotification", [(76, 0.4), (81, 0.4), (88, 1)]),  // notificação do sistema
        ("Notification.Default", [(79, 0.4), (84, 1)]),           // notificação de apps
        ("DeviceConnect", [(67, 0.4), (74, 0.4), (79, 1)]),       // dispositivo conectado
        ("DeviceDisconnect", [(79, 0.4), (74, 0.4), (67, 1)]),    // dispositivo desconectado
        ("WindowsUAC", [(72, 0.5), (76, 1)]),                     // controle de conta
    ];

    public static Dictionary<string, string> Gerar(Tema t, string pasta)
    {
        Directory.CreateDirectory(pasta);
        var saida = new Dictionary<string, string>();
        foreach (var (ev, frase) in Eventos)
        {
            var arq = Path.Combine(pasta, $"{t.Id}-{ev.TrimStart('.').ToLowerInvariant()}.wav");
            if (!File.Exists(arq)) Arquivos.SalvarWav(arq, Sintetizar(t.Timbre, frase), Taxa);
            saida[ev] = arq;
        }
        return saida;
    }

    public static float[] Sintetizar(Timbre timbre, (int Nota, double Dur)[] frase)
    {
        double batida = timbre == Timbre.Clique ? 0.09 : 0.14;
        double total = frase.Sum(f => f.Dur) * batida + 0.9;
        var s = new double[(int)(total * Taxa)];
        double t0 = 0.01;
        foreach (var (nota, dur) in frase)
        {
            double f = 440 * Math.Pow(2, (nota - 69) / 12.0);
            int ini = (int)(t0 * Taxa), n = Math.Min(s.Length - ini, (int)(0.85 * Taxa));
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Taxa;
                s[ini + i] += Voz(timbre, f, t) * 0.32;
            }
            t0 += dur * batida;
        }
        // Eco curto e normalização
        int d = (int)(0.11 * Taxa);
        for (int i = d; i < s.Length; i++) s[i] += s[i - d] * (timbre is Timbre.Sintetizador or Timbre.Cristal ? 0.28 : 0.12);
        double pico = s.Max(Math.Abs);
        var r = new float[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            double fim = Math.Min(1, (s.Length - i) / (0.05 * Taxa));
            r[i] = (float)(s[i] / Math.Max(pico, 1e-6) * 0.6 * fim);
        }
        return r;
    }

    private static double Voz(Timbre timbre, double f, double t)
    {
        double ataque = Math.Min(1, t * 400);
        double S(double mult) => Math.Sin(2 * Math.PI * f * mult * t);
        return timbre switch
        {
            Timbre.Cristal => ataque * Math.Exp(-t * 5) * (S(1) + 0.4 * S(2.01) + 0.2 * S(4.2) * Math.Exp(-t * 12)),
            Timbre.Sintetizador => Math.Min(1, t * 60) * Math.Exp(-t * 4.5) * Math.Tanh(2.2 * (S(1) + 0.5 * S(1.005) + 0.3 * S(2))) * 0.8,
            Timbre.Sino => ataque * (Math.Exp(-t * 3.5) * S(1) + 0.6 * Math.Exp(-t * 6) * S(2.76) + 0.3 * Math.Exp(-t * 9) * S(5.4)),
            Timbre.Madeira => ataque * Math.Exp(-t * 14) * (S(1) + 0.5 * S(3.93) * Math.Exp(-t * 20)),
            Timbre.Suave => Math.Min(1, t * 30) * Math.Exp(-t * 3) * (S(1) + 0.15 * S(2)),
            _ => ataque * Math.Exp(-t * 30) * (S(1) + 0.3 * S(3)),
        };
    }
}
