using System.IO;
using System.Windows.Threading;
using Layerfold.Core;

namespace Layerfold.Modules;

/// <summary>
/// Threads próprias (animação, widgets) não podem derrubar o app: um erro inesperado nelas é anotado em
/// logs\erros.log e a thread continua.
/// </summary>
internal static class ErrosThread
{
    public static void Proteger(Dispatcher d, string nome) => d.UnhandledException += (_, e) =>
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Logs);
            File.AppendAllText(Path.Combine(Caminhos.Logs, "erros.log"), $"[{DateTimeOffset.Now:O}] ({nome}) {e.Exception}\n\n");
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
        e.Handled = true;
    };
}
