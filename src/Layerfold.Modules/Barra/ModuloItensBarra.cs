using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;
using Microsoft.Win32;

namespace Layerfold.Modules.Barra;

/// <summary>
/// "Itens da barra" (Windows 10): relógio, ícones do sistema, notificações e botões da barra, pelas mesmas
/// chaves do registro do usuário que o Windows usa (Configurações e políticas de HKCU). O valor inicial de cada
/// opção é o estado atual do sistema; os originais ficam guardados até restaurar.
/// </summary>
public sealed class ModuloItensBarra : IModulo
{
    private const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string Pol = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string Exp = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
    private const string Busca = @"Software\Microsoft\Windows\CurrentVersion\Search";
    private const string Push = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
    private const string Feeds = @"Software\Microsoft\Windows\CurrentVersion\Feeds";
    private const string Intl = @"Control Panel\International";

    private static readonly ValorHkcu Relogio = new(Pol, "HideClock", RegistryValueKind.DWord, true);
    // Último argumento: o que o Windows assume quando o valor não existe.
    private static readonly ValorHkcu Segundos = new(Adv, "ShowSecondsInSystemClock", RegistryValueKind.DWord, true, 0);
    private static readonly ValorHkcu Volume = new(Pol, "HideSCAVolume", RegistryValueKind.DWord, true);
    private static readonly ValorHkcu Rede = new(Pol, "HideSCANetwork", RegistryValueKind.DWord, true);
    private static readonly ValorHkcu Energia = new(Pol, "HideSCAPower", RegistryValueKind.DWord, true);
    private static readonly ValorHkcu Central = new(Pol, "DisableNotificationCenter", RegistryValueKind.DWord, true);
    private static readonly ValorHkcu MeetNow = new(Pol, "HideSCAMeetNow", RegistryValueKind.DWord, true);
    private static readonly ValorHkcu Toasts = new(Push, "ToastEnabled", RegistryValueKind.DWord, false, 1);
    private static readonly ValorHkcu AutoTray = new(Exp, "EnableAutoTray", RegistryValueKind.DWord, true, 1);
    private static readonly ValorHkcu VisaoTarefas = new(Adv, "ShowTaskViewButton", RegistryValueKind.DWord, false, 1);
    private static readonly ValorHkcu Pessoas = new(Adv + @"\People", "PeopleBand", RegistryValueKind.DWord, true, 0);
    private static readonly ValorHkcu Pequenos = new(Adv, "TaskbarSmallIcons", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu ModoBusca = new(Busca, "SearchboxTaskbarMode", RegistryValueKind.DWord, false, 2);
    private static readonly ValorHkcu Noticias = new(Feeds, "ShellFeedsTaskbarViewMode", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu HoraCurta = new(Intl, "sShortTime", RegistryValueKind.String);
    private static readonly ValorHkcu HoraLonga = new(Intl, "sTimeFormat", RegistryValueKind.String);

    private static int? N(ValorHkcu v) => ValoresRegistro.Ler(v) is int i ? i : null;
    private static bool TemNoticias => Registry.CurrentUser.OpenSubKey(Feeds) is { } k && k.GetValue(Noticias.Nome) is not null;

    /// <summary>Descritor com os valores ATUAIS do sistema como padrão (ligar o módulo não muda nada sozinho).</summary>
    public static DescritorModulo CriarDescritor()
    {
        string P(string c) => "Mod.Itens." + c;
        var itens = new List<DefinicaoConfig>
        {
            new ConfigSelecao("formatoHora", P("FormatoHora"), ["24h", "12h"],
                (ValoresRegistro.Ler(HoraCurta) as string ?? "HH:mm").Contains('H') ? "24h" : "12h"),
            new ConfigAlternar("segundos", P("Segundos"), N(Segundos) == 1) { ChaveAviso = "Aviso.Itens.Reinicia" },
            new ConfigAlternar("relogio", P("Relogio"), N(Relogio) != 1) { ChaveAviso = "Aviso.Itens.Reinicia" },
            new ConfigAlternar("volume", P("Volume"), N(Volume) != 1),
            new ConfigAlternar("rede", P("Rede"), N(Rede) != 1),
            new ConfigAlternar("energia", P("Energia"), N(Energia) != 1) { ChaveAviso = "Aviso.Itens.Energia" },
            new ConfigAlternar("todosIcones", P("TodosIcones"), N(AutoTray) == 0),
            new ConfigAlternar("central", P("Central"), N(Central) != 1),
            new ConfigAlternar("notificacoes", P("Notificacoes"), N(Toasts) != 0),
            new ConfigSelecao("pesquisa", P("Pesquisa"), ["caixa", "icone", "oculta"], (N(ModoBusca) ?? 2) switch { 0 => "oculta", 1 => "icone", _ => "caixa" }),
            new ConfigAlternar("visaoTarefas", P("VisaoTarefas"), N(VisaoTarefas) != 0),
            new ConfigAlternar("pessoas", P("Pessoas"), N(Pessoas) == 1),
            new ConfigAlternar("meetNow", P("MeetNow"), N(MeetNow) != 1),
            new ConfigAlternar("iconesPequenos", P("IconesPequenos"), N(Pequenos) == 1),
        };
        if (TemNoticias)
            itens.Add(new ConfigSelecao("noticias", P("Noticias"), ["completo", "icone", "oculto"], (N(Noticias) ?? 0) switch { 1 => "icone", 2 => "oculto", _ => "completo" }));
        return new DescritorModulo(Id, "Mod.Itens", "IcoItens", "Tag.Barra", itens);
    }

    public const string Id = "barra-itens";
    private EstadoModulo _valores = new();

    public DescritorModulo Descritor => CatalogoModulos.ItensBarra;
    public bool SuportadoNesteSistema { get; } = !SistemaOperacional.EhWindows11;
    public bool Ativo { get; private set; }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        _valores = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        return Ativo ? Aplicar() : Task.CompletedTask;
    }

    public async Task Ativar()
    {
        if (!SuportadoNesteSistema) return;
        await Aplicar();
        Ativo = true;
    }

    public Task Desativar() => Reverter();

    public Task Reverter()
    {
        Ativo = false;
        return Task.Run(() =>
        {
            if (ValoresRegistro.Restaurar(Caminhos.BackupItensBarra) is not { } reiniciar) return;
            Avisar(reiniciar);
        });
    }

    private Task Aplicar() => Task.Run(() =>
    {
        bool L(string c, bool p) => _valores.Logico(c, p);
        object? Esconde(bool mostrar) => mostrar ? null : 1; // política: 1 esconde; sem valor = padrão (mostra)
        var desc = Descritor;
        bool Padrao(string c) => desc.Configuracoes.OfType<ConfigAlternar>().First(a => a.Chave == c).Padrao;

        bool h24 = _valores.Texto("formatoHora", "24h") == "24h";
        var itens = new List<(ValorHkcu, object?)>
        {
            (HoraCurta, h24 ? "HH:mm" : "h:mm tt"),
            (HoraLonga, h24 ? "HH:mm:ss" : "h:mm:ss tt"),
            (Segundos, L("segundos", Padrao("segundos")) ? 1 : 0),
            (Relogio, Esconde(L("relogio", true))),
            (Volume, Esconde(L("volume", true))),
            (Rede, Esconde(L("rede", true))),
            (Energia, Esconde(L("energia", true))),
            (Central, Esconde(L("central", true))),
            (MeetNow, Esconde(L("meetNow", true))),
            (AutoTray, L("todosIcones", Padrao("todosIcones")) ? 0 : 1),
            (Toasts, L("notificacoes", true) ? 1 : 0),
            (VisaoTarefas, L("visaoTarefas", true) ? 1 : 0),
            (Pessoas, L("pessoas", Padrao("pessoas")) ? 1 : 0),
            (Pequenos, L("iconesPequenos", Padrao("iconesPequenos")) ? 1 : 0),
            (ModoBusca, _valores.Texto("pesquisa", "caixa") switch { "oculta" => 0, "icone" => 1, _ => 2 }),
        };
        // O formato da hora só é gravado se for diferente do atual (evita reescrever o regional sem necessidade).
        var atualCurta = ValoresRegistro.Ler(HoraCurta) as string ?? "";
        if (atualCurta.Contains('H') == h24) itens.RemoveAll(i => i.Item1 == HoraCurta || i.Item1 == HoraLonga);
        if (TemNoticias)
            itens.Add((Noticias, _valores.Texto("noticias", "completo") switch { "icone" => 1, "oculto" => 2, _ => 0 }));

        bool reiniciar = ValoresRegistro.Escrever(Caminhos.BackupItensBarra, itens);
        Avisar(reiniciar);
    });

    private static void Avisar(bool reiniciar)
    {
        ValoresRegistro.Avisar("intl");
        ValoresRegistro.Avisar("TraySettings");
        ValoresRegistro.Avisar("Policy");
        if (reiniciar) ValoresRegistro.ReiniciarExplorer();
    }
}
