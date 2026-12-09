using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Layerfold.Core;
using Microsoft.Win32;

namespace Layerfold.App.Servicos;

/// <param name="Detectar">Expressão procurada nos nomes dos programas instalados (null = não detecta).</param>
/// <param name="Winget">Identificador no winget, quando conhecido (instalação com um clique).</param>
/// <summary>Programa instalado: nome exibido e ícone (campo DisplayIcon do desinstalador), se houver.</summary>
public sealed record ProgramaInstalado(string Nome, string? Icone);

public sealed record AppCatalogo(string Nome, string Url, string Categoria, string? Nota = null, string? Detectar = null, string? Winget = null);

/// <summary>
/// "Apps para depois de formatar": links oficiais de download (baseado na página meus-apps do usuário),
/// detecção do que já está instalado e favoritos/visitados guardados em AppData.
/// </summary>
public static class CatalogoApps
{
    // Ids das categorias; o texto vem de "Apps.Cat.<id>" (traduzido).
    public const string CatApps = "apps", CatPerifericos = "perifericos", CatDev = "dev", CatSistema = "sistema";
    public static readonly string[] Categorias = [CatApps, CatPerifericos, CatDev, CatSistema];

    public static readonly IReadOnlyList<AppCatalogo> Todos =
    [
        new("Telegram", "https://desktop.telegram.org/", CatApps, null, "Telegram", "Telegram.TelegramDesktop"),
        new("ChatGPT", "https://openai.com/chatgpt/download/", CatApps, null, "^ChatGPT"),
        new("DeepSeek Chat", "https://chat.deepseek.com/", CatApps, "Apps.Nota.Web"),
        new("Discord", "https://discord.com/download", CatApps, null, "^Discord$", "Discord.Discord"),
        new("FiveM", "https://fivem.net/", CatApps, null, "FiveM"),
        new("Google Chrome", "https://www.google.com/chrome/", CatApps, null, "^Google Chrome", "Google.Chrome"),
        new("Lunar Client", "https://www.lunarclient.com/download", CatApps, null, "Lunar Client"),
        new("Mullvad VPN", "https://mullvad.net/en/download/vpn/windows", CatApps, null, "Mullvad VPN", "MullvadVPN.MullvadVPN"),
        new("OBS Studio", "https://obsproject.com/download", CatApps, null, "OBS Studio", "OBSProject.OBSStudio"),
        new("Ollama", "https://ollama.com/download/windows", CatApps, null, "^Ollama", "Ollama.Ollama"),
        new("Rockstar Games Launcher", "https://www.rockstargames.com/downloads", CatApps, null, "Rockstar Games Launcher"),
        new("Steam", "https://store.steampowered.com/about/", CatApps, null, "^Steam$", "Valve.Steam"),
        new("Spotify", "https://www.spotify.com/download/windows/", CatApps, null, "^Spotify", "Spotify.Spotify"),
        new("WinRAR", "https://www.win-rar.com/download.html", CatApps, null, "^WinRAR", "RARLab.WinRAR"),
        new("JoyToKey", "https://joytokey.net/en/download", CatApps, "Apps.Nota.Portatil"),

        new("HyperX NGENUITY", "https://hyperx.com/pages/ngenuity", CatPerifericos, null, "NGENUITY"),
        new("Logitech G HUB", "https://www.logitechg.com/en-us/innovation/g-hub.html", CatPerifericos, null, "G HUB", "Logitech.GHUB"),
        new("Razer Synapse", "https://www.razer.com/synapse-4", CatPerifericos, null, "Razer Synapse"),
        new("PlayStation Accessories", "https://controller.dl.playstation.net/controller/lang/en/2100004.html", CatPerifericos, null, "PlayStation"),
        new("NVIDIA App", "https://www.nvidia.com/en-us/software/nvidia-app/", CatPerifericos, null, "^NVIDIA (App|app)"),
        new("Painel de Controle NVIDIA", "https://apps.microsoft.com/detail/9nf8h0h7wmlt", CatPerifericos, "Apps.Nota.Loja"),

        new("Visual Studio Code", "https://code.visualstudio.com/download", CatDev, null, "Visual Studio Code", "Microsoft.VisualStudioCode"),
        new("Visual Studio", "https://visualstudio.microsoft.com/downloads/", CatDev, null, "^Visual Studio (Community|Professional|Enterprise)"),
        new("Node.js", "https://nodejs.org/en/download", CatDev, null, "^Node\\.js", "OpenJS.NodeJS.LTS"),
        new("Python", "https://www.python.org/downloads/windows/", CatDev, null, "^Python 3"),

        new(".NET 10 Desktop Runtime", "https://dotnet.microsoft.com/en-us/download/dotnet/10.0", CatSistema, "Apps.Nota.DotNet", "Windows Desktop Runtime - 10\\."),
        new("VC++ 2010 SP1", "https://www.microsoft.com/en-us/download/details.aspx?id=26999", CatSistema, "Apps.Nota.X64X86", "Visual C\\+\\+ 2010"),
        new("VC++ 2012 Update 4", "https://www.microsoft.com/en-us/download/details.aspx?id=30679", CatSistema, "Apps.Nota.X64X86", "Visual C\\+\\+ 2012"),
        new("VC++ 2013", "https://www.microsoft.com/en-us/download/details.aspx?id=40784", CatSistema, "Apps.Nota.X64X86", "Visual C\\+\\+ 2013"),
        new("VC++ 2015 a 2022+", "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist", CatSistema, "Apps.Nota.X64X86", "Visual C\\+\\+ (20(15|17|19|22)|v14)"),
    ];

