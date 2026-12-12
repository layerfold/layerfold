using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Layerfold.Interop;

/// <summary>
/// Papel de parede, ícones da área de trabalho e esquema de sons — tudo em HKCU (vale no Windows 10 e no 11),
/// com os valores originais guardados por <see cref="ValoresRegistro"/>.
/// </summary>
public static class AparenciaSistema
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint acao, uint param, string valor, uint flags);
    [DllImport("shell32.dll")] private static extern void SHChangeNotify(int evento, uint flags, IntPtr a, IntPtr b);

    private const uint SPI_SETDESKWALLPAPER = 0x14, SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;
    private const string Desk = @"Control Panel\Desktop";

    // ---------------- papel de parede

    public static readonly ValorHkcu Papel = new(Desk, "WallPaper", RegistryValueKind.String);
    public static readonly ValorHkcu EstiloPapel = new(Desk, "WallpaperStyle", RegistryValueKind.String);
    public static readonly ValorHkcu LadoALado = new(Desk, "TileWallpaper", RegistryValueKind.String);
    /// <summary>0 = imagem, 1 = cor sólida, 2 = apresentação (Windows 10/11).</summary>
    public static readonly ValorHkcu TipoFundo = new(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers", "BackgroundType", RegistryValueKind.DWord);

    /// <summary>Aplica uma imagem como papel de parede, preenchendo a tela.</summary>
    public static void DefinirPapel(string backup, string imagem)
    {
        ProtegerCache(backup);
        ValoresRegistro.Escrever(backup, [(EstiloPapel, "10"), (LadoALado, "0"), (TipoFundo, 0)]);
        // O WallPaper em si é gravado pelo SystemParametersInfo; guardamos só o original antes.
        ValoresRegistro.Escrever(backup, [(Papel, ValoresRegistro.Ler(Papel))]);
        SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, imagem, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    /// <summary>Volta ao papel de parede original (ou cor sólida, se não havia imagem).</summary>
    public static bool RestaurarPapel(string backup)
    {
        if (ValoresRegistro.Restaurar(backup) is null) return false;
        var original = ValoresRegistro.Ler(Papel) as string ?? "";
        SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, original, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        return true;
    }

    /// <summary>
    /// Se o papel de parede atual é o cache do próprio sistema (…\Themes\TranscodedWallpaper), guardar só o caminho
    /// não adianta: o sistema regrava esse arquivo a cada troca. Então copiamos a imagem para junto do backup e
    /// passamos a apontar para a cópia (mesma imagem), antes de guardar o original.
    /// </summary>
    public static void ProtegerCache(string backup)
    {
        if (ValoresRegistro.Ler(Papel) is not string atual || atual.Length == 0 || !File.Exists(atual)) return;
        if (!atual.Contains(@"\Microsoft\Windows\Themes\", StringComparison.OrdinalIgnoreCase)) return;
        var copia = Path.Combine(Path.GetDirectoryName(backup)!, Path.GetFileNameWithoutExtension(backup) + "-imagem.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(copia)!);
        File.Copy(atual, copia, true);
        using var k = Registry.CurrentUser.CreateSubKey(Papel.Chave, true);
        k.SetValue(Papel.Nome, copia, RegistryValueKind.String);
    }

    /// <summary>Reaplica o papel de parede atual (redesenha o fundo depois de tirar a animação).</summary>
    public static void RepintarPapel() =>
        SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, ValoresRegistro.Ler(Papel) as string ?? "", SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

    // ---------------- ícones da área de trabalho

    private const string Clsid = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\";
    /// <summary>Ícone → (CLSID, nome do valor em DefaultIcon). "" = valor padrão.</summary>
    public static readonly (string Icone, string Guid, string Valor)[] IconesDesktop =
    [
        ("computador", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", ""),
        ("usuario", "{59031A47-3F72-44A7-89C5-5595FE6B30EE}", ""),
        ("rede", "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", ""),
        ("lixeira-vazia", "{645FF040-5081-101B-9F08-00AA002F954E}", "empty"),
        ("lixeira-cheia", "{645FF040-5081-101B-9F08-00AA002F954E}", "full"),
        ("lixeira-vazia", "{645FF040-5081-101B-9F08-00AA002F954E}", ""),
    ];

    public static ValorHkcu ValorIcone(string guid, string valor) => new(Clsid + guid + @"\DefaultIcon", valor, RegistryValueKind.ExpandString);

    public static void DefinirIcones(string backup, IReadOnlyDictionary<string, string> arquivos)
    {
        var itens = IconesDesktop.Where(i => arquivos.ContainsKey(i.Icone))
            .Select(i => (ValorIcone(i.Guid, i.Valor), (object?)(arquivos[i.Icone] + ",0"))).ToList();
        ValoresRegistro.Escrever(backup, itens);
        AtualizarIcones();
    }

    public static bool RestaurarIcones(string backup)
    {
        if (ValoresRegistro.Restaurar(backup) is null) return false;
        AtualizarIcones();
        return true;
    }

    /// <summary>Faz o Explorer reler os ícones (SHCNE_ASSOCCHANGED).</summary>
    public static void AtualizarIcones() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    // ---------------- sons

    private const string Eventos = @"AppEvents\Schemes\Apps\.Default\";
    public static readonly ValorHkcu EsquemaSons = new(@"AppEvents\Schemes", "", RegistryValueKind.String);
    public static ValorHkcu ValorSom(string evento) => new(Eventos + evento + @"\.Current", "", RegistryValueKind.ExpandString);

    public static void DefinirSons(string backup, IReadOnlyDictionary<string, string> arquivos)
    {
        var itens = arquivos.Select(kv => (ValorSom(kv.Key), (object?)kv.Value)).ToList();
        itens.Add((EsquemaSons, ".Current"));
        ValoresRegistro.Escrever(backup, itens);
    }

    public static bool RestaurarSons(string backup) => ValoresRegistro.Restaurar(backup) is not null;
}
