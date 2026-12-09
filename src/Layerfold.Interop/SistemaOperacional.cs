using Microsoft.Win32;

namespace Layerfold.Interop;

/// <summary>Detecta a versão real do sistema (RtlGetVersion não sofre com o "shim" de compatibilidade).</summary>
public static class SistemaOperacional
{
    private static readonly Lazy<(int Maior, int Build, int Revisao, string Versao)> _info = new(Ler);

    public static int Build => _info.Value.Build;
    public static int Revisao => _info.Value.Revisao;

    /// <summary>Ex.: "22H2" (vem do registro; vazio se não encontrado).</summary>
    public static string VersaoExibicao => _info.Value.Versao;

    public static bool EhWindows11 => _info.Value.Maior >= 10 && Build >= 22000;
    public static bool EhWindows10 => _info.Value.Maior == 10 && Build is >= 10240 and < 22000;

    /// <summary>A transparência do sistema ("Efeitos de transparência" nas configurações de cor).</summary>
    public static bool TransparenciaHabilitada
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("EnableTransparency") is not int v || v != 0;
        }
    }

    private static (int, int, int, string) Ler()
    {
        var info = new Nativo.OsVersionInfoEx { dwOSVersionInfoSize = System.Runtime.InteropServices.Marshal.SizeOf<Nativo.OsVersionInfoEx>() };
        Nativo.RtlGetVersion(ref info);
        int rev = 0;
        string versao = "";
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            rev = k?.GetValue("UBR") is int u ? u : 0;
            versao = k?.GetValue("DisplayVersion") as string ?? k?.GetValue("ReleaseId") as string ?? "";
        }
        catch { /* só leitura; falhar aqui não é grave */ }
        return (info.dwMajorVersion, info.dwBuildNumber, rev, versao);
    }
}
