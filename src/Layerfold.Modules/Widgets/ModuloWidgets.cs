using System.Text.Json;
using System.Windows.Media;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;

namespace Layerfold.Modules.Widgets;

/// <summary>
/// Widgets na área de trabalho: relógio, calendário, clima, desempenho, mídia e notas. Não altera nada do
/// Windows (são janelas do próprio Layerfold), então desligar ou "Reverter tudo" é só fechá-las.
/// </summary>
public sealed class ModuloWidgets : IModulo
{
    public const string Id = "widgets";

    public static readonly DescritorModulo Desc = new(Id, "Mod.Widgets", "IcoWidgets", "Tag.Area",
    [
        new ConfigAlternar("relogio", "Wid.Relogio", true),
        new ConfigAlternar("calendario", "Wid.Calendario", false),
        new ConfigAlternar("clima", "Wid.Clima", false),
        new ConfigAlternar("desempenho", "Wid.Desempenho", true),
        new ConfigAlternar("midia", "Wid.Midia", false),
        new ConfigAlternar("notas", "Wid.Notas", false),
        new ConfigAlternar("segundos", "Wid.Segundos", false),
        new ConfigAlternar("h24", "Wid.H24", true),
        new ConfigTexto("cidade", "Wid.Cidade", "") { ChaveDica = "Wid.Cidade.Dica" },
        new ConfigSelecao("unidade", "Wid.Unidade", ["c", "f"], "c"),
        new ConfigSelecao("estilo", "Wid.Estilo", ["vidro", "escuro", "claro", "destaque"], "vidro"),
        new ConfigSlider("opacidade", "Wid.Opacidade", 30, 100, 85, 5, "%"),
        new ConfigSlider("escala", "Wid.Escala", 75, 150, 100, 5, "%"),
        new ConfigSelecao("camada", "Wid.Camada", ["area", "topo"], "area"),
        new ConfigAlternar("travado", "Wid.Travado", false),
    ]);

    private OpcoesWidgets _opcoes = OpcoesWidgets.Padrao;

    public DescritorModulo Descritor => Desc;
    public bool SuportadoNesteSistema => true;
    public bool Ativo { get; private set; }

    public static OpcoesWidgets Ler(EstadoModulo e)
    {
        uint cor = ModuloCores.CorDoApp;
        return new OpcoesWidgets(
            e.Logico("relogio", true), e.Logico("calendario", false), e.Logico("clima", false),
            e.Logico("desempenho", true), e.Logico("midia", false), e.Logico("notas", false),
            e.Logico("segundos", false), e.Logico("h24", true), e.Texto("cidade", ""), e.Texto("unidade", "c") == "f",
            e.Texto("estilo", "vidro"), e.Numero("opacidade", 85) / 100.0, e.Numero("escala", 100) / 100.0,
            e.Texto("camada", "area"), e.Logico("travado", false),
            Color.FromRgb((byte)(cor >> 16), (byte)(cor >> 8), (byte)cor));
    }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        _opcoes = Ler(new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) });
        return Ativo ? Task.Run(() => MotorWidgets.Instancia.Aplicar(_opcoes)) : Task.CompletedTask;
    }

    public async Task Ativar()
    {
        await Task.Run(() => MotorWidgets.Instancia.Aplicar(_opcoes));
        Ativo = true;
    }

    public Task Desativar() => Reverter();

    public Task Reverter()
    {
        Ativo = false;
        return Task.Run(MotorWidgets.Instancia.Parar);
    }
}
