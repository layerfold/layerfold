namespace Layerfold.Modules;

/// <summary>
/// Ponte de tradução para textos montados pelos módulos (ex.: "Tela 2 · 1920×1080 (à direita)").
/// O app define <see cref="Traduzir"/> antes de criar o catálogo; sem ele, a chave volta como está.
/// </summary>
public static class TextosModulos
{
    public static Func<string, string> Traduzir { get; set; } = k => k;
    public static string F(string chave, params object[] args) => string.Format(Traduzir(chave), args);
}
