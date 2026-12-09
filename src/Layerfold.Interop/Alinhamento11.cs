using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Layerfold.Interop;

/// <summary>
/// Windows 11: alinhamento nativo dos ícones da barra (HKCU\...\Explorer\Advanced\TaskbarAl: 1 = centro, 0 = esquerda),
/// o mesmo que o app Configurações altera. Guarda o valor original num arquivo até restaurar.
/// </summary>
public static class Alinhamento11
{
    private const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);

    public static void Definir(bool centro, string backup)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Chave, true);
        if (!File.Exists(backup))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
            File.WriteAllText(backup, k.GetValue("TaskbarAl") is int v ? v.ToString() : "ausente");
        }
        k.SetValue("TaskbarAl", centro ? 1 : 0, RegistryValueKind.DWord);
        Avisar();
    }

    public static bool Restaurar(string backup)
    {
        if (!File.Exists(backup)) return false;
        var original = File.ReadAllText(backup).Trim();
        using (var k = Registry.CurrentUser.CreateSubKey(Chave, true))
        {
            if (int.TryParse(original, out int v)) k.SetValue("TaskbarAl", v, RegistryValueKind.DWord);
            else k.DeleteValue("TaskbarAl", false);
        }
        File.Delete(backup);
        Avisar();
        return true;
    }

    /// <summary>Avisa o Explorer de que a configuração mudou (WM_SETTINGCHANGE "TraySettings").</summary>
    private static void Avisar() =>
        SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, "TraySettings", 0x2, 1000, out _);
}
