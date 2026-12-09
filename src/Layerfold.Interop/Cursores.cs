using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace Layerfold.Interop;

/// <summary>Uma imagem de cursor: pixels BGRA (alfa direto, não pré-multiplicado), linha 0 no topo.</summary>
public sealed record ImagemCursor(int Tamanho, byte[] Bgra, int PontoX, int PontoY);

/// <summary>
/// Esquema de cursores do usuário (HKCU\Control Panel\Cursors). Só mexe na parte do usuário;
/// antes da primeira mudança guarda os valores originais num arquivo, que sobrevive a quedas.
/// </summary>
public static class Cursores
{
    private const string Chave = @"Control Panel\Cursors";
    private const uint SPI_SETCURSORS = 0x57, SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;

    /// <summary>Nomes de cursor do Windows 10 que o Layerfold substitui.</summary>
    public static readonly string[] Nomes =
    [
        "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No",
        "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand",
    ];
    private static readonly string[] Extras = ["", "Scheme Source", "CursorBaseSize"];

    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint acao, uint p, IntPtr pv, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint acao, uint p, out uint pv, uint flags);

    /// <summary>Tamanho atual do ponteiro (0x2028, par do 0x2029), ou null se o Windows não suporta.</summary>
    public static int? TamanhoAtual() => SystemParametersInfo(0x2028, 0, out uint v, 0) && v > 0 ? (int)v : null;

    private sealed class Backup
    {
        public Dictionary<string, string?> Textos { get; set; } = new();
        public Dictionary<string, int?> Numeros { get; set; } = new();
        public int? TamanhoPonteiro { get; set; }
    }

    /// <summary>Grava um arquivo .cur com várias resoluções (o Windows escolhe a mais próxima do tamanho/DPI).</summary>
    public static void SalvarCur(string arquivo, IReadOnlyList<ImagemCursor> imagens)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)2); w.Write((ushort)imagens.Count);
        var dados = imagens.Select(Dib).ToList();
        int offset = 6 + 16 * imagens.Count;
        for (int i = 0; i < imagens.Count; i++)
        {
            var im = imagens[i];
            w.Write((byte)(im.Tamanho >= 256 ? 0 : im.Tamanho)); w.Write((byte)(im.Tamanho >= 256 ? 0 : im.Tamanho));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)im.PontoX); w.Write((ushort)im.PontoY);
            w.Write(dados[i].Length); w.Write(offset);
            offset += dados[i].Length;
        }
        foreach (var d in dados) w.Write(d);
        w.Flush();
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        File.WriteAllBytes(arquivo, ms.ToArray());
    }

    private static byte[] Dib(ImagemCursor im)
    {
        int n = im.Tamanho;
        int linhaMascara = ((n + 31) / 32) * 4;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
        w.Write(0); w.Write(n * n * 4 + linhaMascara * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        for (int y = n - 1; y >= 0; y--) w.Write(im.Bgra, y * n * 4, n * 4); // de baixo para cima
        var mascara = new byte[linhaMascara];
        for (int y = n - 1; y >= 0; y--)
        {
            Array.Clear(mascara);
            for (int x = 0; x < n; x++)
                if (im.Bgra[(y * n + x) * 4 + 3] == 0) mascara[x / 8] |= (byte)(0x80 >> (x % 8));
            w.Write(mascara);
        }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Aplica um esquema: <paramref name="arquivos"/> = nome do cursor → caminho do .cur.</summary>
    public static void Aplicar(string caminhoBackup, string nomeEsquema, IReadOnlyDictionary<string, string> arquivos, int tamanhoBase)
    {
        GuardarOriginais(caminhoBackup);
        using var k = Registry.CurrentUser.CreateSubKey(Chave, true);
        k.SetValue("", nomeEsquema, RegistryValueKind.String);
        k.SetValue("Scheme Source", 1, RegistryValueKind.DWord); // 1 = esquema do usuário
        foreach (var (nome, arquivo) in arquivos) k.SetValue(nome, arquivo, RegistryValueKind.ExpandString);
        k.SetValue("CursorBaseSize", tamanhoBase, RegistryValueKind.DWord);
        Recarregar();
        DefinirTamanho(tamanhoBase);
    }

    /// <summary>Devolve os cursores originais (se houver backup) e apaga o backup. Seguro chamar sempre.</summary>
    public static bool Restaurar(string caminhoBackup)
    {
        if (!File.Exists(caminhoBackup)) return false;
        var b = JsonSerializer.Deserialize<Backup>(File.ReadAllText(caminhoBackup)) ?? new Backup();
        using (var k = Registry.CurrentUser.CreateSubKey(Chave, true))
        {
            foreach (var (nome, valor) in b.Textos)
            {
                if (valor is null) k.DeleteValue(nome, false);
                else k.SetValue(nome, valor, nome == "" ? RegistryValueKind.String : RegistryValueKind.ExpandString);
            }
            foreach (var (nome, valor) in b.Numeros)
            {
                if (valor is null) k.DeleteValue(nome, false);
                else k.SetValue(nome, valor.Value, RegistryValueKind.DWord);
            }
        }
        Recarregar();
        if (b.TamanhoPonteiro is int t) DefinirTamanho(t);
        File.Delete(caminhoBackup);
        return true;
    }

    private static void GuardarOriginais(string caminhoBackup)
    {
        if (File.Exists(caminhoBackup)) return; // o original é o que estava antes da PRIMEIRA aplicação
        var b = new Backup();
        using (var k = Registry.CurrentUser.OpenSubKey(Chave))
        {
            foreach (var nome in Nomes.Append(""))
                b.Textos[nome] = k?.GetValue(nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            foreach (var nome in Extras.Skip(1))
                b.Numeros[nome] = k?.GetValue(nome) is int v ? v : null;
        }
        b.TamanhoPonteiro = TamanhoAtual();
        Directory.CreateDirectory(Path.GetDirectoryName(caminhoBackup)!);
        var tmp = caminhoBackup + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(b));
        File.Move(tmp, caminhoBackup, true);
    }

    /// <summary>Faz o Windows reler os cursores do registro.</summary>
    /// <summary>
    /// Tamanho base do ponteiro (Windows 10 1903+), como o app Configurações faz. 0x2029 não é documentado;
    /// em versões que não o conhecem a chamada só falha e o tamanho fica o padrão.
    /// </summary>
    public static bool DefinirTamanho(int pixels) => SystemParametersInfo(0x2029, 0, (IntPtr)pixels, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

    public static void Recarregar() => SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
}
