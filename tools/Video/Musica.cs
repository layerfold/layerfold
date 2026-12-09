using System.IO;
namespace Layerfold.Video;

/// <summary>
/// Trilha de fundo ORIGINAL, sintetizada em código (sem samples nem trechos de terceiros): um "lo-fi" calmo com
/// acordes (pad), baixo, arpejo com eco e batida suave. Composta para o vídeo do Layerfold; pode ser usada livremente
/// (domínio público / CC0).
/// </summary>
public static class Musica
{
    public const int Taxa = 48_000;
    private const double Bpm = 84, Batida = 60.0 / Bpm, Compasso = Batida * 4;

    // Am7 · Fmaj7 · Cmaj7 · G6 (MIDI)
    private static readonly int[][] Acordes = [[57, 60, 64, 67], [53, 57, 60, 64], [60, 64, 67, 71], [55, 59, 62, 64]];
    private static readonly int[] Baixos = [45, 41, 48, 43];

    private static double Hz(double midi) => 440 * Math.Pow(2, (midi - 69) / 12);

    /// <summary>Gera a trilha (estéreo intercalado, -1..1) com a duração pedida, já com entrada e saída suaves.</summary>
    public static float[] Gerar(double segundos)
    {
        int n = (int)(segundos * Taxa);
        var l = new double[n];
        var r = new double[n];
        int compassos = (int)Math.Ceiling(segundos / Compasso);
        var rnd = new Random(7);

        for (int c = 0; c < compassos; c++)
        {
            int ac = c % 4;
            double t0 = c * Compasso;
            bool final = c >= compassos - 3;

            // --- pad: 2 osciladores levemente desafinados por nota, com ataque/soltura longos
            foreach (var nota in Acordes[ac])
            {
                double f = Hz(nota);
                Somar(l, r, t0 - 0.4, Compasso + 0.9, (t, i) =>
                {
                    double env = Envelope(t, 0.9, Compasso + 0.5 - 0.9, 0.9);
                    double a = Math.Sin(2 * Math.PI * f * 0.997 * t) + 0.35 * Math.Sin(2 * Math.PI * f * 2 * t);
                    double b = Math.Sin(2 * Math.PI * f * 1.003 * t) + 0.35 * Math.Sin(2 * Math.PI * f * 2.002 * t);
                    return (a * env * 0.045, b * env * 0.045);
                });
            }

            // --- baixo: nota longa no tempo 1 e curta no tempo 3
            double fb = Hz(Baixos[ac]);
            foreach (var (ini, dur) in new[] { (0.0, Batida * 1.8), (Batida * 2, Batida * 1.6) })
                Somar(l, r, t0 + ini, dur + 0.3, (t, i) =>
                {
                    double env = Envelope(t, 0.02, dur - 0.1, 0.3);
                    double v = (Math.Sin(2 * Math.PI * fb * t) + 0.25 * Math.Sin(2 * Math.PI * fb * 2 * t)) * env * 0.16;
                    return (v, v);
                });

            // --- arpejo (a partir do 5º compasso): colcheias com notas do acorde uma oitava acima
            if (c >= 4 && !final)
            {
                int[] ordem = [0, 2, 1, 3, 2, 1, 3, 2];
                for (int k = 0; k < 8; k++)
                {
                    double f = Hz(Acordes[ac][ordem[k]] + 12);
                    double ini = t0 + k * Batida / 2;
                    double pan = k % 2 == 0 ? 0.35 : -0.35;
                    Somar(l, r, ini, 1.2, (t, i) =>
                    {
                        double env = Math.Exp(-t * 6) * Math.Min(1, t * 200);
                        double v = Math.Sin(2 * Math.PI * f * t + 0.8 * Math.Exp(-t * 10) * Math.Sin(2 * Math.PI * f * 3 * t)) * env * 0.07;
                        return (v * (1 - pan), v * (1 + pan));
                    });
                }
            }

            // --- bateria suave (do 9º compasso até 3 antes do fim): bumbo nos tempos 1 e 3, chocalho nas colcheias
            if (c >= 8 && !final)
            {
                foreach (var tb in new[] { 0.0, Batida * 2 })
                    Somar(l, r, t0 + tb, 0.45, (t, i) =>
                    {
                        double f = 45 + 75 * Math.Exp(-t * 28);
                        double fase = 2 * Math.PI * (45 * t + 75 * (1 - Math.Exp(-t * 28)) / 28);
                        double v = Math.Sin(fase) * Math.Exp(-t * 9) * 0.22;
                        return (v, v);
                    });
                for (int k = 0; k < 8; k++)
                {
                    double vol = k % 2 == 1 ? 0.035 : 0.018;
                    double ultimo = 0;
                    Somar(l, r, t0 + k * Batida / 2, 0.09, (t, i) =>
                    {
                        double ruido = rnd.NextDouble() * 2 - 1;
                        double agudo = ruido - ultimo; ultimo = ruido; // passa-alta simples
                        double v = agudo * Math.Exp(-t * 55) * vol;
                        return (v * 0.8, v);
                    });
                }
            }
        }

        // --- eco no lado (sutil), passa-baixa suave e limitador
        Eco(l, r, Batida * 0.75, 0.22);
        PassaBaixa(l, 0.35); PassaBaixa(r, 0.35);
        double pico = 0;
        for (int i = 0; i < n; i++) pico = Math.Max(pico, Math.Max(Math.Abs(l[i]), Math.Abs(r[i])));
        double ganho = pico > 0 ? 0.7 / pico : 1;
        var saida = new float[n * 2];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Taxa;
            double fade = Math.Min(1, t / 2.5) * Math.Min(1, (segundos - t) / 4.0);
            saida[i * 2] = (float)Math.Tanh(l[i] * ganho * fade);
            saida[i * 2 + 1] = (float)Math.Tanh(r[i] * ganho * fade);
        }
        return saida;
    }

    private static double Envelope(double t, double ataque, double sustenta, double soltura)
    {
        if (t < 0) return 0;
        if (t < ataque) return t / ataque;
        if (t < ataque + sustenta) return 1;
        return Math.Max(0, 1 - (t - ataque - sustenta) / soltura);
    }

    private static void Somar(double[] l, double[] r, double inicio, double duracao, Func<double, int, (double L, double R)> f)
    {
        int a = Math.Max(0, (int)(inicio * Taxa)), b = Math.Min(l.Length, (int)((inicio + duracao) * Taxa));
        for (int i = a; i < b; i++)
        {
            var (x, y) = f(i / (double)Taxa - inicio, i);
            l[i] += x; r[i] += y;
        }
    }

    private static void Eco(double[] l, double[] r, double atraso, double retorno)
    {
        int d = (int)(atraso * Taxa);
        for (int i = d; i < l.Length; i++) { l[i] += r[i - d] * retorno; r[i] += l[i - d] * retorno; }
    }

    private static void PassaBaixa(double[] s, double a)
    {
        double y = 0;
        for (int i = 0; i < s.Length; i++) { y += a * (s[i] - y); s[i] = y; }
    }

    /// <summary>PCM 16 bits estéreo intercalado.</summary>
    public static short[] Pcm16(float[] amostras) => amostras.Select(v => (short)Math.Round(Math.Clamp(v, -1f, 1f) * 32000)).ToArray();

    public static void SalvarWav(string arquivo, short[] pcm)
    {
        using var w = new BinaryWriter(File.Create(arquivo));
        int bytes = pcm.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Taxa); w.Write(Taxa * 4); w.Write((short)4); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var s in pcm) w.Write(s);
    }
}
