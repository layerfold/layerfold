using System.Windows;
using System.Windows.Media;

namespace Layerfold.App.Controles;

/// <summary>Propriedades anexadas usadas pelos estilos (ícone, raio, realce, seleção).</summary>
public static class Ui
{
    public static readonly DependencyProperty IconeProperty = DependencyProperty.RegisterAttached(
        "Icone", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(""));
    public static string GetIcone(DependencyObject o) => (string)o.GetValue(IconeProperty);
    public static void SetIcone(DependencyObject o, string v) => o.SetValue(IconeProperty, v);

    public static readonly DependencyProperty RaioProperty = DependencyProperty.RegisterAttached(
        "Raio", typeof(CornerRadius), typeof(Ui), new FrameworkPropertyMetadata(new CornerRadius(8)));
    public static CornerRadius GetRaio(DependencyObject o) => (CornerRadius)o.GetValue(RaioProperty);
    public static void SetRaio(DependencyObject o, CornerRadius v) => o.SetValue(RaioProperty, v);

    public static readonly DependencyProperty RealceProperty = DependencyProperty.RegisterAttached(
        "Realce", typeof(Brush), typeof(Ui), new FrameworkPropertyMetadata(Brushes.White));
    public static Brush GetRealce(DependencyObject o) => (Brush)o.GetValue(RealceProperty);
    public static void SetRealce(DependencyObject o, Brush v) => o.SetValue(RealceProperty, v);

    public static readonly DependencyProperty SelecionadoProperty = DependencyProperty.RegisterAttached(
        "Selecionado", typeof(bool), typeof(Ui), new FrameworkPropertyMetadata(false));
    public static bool GetSelecionado(DependencyObject o) => (bool)o.GetValue(SelecionadoProperty);
    public static void SetSelecionado(DependencyObject o, bool v) => o.SetValue(SelecionadoProperty, v);

    public static readonly DependencyProperty DicaVaziaProperty = DependencyProperty.RegisterAttached(
        "DicaVazia", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(""));
    public static string GetDicaVazia(DependencyObject o) => (string)o.GetValue(DicaVaziaProperty);
    public static void SetDicaVazia(DependencyObject o, string v) => o.SetValue(DicaVaziaProperty, v);
}
