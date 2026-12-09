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
