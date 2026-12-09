using System.Diagnostics;
using Layerfold.Core;

namespace Layerfold.Interop;

/// <summary>
/// Processo vigia (o próprio Layerfold.exe com --vigia, ou o Layerfold.Guard.exe da bancada): espera o app
/// terminar e, se ele caiu sem restaurar o sistema, desfaz o que ficou aplicado. Não carrega interface.
/// </summary>
public static class Vigia
{
    /// <summary>Argumentos: --pai &lt;pid&gt; [--raiz &lt;pasta&gt;]. Devolve o código de saída.</summary>
    public static int Rodar(string[] args)
    {
        int i = Array.IndexOf(args, "--pai");
        if (i < 0 || i + 1 >= args.Length || !int.TryParse(args[i + 1], out int pid)) return 2;
        int r = Array.IndexOf(args, "--raiz");
        if (r >= 0 && r + 1 < args.Length) Caminhos.Raiz = args[r + 1];

        try
        {
            using var pai = Process.GetProcessById(pid);
            pai.WaitForExit();
        }
        catch (ArgumentException) { /* o app já terminou */ }

        try
        {
            var feito = Restos.Desfazer();
            if (feito.Count > 0)
            {
                Directory.CreateDirectory(Caminhos.Logs);
                File.AppendAllText(Path.Combine(Caminhos.Logs, "guard.log"),
                    $"[{DateTimeOffset.Now:O}] App encerrou sem restaurar; desfeito: {string.Join(", ", feito)}.\n");
            }
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(Path.Combine(Caminhos.Logs, "guard.log"), $"[{DateTimeOffset.Now:O}] {ex}\n"); } catch { }
            return 1;
        }
        return 0;
    }
}
