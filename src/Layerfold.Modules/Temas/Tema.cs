using System.Windows.Media;

namespace Layerfold.Modules.Temas;

/// <summary>Desenho principal do papel de parede.</summary>
public enum Motivo { Aurora, Neon, Petalas, Colinas, Dunas, Geometrico }

/// <summary>Timbre dos sons do sistema.</summary>
public enum Timbre { Cristal, Sintetizador, Sino, Madeira, Suave, Clique }

/// <summary>
/// Um tema completo do Layerfold. Tudo é gerado em código a partir destes valores
/// (papel de parede, ícones, sons), então não há arquivos de terceiros.
/// </summary>
public sealed record Tema(
    string Id,
    bool Escuro,
    Color Fundo1, Color Fundo2,
    Color Cor1, Color Cor2, Color Cor3,
    uint Destaque,
    Motivo Motivo,
    Timbre Timbre,
    string Cursor)
{
    public string ChaveNome => "Tema." + Id;
    public string ChaveDesc => "Tema." + Id + ".Desc";
}

public static class CatalogoTemas
{
    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static readonly IReadOnlyList<Tema> Todos =
    [
        new("aurora", true, C(0x070B1F), C(0x14214F), C(0x3DDCC4), C(0x7C6CFF), C(0xC084FC), 0x7C6CFF, Motivo.Aurora, Timbre.Cristal, "oceano"),
        new("cyber", true, C(0x07030F), C(0x1C0633), C(0xFF2E88), C(0x22E4FF), C(0xFFC247), 0xFF2E88, Motivo.Neon, Timbre.Sintetizador, "neon"),
        new("sakura", false, C(0xFFF4F7), C(0xFAD3E0), C(0xF28AB2), C(0xE3508F), C(0xFFD6A5), 0xE3508F, Motivo.Petalas, Timbre.Sino, "por-do-sol"),
        new("floresta", true, C(0x050F0B), C(0x103B2C), C(0x3DDC97), C(0x1F8A5B), C(0xB7F0A1), 0x10893E, Motivo.Colinas, Timbre.Madeira, "grafite"),
        new("duna", false, C(0xFBF1E3), C(0xEDC39A), C(0xE08A4B), C(0xC2603A), C(0xF7D9A8), 0xF7630C, Motivo.Dunas, Timbre.Suave, "por-do-sol"),
        new("grafite", true, C(0x0C0D10), C(0x1B1E25), C(0x4CC2FF), C(0x8E96AA), C(0x2C3140), 0x4CC2FF, Motivo.Geometrico, Timbre.Clique, "grafite"),
    ];

    public static Tema Obter(string id) => Todos.FirstOrDefault(t => t.Id == id) ?? Todos[0];
    public static IReadOnlyList<string> Ids => Todos.Select(t => t.Id).ToList();
}
