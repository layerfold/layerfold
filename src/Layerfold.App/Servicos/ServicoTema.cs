using System.Windows;
using System.Windows.Media;
using Layerfold.Core.Config;

namespace Layerfold.App.Servicos;

/// <summary>Troca tema claro/escuro e recalcula os pincéis da cor de destaque.</summary>
public static class ServicoTema
{
    public static readonly string[] CoresSugeridas =
        ["#4CC2FF", "#7C6CFF", "#C084FC", "#FF6FB5", "#FF7A59", "#FFC247", "#3DDC97", "#2DD4BF"];

    public static TemaApp TemaAtual { get; private set; } = TemaApp.Escuro;

    public static event Action? Mudou;

    public static void Aplicar(TemaApp tema, string corHex)
    {
        TemaAtual = tema;
        var res = Application.Current.Resources;
        var dicts = res.MergedDictionaries;
        // Endereço absoluto do componente: funciona também quando o Layerfold é carregado por outro programa.
        var novo = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Layerfold;component/Recursos/Tema.{tema}.xaml") };
        dicts[0] = novo;

        var c = Converter(corHex) ?? Color.FromRgb(0x4C, 0xC2, 0xFF);
        bool escuro = tema == TemaApp.Escuro;
        res["CorDestaque"] = c;
        res["Destaque"] = Congelar(new SolidColorBrush(c));
        res["DestaqueBorda"] = Congelar(new SolidColorBrush(Misturar(c, Colors.White, 0.18)));
        res["DestaqueSuave"] = Congelar(new SolidColorBrush(Color.FromArgb(escuro ? (byte)0x2E : (byte)0x26, c.R, c.G, c.B)));
        res["DestaqueTexto"] = Congelar(new SolidColorBrush(escuro ? Misturar(c, Colors.White, 0.2) : Misturar(c, Colors.Black, 0.3)));
        res["TextoSobreDestaque"] = Congelar(new SolidColorBrush(Luminancia(c) > 0.45 ? Color.FromRgb(0x0C, 0x0D, 0x10) : Colors.White));
        res["DestaqueGradiente"] = Congelar(new LinearGradientBrush(c, GirarMatiz(c, 40), 45));
        Mudou?.Invoke();
    }

    public static Color? Converter(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return null; }
    }

    private static T Congelar<T>(T f) where T : Freezable { f.Freeze(); return f; }

    private static Color Misturar(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static double Luminancia(Color c)
    {
        static double L(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    private static Color GirarMatiz(Color c, double graus)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = 0, s = max == 0 ? 0 : d / max, v = max;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        h = (h + graus + 360) % 360;
        double cc = v * s, x = cc * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - cc;
        (double r1, double g1, double b1) = h switch
        {
            < 60 => (cc, x, 0.0), < 120 => (x, cc, 0.0), < 180 => (0.0, cc, x),
            < 240 => (0.0, x, cc), < 300 => (x, 0.0, cc), _ => (cc, 0.0, x),
        };
        return Color.FromRgb((byte)((r1 + m) * 255), (byte)((g1 + m) * 255), (byte)((b1 + m) * 255));
    }
}
