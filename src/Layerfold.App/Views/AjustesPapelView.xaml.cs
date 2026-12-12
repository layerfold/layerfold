using System.Windows;
using System.Windows.Controls;

namespace Layerfold.App.Views;

/// <summary>Bloco de ajustes do papel de parede. Compacto = uma coluna (painel da bandeja).</summary>
public partial class AjustesPapelView : UserControl
{
    public static readonly DependencyProperty CompactoProperty = DependencyProperty.Register(
        nameof(Compacto), typeof(bool), typeof(AjustesPapelView), new PropertyMetadata(false, (d, _) => ((AjustesPapelView)d).Organizar()));

    public bool Compacto { get => (bool)GetValue(CompactoProperty); set => SetValue(CompactoProperty, value); }

    public AjustesPapelView()
    {
        InitializeComponent();
        Organizar();
        SizeChanged += (_, e) => { if (e.WidthChanged) Organizar(); };
    }

    private void Organizar()
    {
        if (blocoB is null) return;
        // Uma coluna no painel da bandeja ou quando a janela está estreita.
        if (Compacto || ActualWidth is > 0 and < 640)
        {
            col2.Width = new GridLength(0); espaco.Width = new GridLength(0);
            Grid.SetColumn(blocoB, 0); Grid.SetRow(blocoB, 1);
            blocoB.Margin = new Thickness(0, 4, 0, 0);
        }
        else
        {
            col2.Width = new GridLength(1, GridUnitType.Star); espaco.Width = new GridLength(28);
            Grid.SetColumn(blocoB, 2); Grid.SetRow(blocoB, 0);
            blocoB.Margin = new Thickness(0);
        }
    }
}
