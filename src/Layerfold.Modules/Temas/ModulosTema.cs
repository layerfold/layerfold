using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;

namespace Layerfold.Modules.Temas;

/// <summary>Base dos módulos de tema: uma opção "tema", aplicação em segundo plano e restauração.</summary>
public abstract class ModuloTemaBase : IModulo
{
    protected Tema Tema { get; private set; } = CatalogoTemas.Todos[0];
    /// <summary>Valor bruto escolhido (id do tema, ou "foto:&lt;id&gt;" no papel de parede).</summary>
    protected string Valor { get; private set; } = CatalogoTemas.Todos[0].Id;
    /// <summary>Todos os valores do módulo (tela, proporção, cores…).</summary>
    protected EstadoModulo Valores { get; private set; } = new();
    public abstract DescritorModulo Descritor { get; }
    public bool SuportadoNesteSistema => true; // tudo em HKCU: Windows 10 e 11
    public bool Ativo { get; private set; }

    protected abstract void Aplicar();
    protected abstract void Restaurar();

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        Valores = e;
        Valor = e.Texto("tema", CatalogoTemas.Todos[0].Id);
        Tema = CatalogoTemas.Obter(Valor);
        return Ativo ? Task.Run(Aplicar) : Task.CompletedTask;
    }

    public async Task Ativar() { await Task.Run(Aplicar); Ativo = true; }
    public Task Desativar() => Reverter();
    public Task Reverter() { Ativo = false; return Task.Run(Restaurar); }

    protected static ConfigSelecao OpcaoTema(string chaveTexto) =>
        new("tema", chaveTexto, CatalogoTemas.Ids, CatalogoTemas.Todos[0].Id);
}

/// <summary>Papel de parede do tema, gerado na resolução da tela principal.</summary>
public sealed class ModuloPapelParede : ModuloTemaBase
{
    public const string Id = "papel-parede";
    /// <summary>Opções: os temas e as fotos guardadas (biblioteca 4K ou importadas).</summary>
    public static DescritorModulo CriarDescritor()
    {
        var fotos = Animado.BibliotecaPapeis.Listar(Animado.TipoPapel.Foto);
        var opcoes = CatalogoTemas.Ids.Concat(fotos.Select(f => "foto:" + f.Id)).ToList();
        var itens = new List<DefinicaoConfig>
        {
            new ConfigSelecao("tema", "Mod.Tema.Escolha", opcoes, CatalogoTemas.Todos[0].Id) { Rotulos = fotos.ToDictionary(f => "foto:" + f.Id, f => "🖼 " + f.Nome) },
        };
        if (CatalogoModulos.OpcaoTelas("Mod.Telas") is { } telas) itens.Add(telas);
        itens.AddRange(Animado.ModuloPapelAnimado.OpcoesImagem(animado: false));
        return new(Id, "Mod.Papel", "IcoPapel", "Tag.Tema", itens);
    }

    public override DescritorModulo Descritor => CatalogoModulos.PapelParede;

    protected override void Aplicar()
    {
        string origem;
        if (Valor.StartsWith("foto:") && Animado.BibliotecaPapeis.Obter(Animado.TipoPapel.Foto, Valor[5..]) is { } foto)
            origem = foto.Caminho(Animado.TipoPapel.Foto);
        else
        {
            var tela = Telas.Listar().FirstOrDefault(t => t.Principal);
            int w = Math.Clamp(tela?.Area.Largura ?? 1920, 800, 3840), h = Math.Clamp(tela?.Area.Altura ?? 1080, 600, 2160);
            origem = GeradorPapelParede.Gerar(Tema, w, h, Caminhos.Temas);
        }
        var cor = Animado.ModuloPapelAnimado.LerCor(Valores);
        var imagem = cor.EhNeutro ? origem : ComCor(origem, cor);
        // Guarda o tipo de fundo (imagem, cor, apresentação) e aplica por monitor, com a posição escolhida.
        AparenciaSistema.ProtegerCache(Caminhos.BackupPapel);
        ValoresRegistro.Escrever(Caminhos.BackupPapel, [(AparenciaSistema.TipoFundo, 0), (AparenciaSistema.Papel, ValoresRegistro.Ler(AparenciaSistema.Papel))]);
        PapelPorTela.Definir(Caminhos.BackupPapelTelas, imagem, Valores.Texto("telas", "todas"), Valores.Texto("proporcao", "preencher"));
    }

