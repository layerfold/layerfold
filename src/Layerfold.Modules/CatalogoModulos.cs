using Layerfold.Core.Modulos;
using Layerfold.Interop;
using Layerfold.Modules.Cursor;

namespace Layerfold.Modules;

/// <summary>Ids estáveis dos módulos (aparecem nos perfis JSON; não renomear).</summary>
public static class IdsModulo
{
    public const string Cantos = "cantos";
    public const string BarraFlutuante = "barra-flutuante";
    public const string BarraTransparente = "barra-transparente";
    public const string IconesCentralizados = "icones-centralizados";
    public const string Cursor = "cursor";
    public const string ItensBarra = Barra.ModuloItensBarra.Id;
    public const string Cores = ModuloCores.Id;
    public const string Papel = Temas.ModuloPapelParede.Id;
    public const string PapelAnimado = Animado.ModuloPapelAnimado.Id;
    public const string IconesSistema = Temas.ModuloIconesSistema.Id;
    public const string Sons = Temas.ModuloSons.Id;
    public const string Widgets = Layerfold.Modules.Widgets.ModuloWidgets.Id;
}

public static class CatalogoModulos
{
    private static readonly bool W11 = SistemaOperacional.EhWindows11;

    /// <summary>No Windows 11 o módulo de cantos serve para desativá-los (são nativos); no 10 fica bloqueado.</summary>
    public static DescritorModulo Cantos => W11 ? ModuloCantos11.Desc : CantosRegiao;

    /// <summary>Cantos por região (Windows 10). Bloqueado no app; usado só pela bancada de testes.</summary>
    public static readonly DescritorModulo CantosRegiao = new(IdsModulo.Cantos, "Mod.Cantos", "IcoCantos", "Tag.Mvp",
    [
        new ConfigSlider("raio", "Mod.Cantos.Raio", 2, 16, 8),
        new ConfigSelecao("suavizacao", "Mod.Cantos.Suavizacao", ["suave", "nitida"], "suave"),
        new ConfigAlternar("maximizadas", "Mod.Cantos.Maximizadas", false),
        // Janelas com barra de título desenhada pelo sistema (Explorer, apps clássicos): no Windows 10 o
        // DWM ignora a região na barra de título, então só os cantos de baixo podem ser arredondados.
        new ConfigSelecao("classicas", "Mod.Cantos.Classicas", ["ignorar", "inferiores"], "ignorar") { ChaveAviso = "Aviso.Cantos.Classicas" },
    ]);

    public static readonly DescritorModulo BarraFlutuante = new(IdsModulo.BarraFlutuante, "Mod.Flutuante", "IcoFlutuante", "Tag.Barra",
        Com(
        [
            new ConfigSelecao("estilo", "Mod.Flutuante.Estilo", ["inteira", "dividida"], "inteira")
                { ChaveAviso = W11 ? "Aviso.Flutuante.Dividida11" : "Aviso.Flutuante.Dividida" },
            new ConfigSlider("margem", "Mod.Flutuante.Margem", 0, 24, 8) { ChaveAviso = "Aviso.Flutuante.Margem" },
            new ConfigSlider("raio", "Mod.Flutuante.Raio", 0, 24, 12),
        ], null)); // só na tela principal: menos risco nas outras telas

    public static readonly DescritorModulo BarraTransparente = new(IdsModulo.BarraTransparente, "Mod.Transparente", "IcoTransparente", "Tag.Barra",
        Com(
        [
            new ConfigSelecao("efeito", "Mod.Transparente.Efeito", ["transparente", "desfoque", "acrilico"], "acrilico"),
            new ConfigSlider("opacidade", "Mod.Transparente.Opacidade", 0, 100, 40, 5, "%"),
            new ConfigAlternar("opacaMaximizada", "Mod.Transparente.OpacaMaximizada", true) { ChaveAviso = "Aviso.Transparente.Maximizada" },
        ], OpcaoTelas("Mod.Telas")));

    public static readonly DescritorModulo IconesCentralizados = new(IdsModulo.IconesCentralizados, "Mod.Centro", "IcoCentro", "Tag.Barra",
        W11
            // No Windows 11 o alinhamento é nativo e vale para todas as telas.
            ? [new ConfigAlternar("animar", "Mod.Centro.Animar", true) { ChaveAviso = "Aviso.Centro.Nativo11" }]
            : Com([new ConfigAlternar("animar", "Mod.Centro.Animar", true)], OpcaoTelas("Mod.Telas")));

    /// <summary>Itens da barra: os padrões são o estado atual do sistema, lido ao abrir o app.</summary>
    public static readonly DescritorModulo ItensBarra = Barra.ModuloItensBarra.CriarDescritor();

    /// <summary>Cores do sistema: idem.</summary>
    public static readonly DescritorModulo Cores = ModuloCores.CriarDescritor();

