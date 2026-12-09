using System.IO;
using Layerfold.Core;

namespace Layerfold.App.Servicos;

/// <summary>Registro curto das ações do usuário (aplicar, reverter, perfis) em logs/atividade.log, para diagnóstico.</summary>
public static class Atividade
{
    private const long Limite = 512 * 1024;

    public static void Registrar(string texto)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Logs);
            var arq = Path.Combine(Caminhos.Logs, "atividade.log");
            if (File.Exists(arq) && new FileInfo(arq).Length > Limite) File.Move(arq, arq + ".1", true);
            File.AppendAllText(arq, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff}] {texto}\n");
        }
        catch { /* diagnóstico nunca derruba o app */ }
    }
}
