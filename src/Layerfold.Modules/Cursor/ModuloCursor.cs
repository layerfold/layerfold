using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;

namespace Layerfold.Modules.Cursor;

/// <summary>
/// Módulo 3 — temas de cursor. Gera os .cur em AppData e aponta o esquema do usuário (HKCU) para eles.
/// Os valores originais ficam em <see cref="Caminhos.BackupCursores"/> até a restauração.
/// </summary>
public sealed class ModuloCursor : IModulo
{
    private string _tema = "neon";
    private int _tamanho = 32;

    public DescritorModulo Descritor => CatalogoModulos.Cursor; // muda ao importar temas
    public bool SuportadoNesteSistema => true;
    public bool Ativo { get; private set; }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        _tema = e.Texto("tema", "neon");
        if (!GeradorCursores.Temas.Contains(_tema) && PacotesCursor.DoValor(_tema) is null && ImportadorCursores.Obter(_tema) is null) _tema = "neon";
        _tamanho = Math.Clamp((int)Math.Round(e.Numero("tamanho", 32) / 16) * 16, 32, 64);
        return Ativo ? Aplicar() : Task.CompletedTask;
    }

    public async Task Ativar()
    {
        await Aplicar();
        Ativo = true;
    }

    private Task Aplicar() => Task.Run(() =>
    {
        if (PacotesCursor.DoValor(_tema) is { } pacote)
        {
            Cursores.Aplicar(Caminhos.BackupCursores, pacote.Nome, PacotesCursor.Arquivos(pacote), _tamanho);
            return;
        }
        if (ImportadorCursores.Obter(_tema) is { } importado)
        {
            Cursores.Aplicar(Caminhos.BackupCursores, importado.Nome, ImportadorCursores.CaminhosAbsolutos(importado), _tamanho);
            return;
        }
        var arquivos = GeradorCursores.Gerar(Caminhos.Cursores, _tema, _tamanho);
        Cursores.Aplicar(Caminhos.BackupCursores, "Layerfold " + _tema, arquivos, _tamanho);
    });

    public Task Desativar() => Reverter();

    public Task Reverter()
    {
        Ativo = false;
        return Task.Run(() => Cursores.Restaurar(Caminhos.BackupCursores));
    }
}
