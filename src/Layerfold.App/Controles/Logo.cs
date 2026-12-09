using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Layerfold.App.Controles;

/// <summary>Logo do Layerfold: três camadas isométricas empilhadas, na cor de destaque.</summary>
public sealed class Logo : Viewbox
{
    public Logo()
    {
        var c = new Canvas { Width = 28, Height = 26 };
        var geo = (Geometry)Application.Current.FindResource("LogoCamada");
        double[] opac = [0.35, 0.65, 1];
        for (int i = 0; i < 3; i++)
        {
            var p = new Path { Data = geo, Opacity = opac[i], StrokeThickness = 0 };
            p.SetResourceReference(Shape.FillProperty, "DestaqueGradiente");
            Canvas.SetTop(p, 10 - i * 5);
            c.Children.Add(p);
        }
        Child = c;
    }

    /// <summary>Desenha o logo em um bitmap (ícone da bandeja), em pixels físicos.</summary>
    public static System.Windows.Media.Imaging.BitmapSource Renderizar(int tamanho)
    {
        var logo = new Logo { Width = tamanho, Height = tamanho };
        logo.Measure(new Size(tamanho, tamanho));
        logo.Arrange(new Rect(0, 0, tamanho, tamanho));
        logo.UpdateLayout();
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(tamanho, tamanho, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(logo);
        rtb.Freeze();
        return rtb;
    }
}
