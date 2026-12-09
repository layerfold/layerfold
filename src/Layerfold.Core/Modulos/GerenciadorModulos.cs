using Layerfold.Core.Estado;

namespace Layerfold.Core.Modulos;

/// <summary>
/// Aplica uma fotografia de estado aos módulos, mantendo o journal em dia.
/// Erros de um módulo não impedem os demais e são devolvidos para a interface exibir.
/// </summary>
public sealed class GerenciadorModulos(IReadOnlyList<IModulo> modulos, string caminhoJournal)
{
    private readonly SemaphoreSlim _trava = new(1, 1);

    public IReadOnlyList<IModulo> Modulos { get; } = modulos;
    public JournalEstado Journal { get; } = JournalEstado.Carregar(caminhoJournal);

    /// <summary>Verdadeiro se a última sessão terminou sem restaurar o sistema.</summary>
    public bool PrecisaRecuperar => Journal.Sujo && !Journal.EncerramentoLimpo;

    public EstadoModulos EstadoAplicado => Journal.Aplicado;

    public async Task<IReadOnlyList<(IModulo Modulo, Exception Erro)>> Aplicar(EstadoModulos alvo)
    {
        await _trava.WaitAsync();
        var erros = new List<(IModulo, Exception)>();
        try
        {
            // Grava a intenção antes de tocar no sistema.
            Journal.Sujo = true;
            Journal.EncerramentoLimpo = false;
            Journal.Salvar(caminhoJournal);

            foreach (var m in Modulos.Where(m => m.SuportadoNesteSistema))
            {
                var e = alvo.Obter(m.Descritor.Id);
                try
                {
                    if (e.Ativo)
                    {
                        await m.Configurar(e.Valores);
                        if (!m.Ativo) await m.Ativar();
                    }
                    else if (m.Ativo)
                    {
                        await m.Desativar();
                    }
                }
                catch (Exception ex)
                {
                    erros.Add((m, ex));
                    try { await m.Reverter(); } catch { /* reverter nunca pode derrubar o app */ }
                }
            }

            Journal.Aplicado = alvo.Clonar();
            foreach (var (m, _) in erros) Journal.Aplicado.Modulos.Remove(m.Descritor.Id);
            Journal.Sujo = Journal.Aplicado.QuantidadeAtivos > 0;
            Journal.Salvar(caminhoJournal);
        }
        finally { _trava.Release(); }
        return erros;
    }

    /// <summary>"Reverter tudo": restaura o sistema e esquece o estado aplicado.</summary>
    public Task ReverterTudo() => Restaurar(esquecerAplicado: true, encerramentoLimpo: false);

    /// <summary>
    /// Recuperação após fechamento anormal: restaura o sistema, mas lembra o que estava aplicado
    /// para o usuário decidir se quer reaplicar.
    /// </summary>
    public Task Recuperar() => Restaurar(esquecerAplicado: false, encerramentoLimpo: false);

    /// <summary>Ao sair do app: restaura o sistema e marca encerramento limpo. O estado é reaplicado na próxima abertura.</summary>
    public Task Encerrar() => Restaurar(esquecerAplicado: false, encerramentoLimpo: true);

    private async Task Restaurar(bool esquecerAplicado, bool encerramentoLimpo)
    {
        await _trava.WaitAsync();
        try
        {
            // Reverte todos, mesmo os que acham que estão desligados.
            foreach (var m in Modulos)
            {
                try { await m.Reverter(); } catch { /* segue revertendo os demais */ }
            }
            if (esquecerAplicado) Journal.Aplicado = new EstadoModulos();
            Journal.Backups.Clear();
            Journal.Sujo = false;
            Journal.EncerramentoLimpo = encerramentoLimpo;
            Journal.Salvar(caminhoJournal);
        }
        finally { _trava.Release(); }
    }
}
