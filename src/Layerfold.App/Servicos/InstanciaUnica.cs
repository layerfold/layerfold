namespace Layerfold.App.Servicos;

/// <summary>Garante uma única instância; a segunda apenas pede para a primeira mostrar a janela.</summary>
public sealed class InstanciaUnica : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _evento;
    private readonly CancellationTokenSource _cts = new();

    public bool EhPrimeira { get; }

    /// <param name="sufixo">Distingue instâncias com pasta de dados própria (--raiz), usada em testes.</param>
    public InstanciaUnica(string sufixo = "")
    {
        _mutex = new Mutex(true, @"Local\Layerfold.Instancia" + sufixo, out bool nova);
        EhPrimeira = nova;
        _evento = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Layerfold.Mostrar" + sufixo);
    }

    public void SinalizarPrimeira() => _evento.Set();

    public void OuvirPedidos(Action aoPedir)
    {
        var t = new Thread(() =>
        {
            while (!_cts.IsCancellationRequested)
            {
                if (WaitHandle.WaitAny([_evento, _cts.Token.WaitHandle]) == 0) aoPedir();
            }
        }) { IsBackground = true, Name = "Layerfold.InstanciaUnica" };
        t.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (EhPrimeira) _mutex.ReleaseMutex();
        _mutex.Dispose();
        _evento.Dispose();
    }
}
