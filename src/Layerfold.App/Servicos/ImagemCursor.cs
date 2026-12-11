using System.IO;
using System.Text;
using System.Windows.Media.Imaging;

namespace Layerfold.App.Servicos;

/// <summary>Lê a imagem de um .cur ou .ani (primeiro quadro) para mostrar na pré-visualização.</summary>
public static class ImagemCursor
{
    private static readonly Dictionary<string, (BitmapSource, double, double)?> Cache = new();

    /// <summary>Imagem (~32 px) e ponto ativo (fração 0..1 da largura/altura), ou null se não der para ler.</summary>
    public static (BitmapSource Imagem, double PontaX, double PontaY)? Carregar(string arquivo)
    {
        if (Cache.TryGetValue(arquivo, out var c)) return c;
        (BitmapSource, double, double)? r = null;
        try
        {
            var b = File.ReadAllBytes(arquivo);
            if (b.Length > 12 && Encoding.ASCII.GetString(b, 0, 4) == "RIFF") b = PrimeiroQuadroAni(b);
            if (b is not null && b.Length > 22 && b[2] == 2)
            {
                int n = BitConverter.ToUInt16(b, 4);
                // Escolhe a entrada mais próxima de 32 px e guarda o ponto ativo dela.
                int melhor = 0, dif = int.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    int w = b[6 + 16 * i] == 0 ? 256 : b[6 + 16 * i];
                    if (Math.Abs(w - 32) < dif) { dif = Math.Abs(w - 32); melhor = i; }
                }
                int e = 6 + 16 * melhor;
                int lado = b[e] == 0 ? 256 : b[e];
                double hx = BitConverter.ToUInt16(b, e + 4) / (double)lado, hy = BitConverter.ToUInt16(b, e + 6) / (double)lado;
                // Vira .ico (tipo 1) para o decodificador do WPF: troca o ponto ativo por planos/bits.
                var ico = (byte[])b.Clone();
                ico[2] = 1;
                for (int i = 0; i < n; i++) { int k = 6 + 16 * i; ico[k + 4] = 1; ico[k + 5] = 0; ico[k + 6] = 32; ico[k + 7] = 0; }
                var dec = new IconBitmapDecoder(new MemoryStream(ico), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var quadro = dec.Frames.OrderBy(f => Math.Abs(f.PixelWidth - 32)).First();
                quadro.Freeze();
                r = (quadro, hx, hy);
            }
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException) { }
        Cache[arquivo] = r;
        return r;
    }

    /// <summary>.ani = RIFF "ACON" com chunks "icon" (cada um é um .cur/.ico completo).</summary>
    private static byte[]? PrimeiroQuadroAni(byte[] b)
    {
        for (int i = 12; i + 8 <= b.Length;)
        {
            string id = Encoding.ASCII.GetString(b, i, 4);
            int tam = BitConverter.ToInt32(b, i + 4);
            if (id == "LIST") { i += 12; continue; } // entra na lista ("fram")
            if (id == "icon" && i + 8 + tam <= b.Length) return b[(i + 8)..(i + 8 + tam)];
            i += 8 + tam + (tam & 1);
        }
        return null;
    }
}
