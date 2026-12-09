using Layerfold.Interop;

namespace Layerfold.App;

/// <summary>
/// Ponto de entrada. Com --vigia o mesmo executável vira o processo vigia (sem interface), assim o
/// Layerfold é distribuído como um único .exe.
/// </summary>
public static class Programa
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--vigia")) return Vigia.Rodar(args);
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
