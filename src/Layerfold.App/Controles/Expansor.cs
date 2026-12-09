using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Layerfold.App.Controles;

/// <summary>
/// Decorador que expande/recolhe o conteúdo animando a altura (WPF não anima até "Auto" sozinho).
/// </summary>
public sealed class Expansor : Decorator
{
    public static readonly DependencyProperty ExpandidoProperty = DependencyProperty.Register(
        nameof(Expandido), typeof(bool), typeof(Expansor),
        new PropertyMetadata(false, (d, e) => ((Expansor)d).AoMudar((bool)e.NewValue)));

    private static readonly DependencyProperty ProgressoProperty = DependencyProperty.Register(
        "Progresso", typeof(double), typeof(Expansor),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((Expansor)d).AtualizarFilho()));

    private readonly TranslateTransform _deslocamento = new();
    private bool _carregado;

    public bool Expandido { get => (bool)GetValue(ExpandidoProperty); set => SetValue(ExpandidoProperty, value); }

    public Expansor()
    {
        ClipToBounds = true;
        Loaded += (_, _) =>
        {
            _carregado = true;
            SetValue(ProgressoProperty, Expandido ? 1.0 : 0.0);
            AtualizarFilho();
        };
    }

    private double Progresso => (double)GetValue(ProgressoProperty);

    private void AoMudar(bool expandir)
    {
        if (!_carregado)
        {
            SetValue(ProgressoProperty, expandir ? 1.0 : 0.0);
            return;
        }
        if (expandir && Child is not null) Child.Visibility = Visibility.Visible;
        var anim = new DoubleAnimation(expandir ? 1 : 0, TimeSpan.FromMilliseconds(expandir ? 240 : 180))
        {
            EasingFunction = new CubicEase { EasingMode = expandir ? EasingMode.EaseOut : EasingMode.EaseInOut },
        };
        BeginAnimation(ProgressoProperty, anim);
    }

    private void AtualizarFilho()
    {
        if (Child is null) return;
        double p = Progresso;
        Child.Opacity = p;
        Child.RenderTransform = _deslocamento;
        _deslocamento.Y = (1 - p) * -8;
        Child.Visibility = p <= 0 && !Expandido ? Visibility.Collapsed : Visibility.Visible;
        Child.IsEnabled = Expandido;
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is null) return default;
        Child.Measure(new Size(constraint.Width, double.PositiveInfinity));
        var d = Child.DesiredSize;
        return new Size(d.Width, d.Height * Progresso);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Child.DesiredSize.Height));
        return arrangeSize;
    }
}

/// <summary>Conteúdo que entra com fade e leve deslize ao trocar de página.</summary>
public sealed class ConteudoAnimado : ContentControl
{
    private readonly TranslateTransform _t = new();

    public ConteudoAnimado() => RenderTransform = _t;

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        var dur = TimeSpan.FromMilliseconds(220);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        _t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, dur) { EasingFunction = ease });
    }
}