    /// <summary>Gera (com cache) uma cópia da imagem com o ajuste de cor.</summary>
    private static string ComCor(string origem, AjusteCor cor)
    {
        var chave = $"{System.IO.Path.GetFileNameWithoutExtension(origem)}-cor-{cor.Brilho:0.00}-{cor.Contraste:0.00}-{cor.Saturacao:0.00}-{cor.Matiz:0}".Replace(',', '.');
        var destino = System.IO.Path.Combine(Caminhos.Temas, chave + ".png");
        if (System.IO.File.Exists(destino)) return destino;
        System.IO.Directory.CreateDirectory(Caminhos.Temas);
        var png = Arquivos.EmSta(() =>
        {
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit(); img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; img.UriSource = new Uri(origem); img.EndInit(); img.Freeze();
            return Arquivos.Png(cor.Aplicar(img));
        });
        System.IO.File.WriteAllBytes(destino, png);
        return destino;
    }

    protected override void Restaurar()
    {
        // Registro primeiro (tipo de fundo); depois a imagem de cada monitor. Sem dados por monitor
        // (estado de versões antigas), repinta com o papel de parede do registro.
        bool registro = ValoresRegistro.Restaurar(Caminhos.BackupPapel) is not null;
        if (!PapelPorTela.Restaurar(Caminhos.BackupPapelTelas) && registro) AparenciaSistema.RepintarPapel();
    }
}

/// <summary>Ícones da área de trabalho (Este Computador, pasta do usuário, Rede, Lixeira).</summary>
public sealed class ModuloIconesSistema : ModuloTemaBase
{
    public const string Id = "icones-sistema";
    public static readonly DescritorModulo Desc = new(Id, "Mod.Icones", "IcoIcones", "Tag.Tema", [OpcaoTema("Mod.Tema.Escolha")]);
    public override DescritorModulo Descritor => Desc;

    protected override void Aplicar() => AparenciaSistema.DefinirIcones(Caminhos.BackupIcones, GeradorIcones.Gerar(Tema, Caminhos.Temas));
    protected override void Restaurar() => AparenciaSistema.RestaurarIcones(Caminhos.BackupIcones);
}

/// <summary>Esquema de sons do sistema (bipe, avisos, erro, notificações, dispositivos).</summary>
public sealed class ModuloSons : ModuloTemaBase
{
    public const string Id = "sons";
    public static readonly DescritorModulo Desc = new(Id, "Mod.Sons", "IcoSons", "Tag.Tema",
        [new ConfigSelecao("tema", "Mod.Tema.Escolha", CatalogoTemas.Ids, CatalogoTemas.Todos[0].Id) { ChaveAviso = "Aviso.Sons" }]);
    public override DescritorModulo Descritor => Desc;

    protected override void Aplicar()
    {
        AparenciaSistema.DefinirSons(Caminhos.BackupSons, GeradorSons.Gerar(Tema, Caminhos.Temas));
        // Toca a notificação do tema para a pessoa ouvir como ficou.
        try { new System.Media.SoundPlayer(GeradorSons.Gerar(Tema, Caminhos.Temas)["Notification.Default"]).Play(); } catch { }
    }

    protected override void Restaurar() => AparenciaSistema.RestaurarSons(Caminhos.BackupSons);
}

/// <summary>Gera antes (em segundo plano) os arquivos de todos os temas, para "Aplicar tema" ser imediato.</summary>
public static class PreparoTemas
{
    private static Task? _tarefa;

    public static Task Preparar() => _tarefa ??= Task.Run(() =>
    {
        var tela = Telas.Listar().FirstOrDefault(t => t.Principal);
        int w = Math.Clamp(tela?.Area.Largura ?? 1920, 800, 3840), h = Math.Clamp(tela?.Area.Altura ?? 1080, 600, 2160);
        foreach (var t in CatalogoTemas.Todos)
        {
            try
            {
                GeradorPapelParede.Gerar(t, w, h, Caminhos.Temas);
                GeradorIcones.Gerar(t, Caminhos.Temas);
                GeradorSons.Gerar(t, Caminhos.Temas);
                MiniaturaTema.Gerar(t);
            }
            catch (Exception) { /* sem problema: o módulo gera na hora de aplicar */ }
        }
    });
}