    /// <summary>O módulo de cursor muda quando o usuário importa um tema; por isso é recriável.</summary>
    public static DescritorModulo Cursor { get; private set; } = CriarCursor();

    /// <summary>Relê os temas importados (depois de importar ou remover um).</summary>
    public static DescritorModulo AtualizarTemasCursor() => Cursor = CriarCursor();

    private static DescritorModulo CriarCursor()
    {
        var importados = ImportadorCursores.Listar();
        // Ordem: temas do Layerfold, pacotes incluídos (livres) e os importados pela pessoa.
        var opcoes = GeradorCursores.Temas.Concat(PacotesCursor.Todos.Select(p => p.Valor)).Concat(importados.Select(t => t.Valor)).ToList();
        return new(IdsModulo.Cursor, "Mod.Cursor", "IcoCursor", "Tag.Cursor",
        [
            new ConfigSelecao("tema", "Mod.Cursor.Tema", opcoes, "neon")
            {
                Rotulos = PacotesCursor.Todos.ToDictionary(p => p.Valor, p => p.Nome + " · " + p.Autor)
                    .Concat(importados.ToDictionary(t => t.Valor, t => t.Nome + " ⇣")).ToDictionary(kv => kv.Key, kv => kv.Value),
            },
            new ConfigSlider("tamanho", "Mod.Cursor.Tamanho", 32, 64, 32, 16, "px") { ChaveAviso = "Aviso.Cursor.Tamanho" },
        ]);
    }

    /// <summary>Papel de parede (temas + fotos guardadas) e animado (temas animados + GIFs/vídeos): mudam ao baixar ou importar.</summary>
    public static DescritorModulo PapelParede { get; private set; } = Temas.ModuloPapelParede.CriarDescritor();
    public static DescritorModulo PapelAnimado { get; private set; } = Animado.ModuloPapelAnimado.CriarDescritor();

    public static void AtualizarPapeis()
    {
        PapelParede = Temas.ModuloPapelParede.CriarDescritor();
        PapelAnimado = Animado.ModuloPapelAnimado.CriarDescritor();
    }

    public static IReadOnlyList<DescritorModulo> Todos => [PapelParede, PapelAnimado, Widgets.ModuloWidgets.Desc, Temas.ModuloIconesSistema.Desc, Temas.ModuloSons.Desc, Cores, Cursor, Cantos, BarraFlutuante, BarraTransparente, IconesCentralizados, ItensBarra];

    /// <summary>
    /// "Em qual tela": só aparece com mais de um monitor. Os monitores são identificados pelo nome do
    /// dispositivo (\\.\DISPLAYn), que se mantém entre execuções.
    /// </summary>
    public static ConfigSelecao? OpcaoTelas(string chaveTexto)
    {
        List<InfoTela> telas;
        try { telas = Telas.Listar(); } catch { return null; }
        if (telas.Count < 2) return null;
        var principal = telas.First(t => t.Principal);
        var rotulos = new Dictionary<string, string>();
        int n = 1;
        foreach (var t in telas)
        {
            string lado = TextosModulos.Traduzir(t.Principal ? "Telas.Principal" : t.Area.Esquerda < principal.Area.Esquerda ? "Telas.Esquerda" : t.Area.Esquerda > principal.Area.Esquerda ? "Telas.Direita" : "Telas.Outra");
            rotulos[t.Dispositivo] = TextosModulos.F("Telas.Rotulo", n++, t.Area.Largura, t.Area.Altura, lado);
        }
        return new ConfigSelecao("telas", chaveTexto, ["todas", "principal", .. telas.Select(t => t.Dispositivo)], "todas") { Rotulos = rotulos };
    }

    private static DefinicaoConfig[] Com(DefinicaoConfig[] itens, DefinicaoConfig? extra) => extra is null ? itens : [extra, .. itens];

    /// <summary>
    /// Cria os módulos. No Windows 11: cantos já são nativos; a transparência da barra (XAML) não aceita
    /// o método sem injeção; flutuante e ícones centralizados funcionam (estes pelo ajuste nativo).
    /// </summary>
    public static IReadOnlyList<IModulo> Criar() =>
    [
        // Aparência do sistema (Windows 10 e 11)
        new Temas.ModuloPapelParede(),
        new Animado.ModuloPapelAnimado(),
        new Widgets.ModuloWidgets(),
        new Temas.ModuloIconesSistema(),
        new Temas.ModuloSons(),
        new ModuloCores(),
        new Cursor.ModuloCursor(),
        // Janelas e barra
        W11 ? new ModuloCantos11() : new ModuloCantos(suportado: false), // Windows 10: bloqueado (recurso nativo do 11)
        new Barra.ModuloBarraFlutuante(true),
        new Barra.ModuloBarraTransparente(!W11),
        new Barra.ModuloIconesCentralizados(true),
        new Barra.ModuloItensBarra(),
    ];
}
