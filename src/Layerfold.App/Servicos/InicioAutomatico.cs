using Microsoft.Win32;

namespace Layerfold.App.Servicos;

/// <summary>Iniciar com o sistema via HKCU\...\Run (não precisa de administrador).</summary>
public static class InicioAutomatico
{
    private const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Nome = "Layerfold";

    public static bool Ativo
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Chave);
            return k?.GetValue(Nome) is string;
        }
    }

    public static void Definir(bool ativo)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Chave);
        if (ativo)
            k.SetValue(Nome, $"\"{Environment.ProcessPath}\" --bandeja");
        else if (k.GetValue(Nome) is not null)
            k.DeleteValue(Nome);
    }
}
