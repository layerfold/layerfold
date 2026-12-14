using System.Windows;

namespace Layerfold.App.Servicos;

/// <summary>Acesso aos textos traduzidos (dicionários Recursos/Textos.&lt;idioma&gt;.xaml).</summary>
public static class Loc
{
    /// <summary>Idiomas conhecidos: código → nome exibido (sempre no próprio idioma).</summary>
    private static readonly (string Codigo, string Nome)[] Conhecidos = [("pt-BR", "Português (Brasil)"), ("en-US", "English")];

    /// <summary>Só os idiomas cujo arquivo de textos existe no app.</summary>
    public static IReadOnlyList<(string Codigo, string Nome)> Idiomas { get; } =
        Conhecidos.Where(i => i.Codigo == "pt-BR" || Existe(i.Codigo)).ToList();

    public static string Atual { get; private set; } = "pt-BR";

    public static string T(string chave) => Application.Current?.TryFindResource(chave) as string ?? chave;
    public static string F(string chave, params object[] args) => string.Format(T(chave), args);

    private static Uri Endereco(string codigo) => new($"pack://application:,,,/Layerfold;component/Recursos/Textos.{codigo}.xaml");

    private static bool Existe(string codigo)
    {
        try { return Application.GetResourceStream(Endereco(codigo)) is not null; }
        catch (System.IO.IOException) { return false; }
    }

    /// <summary>Troca o dicionário de textos (posição 1 em App.xaml). Idioma sem arquivo volta ao português.</summary>
    public static void Aplicar(string codigo)
    {
        if (!Idiomas.Any(i => i.Codigo == codigo)) codigo = "pt-BR";
        var dicionarios = Application.Current.Resources.MergedDictionaries;
        dicionarios[1] = new ResourceDictionary { Source = Endereco(codigo) };
        Atual = codigo;
        // Textos que os módulos montam (ex.: nomes das telas) usam a mesma tradução.
        Layerfold.Modules.TextosModulos.Traduzir = T;
        Layerfold.Modules.TextosModulos.Idioma = codigo;
    }
}
