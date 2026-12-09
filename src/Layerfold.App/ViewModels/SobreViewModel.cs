using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;

namespace Layerfold.App.ViewModels;

public sealed record Credito(string Nome, string Licenca, string Descricao, string Url);

public sealed partial class SobreViewModel
{
    public string Versao => Loc.F("Sobre.Versao",
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0");

    public IReadOnlyList<Credito> Creditos { get; } =
    [
        new("RoundedTB", "GPL-3.0", Loc.T("Cred.RoundedTB"), "https://github.com/torchgm/RoundedTB"),
        new("TranslucentTB", "GPL-3.0", Loc.T("Cred.TranslucentTB"), "https://github.com/TranslucentTB/TranslucentTB"),
        new("TaskbarX", "MIT", Loc.T("Cred.TaskbarX"), "https://github.com/ChrisAnd1998/TaskbarX"),
        new("FluentWpfCore", "MIT", Loc.T("Cred.FluentWpfCore"), "https://github.com/TwilightLemon/FluentWpfCore"),
        new("Windhawk", "GPL-3.0", Loc.T("Cred.Windhawk"), "https://github.com/ramensoftware/windhawk"),
        new("ExplorerPatcher", "GPL-2.0", Loc.T("Cred.ExplorerPatcher"), "https://github.com/valinet/ExplorerPatcher"),
        new("Open-Shell", "MIT", Loc.T("Cred.OpenShell"), "https://github.com/Open-Shell/Open-Shell-Menu"),
        new("EarTrumpet", "MIT", Loc.T("Cred.EarTrumpet"), "https://github.com/File-New-Project/EarTrumpet"),
        new("Lively Wallpaper", "GPL-3.0", Loc.T("Cred.Lively"), "https://github.com/rocksdanister/lively"),
        new("Fluent UI System Icons", "MIT", Loc.T("Cred.FluentIcons"), "https://github.com/microsoft/fluentui-system-icons"),
    ];

    /// <summary>Abre o NOTICE.md que acompanha o app (créditos completos e licenças).</summary>
    [RelayCommand]
    private static void AbrirCreditos()
    {
        // O NOTICE.md vem embutido no executável: extrai para a pasta de dados e abre.
        using var s = typeof(SobreViewModel).Assembly.GetManifestResourceStream("NOTICE.md");
        if (s is null) return;
        var arq = System.IO.Path.Combine(Layerfold.Core.Caminhos.Raiz, "NOTICE.md");
        System.IO.Directory.CreateDirectory(Layerfold.Core.Caminhos.Raiz);
        using (var f = System.IO.File.Create(arq)) s.CopyTo(f);
        Process.Start(new ProcessStartInfo(arq) { UseShellExecute = true });
    }

    [RelayCommand]
    private void AbrirLink(string url)
    {
        if (url.StartsWith("https://github.com/", StringComparison.Ordinal))
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
