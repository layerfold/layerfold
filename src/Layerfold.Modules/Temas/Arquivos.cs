using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Layerfold.Modules.Temas;

/// <summary>Utilitários de geração: desenho WPF em thread STA, .ico com vários tamanhos e .wav.</summary>
public static class Arquivos
{
    /// <summary>O desenho do WPF exige uma thread STA; os módulos rodam em threads comuns.</summary>
    public static T EmSta<T>(Func<T> f)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA) return f(); // já é STA: sem thread extra nem espera
        T r = default!; Exception? erro = null;
        var t = new Thread(() =>
        {
            try { r = f(); }
            catch (Exception ex) { erro = ex; }
            finally
            {
                // Desenho, RenderTargetBitmap e relógios de animação criam um Dispatcher (e o contexto de
                // renderização) nesta thread. Sem encerrá-lo, o sistema de renderização do WPF pode travar a
                // thread da interface depois.
                System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown();
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); t.Join();
        if (erro is not null) throw new InvalidOperationException("Falha ao gerar o tema.", erro);
        return r;
    }

    public static BitmapSource Rasterizar(Visual v, int w, int h)
    {
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(v);
        rtb.Freeze();
        return rtb;
    }

    public static byte[] Png(BitmapSource b)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(b));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>.ico com entradas PNG (aceitas desde o Windows Vista).</summary>
    public static void SalvarIco(string arquivo, IReadOnlyList<(int Tamanho, byte[] Png)> imagens)
    {
        using var fs = File.Create(arquivo);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)imagens.Count);
        int offset = 6 + 16 * imagens.Count;
        foreach (var (t, png) in imagens)
        {
            w.Write((byte)(t >= 256 ? 0 : t)); w.Write((byte)(t >= 256 ? 0 : t));
            w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
            w.Write(png.Length); w.Write(offset);
            offset += png.Length;
        }
        foreach (var (_, png) in imagens) w.Write(png);
    }

    /// <summary>WAV PCM 16 bits mono.</summary>
    public static void SalvarWav(string arquivo, float[] amostras, int taxa)
    {
        using var w = new BinaryWriter(File.Create(arquivo));
        int bytes = amostras.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(taxa); w.Write(taxa * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var a in amostras) w.Write((short)Math.Round(Math.Clamp(a, -1f, 1f) * 32000));
    }
}
