using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Layerfold.Modules.Animado;

/// <summary>Conteúdo de mídia do papel de parede animado: vídeo (MP4/WMV) ou GIF animado.</summary>
public static class Midias
{
    /// <summary>Trocas de quadro de GIF desde o início (diagnóstico).</summary>
    public static long TrocasGif;

    public static readonly string[] ExtensoesVideo = [".mp4", ".m4v", ".wmv", ".mov", ".avi", ".webm"];

    public static FrameworkElement Criar(string arquivo, double w, double h, MotorAnimado.Velocidade? vel = null) =>
        Path.GetExtension(arquivo).Equals(".gif", StringComparison.OrdinalIgnoreCase) ? Gif(arquivo, w, h, vel ?? new()) : Video(arquivo);

    /// <summary>Proporção (preencher, ajustar, esticar, centralizar) e velocidade de um conteúdo de mídia já criado.</summary>
    public static void DefinirProporcao(FrameworkElement raiz, Stretch stretch, double velocidade)
    {
        if (raiz is not Grid g || g.Children.Count == 0) return; // cenas animadas: já têm o tamanho da tela
        switch (g.Children[0])
        {
            case MediaElement m: m.Stretch = stretch; m.SpeedRatio = velocidade; break;
            case Image i: i.Stretch = stretch; break;
        }
    }

    /// <summary>Vídeo em loop, sem som, preenchendo a tela.</summary>
    private static FrameworkElement Video(string arquivo)
    {
        var m = new MediaElement
        {
            Source = new Uri(arquivo), LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop,
            IsMuted = true, Volume = 0, Stretch = Stretch.UniformToFill,
        };
        m.MediaEnded += (_, _) => { m.Position = TimeSpan.Zero; m.Play(); };
        m.Loaded += (_, _) => m.Play();
        return new Grid { Background = Brushes.Black, Children = { m } };
    }

    /// <summary>
    /// GIF animado: os quadros são montados uma vez (respeitando posição e descarte de cada quadro) e trocados
    /// por um temporizador com o atraso de cada um. Quadros maiores que a tela são reduzidos.
    /// </summary>
    private static FrameworkElement Gif(string arquivo, double w, double h, MotorAnimado.Velocidade vel)
    {
        var img = new Image { Stretch = Stretch.UniformToFill };
        var (quadros, atrasos) = MontarGif(arquivo, (int)w, (int)h);
        if (quadros.Count == 0) return new Grid { Background = Brushes.Black };
        img.Source = quadros[0];
        int i = 0;
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = atrasos[0] };
        timer.Tick += (_, _) =>
        {
            i = (i + 1) % quadros.Count;
            Interlocked.Increment(ref TrocasGif);
            img.Source = quadros[i];
            timer.Interval = TimeSpan.FromMilliseconds(Math.Max(15, atrasos[i].TotalMilliseconds / vel.Fator));
        };
        img.Loaded += (_, _) => { if (quadros.Count > 1) timer.Start(); };
        img.Unloaded += (_, _) => timer.Stop();
        img.IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) { if (quadros.Count > 1) timer.Start(); } else timer.Stop(); };
        return new Grid { Background = Brushes.Black, Children = { img } };
    }

    private static (List<BitmapSource>, List<TimeSpan>) MontarGif(string arquivo, int maxW, int maxH)
    {
        var dec = new GifBitmapDecoder(new Uri(arquivo), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        int gw = dec.Frames[0].PixelWidth, gh = dec.Frames[0].PixelHeight;
        try
        {
            if (dec.Metadata is BitmapMetadata md)
            {
                gw = Convert.ToInt32(md.GetQuery("/logscrdesc/Width"));
                gh = Convert.ToInt32(md.GetQuery("/logscrdesc/Height"));
            }
        }
        catch (Exception) { /* sem descritor de tela lógica: usa o tamanho do 1º quadro */ }
        double esc = Math.Min(1, Math.Max(maxW / (double)gw, maxH / (double)gh)); // só reduz
        int ow = Math.Max(1, (int)(gw * esc)), oh = Math.Max(1, (int)(gh * esc));
        var quadros = new List<BitmapSource>();
        var atrasos = new List<TimeSpan>();
        RenderTargetBitmap? anterior = null;
        int limite = Math.Min(dec.Frames.Count, 600);
        for (int k = 0; k < limite; k++)
        {
            var f = dec.Frames[k];
            int x = 0, y = 0, atraso = 10, descarte = 0;
            if (f.Metadata is BitmapMetadata m)
            {
                try { x = Convert.ToInt32(m.GetQuery("/imgdesc/Left")); y = Convert.ToInt32(m.GetQuery("/imgdesc/Top")); } catch (Exception) { }
                try { atraso = Convert.ToInt32(m.GetQuery("/grctlext/Delay")); } catch (Exception) { }
                try { descarte = Convert.ToInt32(m.GetQuery("/grctlext/Disposal")); } catch (Exception) { }
            }
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (anterior is not null && descarte != 2) dc.DrawImage(anterior, new Rect(0, 0, ow, oh));
                dc.DrawImage(f, new Rect(x * esc, y * esc, f.PixelWidth * esc, f.PixelHeight * esc));
            }
            var rtb = new RenderTargetBitmap(ow, oh, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            quadros.Add(rtb);
            atrasos.Add(TimeSpan.FromMilliseconds(Math.Max(20, atraso * 10))); // atraso do GIF é em centésimos
            anterior = descarte == 3 ? anterior : rtb;
        }
        return (quadros, atrasos);
    }
}
