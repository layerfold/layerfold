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
    public abstract DescritorModulo Descritor { get; }
    public bool SuportadoNesteSistema => true; // tudo em HKCU: Windows 10 e 11
    public bool Ativo { get; private set; }

    protected abstract void Aplicar();
    protected abstract void Restaurar();

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        Tema = CatalogoTemas.Obter(e.Texto("tema", CatalogoTemas.Todos[0].Id));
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
    public static readonly DescritorModulo Desc = new(Id, "Mod.Papel", "IcoPapel", "Tag.Tema", [OpcaoTema("Mod.Tema.Escolha")]);
    public override DescritorModulo Descritor => Desc;

    protected override void Aplicar()
    {
        var tela = Telas.Listar().FirstOrDefault(t => t.Principal);
        int w = Math.Clamp(tela?.Area.Largura ?? 1920, 800, 3840), h = Math.Clamp(tela?.Area.Altura ?? 1080, 600, 2160);
        var arq = GeradorPapelParede.Gerar(Tema, w, h, Caminhos.Temas);
        AparenciaSistema.DefinirPapel(Caminhos.BackupPapel, arq);
    }

    protected override void Restaurar() => AparenciaSistema.RestaurarPapel(Caminhos.BackupPapel);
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
            }
            catch (Exception) { /* sem problema: o módulo gera na hora de aplicar */ }
        }
    });
}
