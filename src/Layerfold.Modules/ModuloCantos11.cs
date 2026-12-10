using System.Runtime.InteropServices;
using System.Text.Json;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;

namespace Layerfold.Modules;

/// <summary>
/// Windows 11: os cantos arredondados já são nativos. Este módulo serve para DESATIVÁ-LOS (cantos retos)
/// ou deixá-los menores, pela preferência oficial do DWM (DWMWA_WINDOW_CORNER_PREFERENCE), janela por janela.
/// Ao desligar, cada janela volta ao padrão do sistema.
/// </summary>
public sealed class ModuloCantos11 : IModulo
{
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int Padrao = 0, Retos = 1, Pequenos = 3;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);

    public static readonly DescritorModulo Desc = new(IdsModulo.Cantos, "Mod.Cantos11", "IcoCantos", "Tag.Mvp",
    [
        new ConfigSelecao("estilo", "Mod.Cantos11.Estilo", ["retos", "pequenos"], "retos") { ChaveAviso = "Aviso.Cantos11" },
    ]);

    private readonly HashSet<IntPtr> _tocadas = new();
    private LacoMensagens? _laco;
    private GanchoEventos? _gancho;
    private int _preferencia = Retos;

    public DescritorModulo Descritor => Desc;
    public bool SuportadoNesteSistema => SistemaOperacional.EhWindows11;
    public bool Ativo { get; private set; }

    /// <summary>Quantas janelas aceitaram a preferência (diagnóstico).</summary>
    public int Aplicadas { get; private set; }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        _preferencia = e.Texto("estilo", "retos") == "pequenos" ? Pequenos : Retos;
        return Ativo && _laco is { } l ? l.Executar(AplicarTodas) : Task.CompletedTask;
    }

    public async Task Ativar()
    {
        if (!SuportadoNesteSistema) return;
        _laco ??= new LacoMensagens("Layerfold.Cantos11");
        await _laco.Executar(() =>
        {
            _gancho = new GanchoEventos(AoEvento, (GanchoEventos.EVENT_OBJECT_SHOW, GanchoEventos.EVENT_OBJECT_SHOW));
            AplicarTodas();
        });
        Ativo = true;
    }

    public Task Desativar() => Reverter();

    public async Task Reverter()
    {
        Ativo = false;
        if (_laco is not { } l) return;
        await l.Executar(() =>
        {
            _gancho?.Dispose(); _gancho = null;
            foreach (var h in _tocadas) if (Janelas.IsWindow(h)) Definir(h, Padrao);
            _tocadas.Clear();
        });
        l.Dispose();
        _laco = null;
    }

    private void AoEvento(uint ev, IntPtr h, int obj, int filho)
    {
        if (obj == 0 && Candidata(h)) Definir(h, _preferencia);
    }

    private void AplicarTodas()
    {
        Aplicadas = 0;
        foreach (var h in Janelas.TodasDeNivelSuperior())
            if (Candidata(h)) Definir(h, _preferencia);
    }

    private static bool Candidata(IntPtr h) =>
        Janelas.IsWindow(h) && Janelas.IsWindowVisible(h) && Janelas.EhRaiz(h)
        && (Janelas.Estilo(h) & Janelas.WS_CAPTION) == Janelas.WS_CAPTION;

    private void Definir(IntPtr h, int valor)
    {
        if (DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, ref valor, sizeof(int)) == 0)
        {
            if (valor != Padrao) { _tocadas.Add(h); Aplicadas++; }
        }
    }
}
