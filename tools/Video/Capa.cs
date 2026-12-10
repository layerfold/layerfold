using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Controls;

namespace Layerfold.Video;

/// <summary>Capa do vídeo (1280×720): fundo com cores, painel inclinado, logo e título grande.</summary>
public static class Capa
{
    public static void Gerar(string captura, string logo, string saida)
    {
        const int W = 1280, H = 720;
        var raiz = new Canvas { Width = W, Height = H, ClipToBounds = true };
        raiz.Background = new LinearGradientBrush(Color.FromRgb(0x08, 0x0A, 0x16), Color.FromRgb(0x1A, 0x10, 0x34), 30);
        void Bolha(double x, double y, double r, Color c)
        {
            var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)) };
            Canvas.SetLeft(e, x - r); Canvas.SetTop(e, y - r); raiz.Children.Add(e);
        }
        Bolha(980, 160, 520, Color.FromArgb(0xB0, 0x2E, 0x6C, 0xFF));
        Bolha(1150, 650, 420, Color.FromArgb(0x90, 0xE0, 0x4F, 0x9A));
        Bolha(120, 640, 380, Color.FromArgb(0x70, 0x2E, 0xC8, 0xF0));

        // Painel inclinado à direita
        var img = new Image { Source = new BitmapImage(new Uri(System.IO.Path.GetFullPath(captura))), Width = 900 };
        var moldura = new Border
        {
            Child = img, CornerRadius = new CornerRadius(16), ClipToBounds = true, BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)),
            Effect = new DropShadowEffect { BlurRadius = 60, ShadowDepth = 18, Opacity = 0.7, Color = Color.FromRgb(0x10, 0x20, 0x80) },
            RenderTransform = new TransformGroup { Children = { new SkewTransform(0, -6), new RotateTransform(-4) } },
        };
        moldura.Clip = null;
        Canvas.SetLeft(moldura, 560); Canvas.SetTop(moldura, 150);
        raiz.Children.Add(moldura);

        // Faixa escura à esquerda para o texto
        var faixa = new Rectangle { Width = 760, Height = H, Fill = new LinearGradientBrush(Color.FromArgb(0xF2, 0x08, 0x0A, 0x16), Color.FromArgb(0, 0x08, 0x0A, 0x16), 0) };
        raiz.Children.Add(faixa);

        var lg = new Image { Source = new BitmapImage(new Uri(System.IO.Path.GetFullPath(logo))), Width = 92 };
        Canvas.SetLeft(lg, 70); Canvas.SetTop(lg, 70); raiz.Children.Add(lg);
        Texto(raiz, "LAYERFOLD", 182, 92, 40, FontWeights.Bold, Brushes.White, 6);

        Texto(raiz, "WINDOWS 10", 66, 210, 112, FontWeights.Black, Brushes.White, -1);
        var grad = new LinearGradientBrush(Color.FromRgb(0x4C, 0xC2, 0xFF), Color.FromRgb(0xC0, 0x84, 0xFC), 0);
        Texto(raiz, "COM CARA", 66, 330, 112, FontWeights.Black, grad, -1);
        Texto(raiz, "DE NOVO", 66, 450, 112, FontWeights.Black, grad, -1);

        // Selo
        var selo = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x97)), CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 8, 20, 10),
            Child = new TextBlock { Text = "GRÁTIS · SEM INSTALAR", FontFamily = new FontFamily("Segoe UI"), FontSize = 30, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x24, 0x18)) },
            RenderTransform = new RotateTransform(-3),
        };
        Canvas.SetLeft(selo, 70); Canvas.SetTop(selo, 600); raiz.Children.Add(selo);

        raiz.Measure(new Size(W, H)); raiz.Arrange(new Rect(0, 0, W, H)); raiz.UpdateLayout();
        var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(raiz);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(saida); enc.Save(fs);
    }

    private static void Texto(Canvas c, string s, double x, double y, double tam, FontWeight peso, Brush cor, double espaco)
    {
        var t = new TextBlock
        {
            Text = s, FontFamily = new FontFamily("Segoe UI"), FontSize = tam, FontWeight = peso, Foreground = cor,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.6, Color = Colors.Black },
        };
        if (espaco != 0) t.RenderTransform = null;
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
        c.Children.Add(t);
    }
}