    /// <summary>Nomes dos programas instalados (todas as visões do registro: 64/32 bits, máquina e usuário).</summary>
    /// <summary>Só para o vídeo de apresentação: lista fixa no lugar dos programas reais do PC.</summary>
    public static Func<List<ProgramaInstalado>>? Demonstracao { get; set; }

    public static List<ProgramaInstalado> ProgramasInstalados()
    {
        if (Demonstracao is { } demo) return demo();
        var nomes = new List<ProgramaInstalado>();
        const string Caminho = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (raiz, visao) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Registry64) })
        {
            try
            {
                using var b = RegistryKey.OpenBaseKey(raiz, visao);
                using var k = b.OpenSubKey(Caminho);
                if (k is null) continue;
                foreach (var s in k.GetSubKeyNames())
                {
                    using var sk = k.OpenSubKey(s);
                    if (sk?.GetValue("DisplayName") is string n && !string.IsNullOrWhiteSpace(n)) nomes.Add(new(n, sk.GetValue("DisplayIcon") as string));
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        }
        // Apps em pacote (MSIX/Loja): nomes dos pacotes do usuário ("NomeDoApp_1.2.3_x64__...").
        try
        {
            using var p = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            if (p is not null) nomes.AddRange(p.GetSubKeyNames().Select(n => new ProgramaInstalado(n.Split('_')[0], null)));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        return nomes;
    }

    /// <summary>O programa instalado que corresponde ao app (o que tiver ícone, se houver mais de um), ou null.</summary>
    public static ProgramaInstalado? Encontrar(AppCatalogo a, IReadOnlyList<ProgramaInstalado> instalados) =>
        a.Detectar is not { } re ? null
        : instalados.Where(p => Regex.IsMatch(p.Nome, re, RegexOptions.IgnoreCase)).OrderByDescending(p => p.Icone is not null).FirstOrDefault();

    /// <summary>Se o winget (Instalador de Aplicativo) existe neste PC.</summary>
    public static bool TemWinget() =>
        File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe"));

    // ---- favoritos e visitados

    private sealed class Marcas
    {
        public HashSet<string> Favoritos { get; set; } = [];
        public HashSet<string> Visitados { get; set; } = [];
    }

    private static string Arquivo => Path.Combine(Caminhos.Raiz, "apps.json");
    private static Marcas? _marcas;
    private static Marcas M => _marcas ??= Ler();

    private static Marcas Ler()
    {
        try { return File.Exists(Arquivo) ? JsonSerializer.Deserialize<Marcas>(File.ReadAllText(Arquivo)) ?? new() : new(); }
        catch (Exception ex) when (ex is IOException or JsonException) { return new(); }
    }

    private static void Salvar()
    {
        try { ArquivoSeguro.Gravar(Arquivo, JsonSerializer.Serialize(M)); } catch (IOException) { }
    }

    public static bool Favorito(string nome) => M.Favoritos.Contains(nome);
    public static bool Visitado(string nome) => M.Visitados.Contains(nome);
    public static void DefinirFavorito(string nome, bool sim) { if (sim) M.Favoritos.Add(nome); else M.Favoritos.Remove(nome); Salvar(); }
    public static void MarcarVisitado(string nome) { if (M.Visitados.Add(nome)) Salvar(); }
    public static void LimparVisitados() { M.Visitados.Clear(); Salvar(); }
}
