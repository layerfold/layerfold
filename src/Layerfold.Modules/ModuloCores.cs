using System.Globalization;
using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;
using Microsoft.Win32;

namespace Layerfold.Modules;

/// <summary>
/// "Cores do sistema": modo claro/escuro, transparência e cor de destaque do Windows, pelas mesmas chaves que o
/// app Configurações grava em HKCU. O padrão de cada opção é o estado atual; os originais ficam guardados.
/// </summary>
public sealed class ModuloCores : IModulo
{
    public const string Id = "cores-sistema";
    private const string Pers = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string Dwm = @"Software\Microsoft\Windows\DWM";
    private const string Acc = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    private const string Desk = @"Control Panel\Desktop";

    private static readonly ValorHkcu AppsClaros = new(Pers, "AppsUseLightTheme", RegistryValueKind.DWord, false, 1);
    private static readonly ValorHkcu SistemaClaro = new(Pers, "SystemUsesLightTheme", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu Transparencia = new(Pers, "EnableTransparency", RegistryValueKind.DWord, false, 1);
    private static readonly ValorHkcu CorNaBarra = new(Pers, "ColorPrevalence", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu CorNosTitulos = new(Dwm, "ColorPrevalence", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu Automatica = new(Desk, "AutoColorization", RegistryValueKind.DWord, false, 0);
    private static readonly ValorHkcu AccentColor = new(Dwm, "AccentColor", RegistryValueKind.DWord);
    private static readonly ValorHkcu ColorizationColor = new(Dwm, "ColorizationColor", RegistryValueKind.DWord);
    private static readonly ValorHkcu ColorizationAfterglow = new(Dwm, "ColorizationAfterglow", RegistryValueKind.DWord);
    private static readonly ValorHkcu AccentColorMenu = new(Acc, "AccentColorMenu", RegistryValueKind.DWord);
    private static readonly ValorHkcu StartColorMenu = new(Acc, "StartColorMenu", RegistryValueKind.DWord);
    private static readonly ValorHkcu AccentPalette = new(Acc, "AccentPalette", RegistryValueKind.Binary);

    /// <summary>Paleta parecida com a do Windows 10 (Configurações › Cores).</summary>
    public static readonly (string Id, uint Rgb)[] Paleta =
    [
        ("azul", 0x0078D7), ("azul-ceu", 0x0099BC), ("ciano", 0x00B7C3), ("verde", 0x10893E), ("menta", 0x00CC6A),
        ("amarelo", 0xFFB900), ("laranja", 0xF7630C), ("vermelho", 0xE81123), ("rosa", 0xE3008C),
        ("roxo", 0x8764B8), ("lilas", 0x744DA9), ("grafite", 0x515C6B),
    ];

    /// <summary>Cor de destaque escolhida no Layerfold (o app informa ao iniciar e quando muda).</summary>
    public static uint CorDoApp { get; set; } = 0x4CC2FF;

    private static int? N(ValorHkcu v) => ValoresRegistro.Ler(v) is int i ? i : null;

    public static DescritorModulo CriarDescritor()
    {
        string P(string c) => "Mod.Cores." + c;
        return new(Id, "Mod.Cores", "IcoCores", "Tag.Sistema",
        [
            new ConfigSelecao("modoApps", P("ModoApps"), ["escuro", "claro"], N(AppsClaros) == 0 ? "escuro" : "claro"),
            new ConfigSelecao("modoSistema", P("ModoSistema"), ["escuro", "claro"], N(SistemaClaro) == 1 ? "claro" : "escuro"),
            new ConfigSelecao("destaque", P("Destaque"), ["atual", "automatica", "layerfold", .. Paleta.Select(p => p.Id), .. Temas.CatalogoTemas.Ids.Select(t => "tema-" + t)], "atual")
                { ChaveAviso = "Aviso.Cores.Destaque" },
            new ConfigAlternar("transparencia", P("Transparencia"), N(Transparencia) != 0),
            new ConfigAlternar("corNaBarra", P("CorNaBarra"), N(CorNaBarra) == 1),
            new ConfigAlternar("corNosTitulos", P("CorNosTitulos"), N(CorNosTitulos) == 1),
        ]);
    }

    private EstadoModulo _valores = new();

    public DescritorModulo Descritor => CatalogoModulos.Cores;
    public bool SuportadoNesteSistema => true; // as mesmas chaves valem no 10 e no 11
    public bool Ativo { get; private set; }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        _valores = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        return Ativo ? Aplicar() : Task.CompletedTask;
    }

    public async Task Ativar() { await Aplicar(); Ativo = true; }
    public Task Desativar() => Reverter();

    public Task Reverter()
    {
        Ativo = false;
        return Task.Run(() =>
        {
            if (ValoresRegistro.Restaurar(Caminhos.BackupCores) is null) return;
            if (ValoresRegistro.Ler(ColorizationColor) is int c) CoresSistema.AtualizarDwm((uint)c & 0xFFFFFF);
            Avisar();
        });
    }

    private Task Aplicar() => Task.Run(() =>
    {
        var d = Descritor;
        bool Padrao(string c) => d.Configuracoes.OfType<ConfigAlternar>().First(a => a.Chave == c).Padrao;
        var itens = new List<(ValorHkcu, object?)>
        {
            (AppsClaros, _valores.Texto("modoApps", "escuro") == "claro" ? 1 : 0),
            (SistemaClaro, _valores.Texto("modoSistema", "escuro") == "claro" ? 1 : 0),
            (Transparencia, _valores.Logico("transparencia", Padrao("transparencia")) ? 1 : 0),
            (CorNaBarra, _valores.Logico("corNaBarra", Padrao("corNaBarra")) ? 1 : 0),
            (CorNosTitulos, _valores.Logico("corNosTitulos", Padrao("corNosTitulos")) ? 1 : 0),
        };
        uint? cor = _valores.Texto("destaque", "atual") switch
        {
            "atual" => null,
            "automatica" => null,
            "layerfold" => CorDoApp,
            var tt when tt.StartsWith("tema-") => Temas.CatalogoTemas.Obter(tt[5..]).Destaque,
            var id => Paleta.FirstOrDefault(p => p.Id == id).Rgb is var rgb && rgb != 0 ? rgb : null,
        };
        string destaque = _valores.Texto("destaque", "atual");
        if (destaque == "automatica") itens.Add((Automatica, 1));
        if (cor is uint c)
        {
            var tons = CoresSistema.Tons(c);
            itens.Add((Automatica, 0));
            itens.Add((AccentColor, CoresSistema.Abgr(c)));
            itens.Add((ColorizationColor, CoresSistema.Argb(c)));
            itens.Add((ColorizationAfterglow, CoresSistema.Argb(c)));
            itens.Add((AccentColorMenu, CoresSistema.Abgr(tons[4])));
            itens.Add((StartColorMenu, CoresSistema.Abgr(tons[5])));
            itens.Add((AccentPalette, CoresSistema.Paleta(c)));
        }
        ValoresRegistro.Escrever(Caminhos.BackupCores, itens);
        if (cor is uint nova) CoresSistema.AtualizarDwm(nova);
        Avisar();
    });

    /// <summary>Faz o Windows, a barra e os apps relerem cores e tema (como o app Configurações faz).</summary>
    private static void Avisar()
    {
        ValoresRegistro.Avisar("ImmersiveColorSet");
        ValoresRegistro.Avisar("WindowsThemeElement");
    }

    public static uint? LerHex(string hex) =>
        uint.TryParse(hex.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v & 0xFFFFFF : null;
}
