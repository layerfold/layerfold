using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Layerfold.App.Controles;

public sealed class BoolVisibilidade : IValueConverter
{
    public bool Inverter { get; set; }
    public object Convert(object value, Type t, object p, CultureInfo c) => (value is true) ^ Inverter ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Compara um valor com o parâmetro (para RadioButtons ligados a enums).</summary>
public sealed class IgualA : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value?.ToString() == p?.ToString();
    public object ConvertBack(object value, Type t, object p, CultureInfo c)
        => value is true ? Enum.Parse(t, p.ToString()!) : Binding.DoNothing;
}

public sealed class NuloVisibilidade : IValueConverter
{
    public bool Inverter { get; set; }
    public object Convert(object? value, Type t, object p, CultureInfo c)
    {
        bool vazio = value is null || value is string s && s.Length == 0;
        return vazio ^ Inverter ? Visibility.Collapsed : Visibility.Visible;
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Busca um recurso pelo nome (ex.: chave do ícone do módulo).</summary>
public sealed class RecursoPorChave : IValueConverter
{
    public object? Convert(object value, Type t, object p, CultureInfo c) =>
        value is string k ? Application.Current.TryFindResource(k) : null;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>
/// Quantas colunas cabem: largura disponível ÷ largura mínima do cartão (parâmetro), entre 1 e 5.
/// Usado nas grades de cartões para não sobrar espaço nem espremer o conteúdo com a janela pequena.
/// </summary>
public sealed class ColunasPorLargura : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        double largura = value is double d ? d : 0;
        double minimo = double.TryParse(p as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 240;
        return largura <= 0 ? 3 : Math.Clamp((int)(largura / minimo), 1, 5);
    }

    public object ConvertBack(object v, Type t, object p, CultureInfo c) => Binding.DoNothing;
}
