using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace Layerfold.Interop;

/// <summary>Um valor do registro do usuário (HKCU) que um módulo altera.</summary>
/// <param name="Reiniciar">O Explorer só lê esse valor ao iniciar: mudar exige reiniciar a barra.</param>
/// <param name="Ausente">O que o Windows assume quando o valor não existe (para não gravar à toa).</param>
public sealed record ValorHkcu(string Chave, string Nome, RegistryValueKind Tipo, bool Reiniciar = false, object? Ausente = null);

/// <summary>
/// Escreve valores em HKCU guardando, antes da primeira mudança, o valor original de cada um num arquivo
/// (que sobrevive a quedas). Restaurar devolve exatamente o que havia — inclusive "não existia".
/// </summary>
public static class ValoresRegistro
{
    private sealed record Original(string Chave, string Nome, string Tipo, string? Texto, long? Numero, bool Reiniciar);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);

    public static object? Ler(ValorHkcu v)
    {
        using var k = Registry.CurrentUser.OpenSubKey(v.Chave);
        return k?.GetValue(v.Nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }

    /// <summary>Aplica os valores (null = apagar). Devolve se algum que exige reiniciar a barra mudou de fato.</summary>
    public static bool Escrever(string backup, IReadOnlyList<(ValorHkcu Valor, object? Novo)> itens)
    {
        Guardar(backup, itens.Select(i => i.Valor));
        bool reiniciar = false;
        foreach (var (v, novo) in itens)
        {
            if (Igual(Ler(v) ?? v.Ausente, novo ?? v.Ausente)) continue; // mesmo efeito: não grava
            using var k = Registry.CurrentUser.CreateSubKey(v.Chave, true);
            if (novo is null) k.DeleteValue(v.Nome, false);
            else k.SetValue(v.Nome, novo, v.Tipo);
            reiniciar |= v.Reiniciar;
        }
        return reiniciar;
    }

    /// <summary>Devolve os valores originais e apaga o backup. Devolve se é preciso reiniciar a barra (ou null se não havia backup).</summary>
    public static bool? Restaurar(string backup)
    {
        if (!File.Exists(backup)) return null;
        var lista = JsonSerializer.Deserialize<List<Original>>(File.ReadAllText(backup)) ?? [];
        bool reiniciar = false;
        foreach (var o in lista)
        {
            var v = new ValorHkcu(o.Chave, o.Nome, Enum.Parse<RegistryValueKind>(o.Tipo), o.Reiniciar);
            object? orig = o.Numero is long n ? (v.Tipo == RegistryValueKind.QWord ? n : (object)unchecked((int)n))
                : v.Tipo == RegistryValueKind.Binary && o.Texto is not null ? Convert.FromBase64String(o.Texto) : o.Texto;
            if (Igual(Ler(v), orig)) continue;
            using var k = Registry.CurrentUser.CreateSubKey(v.Chave, true);
            if (orig is null) k.DeleteValue(v.Nome, false);
            else k.SetValue(v.Nome, orig, v.Tipo);
            reiniciar |= v.Reiniciar;
        }
        File.Delete(backup);
        return reiniciar;
    }

    private static void Guardar(string backup, IEnumerable<ValorHkcu> valores)
    {
        var lista = File.Exists(backup) ? JsonSerializer.Deserialize<List<Original>>(File.ReadAllText(backup)) ?? [] : [];
        bool mudou = false;
        foreach (var v in valores)
        {
            if (lista.Any(o => o.Chave == v.Chave && o.Nome == v.Nome)) continue; // guarda só o PRIMEIRO original
            var atual = Ler(v);
            lista.Add(new Original(v.Chave, v.Nome, v.Tipo.ToString(), atual is byte[] bin ? Convert.ToBase64String(bin) : atual as string,
                atual is int i ? i : atual is long l ? l : null, v.Reiniciar));
            mudou = true;
        }
        if (!mudou) return;
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        var tmp = backup + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(lista));
        File.Move(tmp, backup, true);
    }

    private static bool Igual(object? a, object? b) => a switch
    {
        null => b is null,
        int i => b is int j && i == j,
        long l => b is long m && l == m,
        string s => b is string t && s == t,
        byte[] x => b is byte[] y && x.AsSpan().SequenceEqual(y),
        _ => Equals(a, b),
    };

    /// <summary>Avisa os programas (e o Explorer) de que uma configuração mudou.</summary>
    public static void Avisar(string area) => SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, area, 0x2, 1000, out _);

    /// <summary>
    /// Reinicia o Explorer (a barra de tarefas some por ~2 s). Necessário para opções que ele só lê ao iniciar.
    /// Pastas abertas no Explorer também fecham.
    /// </summary>
    public static void ReiniciarExplorer()
    {
        var barra = BarraTarefas.Encontrar().FirstOrDefault(b => b.Principal);
        if (barra is null) return;
        uint pid = Janelas.Processo(barra.Janela);
        try { using var p = Process.GetProcessById((int)pid); p.Kill(); p.WaitForExit(5000); }
        catch (ArgumentException) { }
        // O Windows reabre o Explorer sozinho; se não reabrir em 4 s, abrimos nós.
        for (int i = 0; i < 40; i++)
        {
            Thread.Sleep(100);
            if (BarraTarefas.Encontrar().Count > 0) return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }
}
