using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>
/// Thread dedicada com laço de mensagens Win32. Ganchos WinEvent "fora de contexto" e janelas de
/// sobreposição vivem aqui, longe da thread da interface (a interface nunca trava por causa deles).
/// </summary>
public sealed class LacoMensagens : IDisposable
{
    private const uint WM_APP_EXECUTAR = 0x8000 + 1, WM_QUIT = 0x0012;
    private readonly ConcurrentQueue<Action> _fila = new();
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _pronto = new();
    private uint _idThread;

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }

    [DllImport("user32.dll")] private static extern int GetMessage(out Msg m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint id, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

    public event Action<Exception>? Erro;

    public LacoMensagens(string nome)
    {
        _thread = new Thread(Rodar) { IsBackground = true, Name = nome };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _pronto.Wait();
    }

    public bool NaThread => Environment.CurrentManagedThreadId == _thread.ManagedThreadId;

    private void Rodar()
    {
        _idThread = GetCurrentThreadId();
        PeekMessage(out _, IntPtr.Zero, 0, 0, 0); // cria a fila de mensagens da thread
        _pronto.Set();
        while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0)
        {
            if (m.hwnd == IntPtr.Zero && m.message == WM_APP_EXECUTAR)
            {
                while (_fila.TryDequeue(out var a))
                {
                    try { a(); } catch (Exception ex) { Erro?.Invoke(ex); }
                }
                continue;
            }
            TranslateMessage(ref m);
            DispatchMessage(ref m);
        }
    }

    /// <summary>Executa na thread do laço e espera terminar.</summary>
    public Task Executar(Action acao)
    {
        if (NaThread) { acao(); return Task.CompletedTask; }
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _fila.Enqueue(() =>
        {
            try { acao(); tcs.SetResult(); }
            catch (Exception ex) { tcs.SetException(ex); }
        });
        PostThreadMessage(_idThread, WM_APP_EXECUTAR, IntPtr.Zero, IntPtr.Zero);
        return tcs.Task;
    }

    public void Dispose()
    {
        PostThreadMessage(_idThread, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(TimeSpan.FromSeconds(2));
    }
}

/// <summary>Ganchos de eventos de acessibilidade (WinEvent) fora de contexto: não injetam nada em outros processos.</summary>
public sealed class GanchoEventos : IDisposable
{
    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003, EVENT_SYSTEM_MOVESIZESTART = 0x000A, EVENT_SYSTEM_MOVESIZEEND = 0x000B,
        EVENT_SYSTEM_MINIMIZESTART = 0x0016, EVENT_SYSTEM_MINIMIZEEND = 0x0017,
        EVENT_OBJECT_CREATE = 0x8000, EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_HIDE = 0x8003,
        EVENT_OBJECT_REORDER = 0x8004, EVENT_OBJECT_LOCATIONCHANGE = 0x800B, EVENT_OBJECT_CLOAKED = 0x8017, EVENT_OBJECT_UNCLOAKED = 0x8018;
    private const uint WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2;

    public delegate void Callback(IntPtr hook, uint evento, IntPtr hwnd, int idObjeto, int idFilho, uint thread, uint tempo);

    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, Callback cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr h);

    private readonly Callback _cb; // mantém o delegate vivo
    private readonly List<IntPtr> _ganchos = new();

    /// <summary>Deve ser criado na thread de um <see cref="LacoMensagens"/>.</summary>
    public GanchoEventos(Action<uint, IntPtr, int, int> aoEvento, params (uint Min, uint Max)[] faixas) : this(aoEvento, 0, faixas) { }

    /// <summary>Só eventos do processo <paramref name="pid"/> (0 = todos).</summary>
    public GanchoEventos(Action<uint, IntPtr, int, int> aoEvento, uint pid, params (uint Min, uint Max)[] faixas)
    {
        _cb = (_, ev, h, obj, filho, _, _) => aoEvento(ev, h, obj, filho);
        foreach (var (min, max) in faixas)
        {
            var g = SetWinEventHook(min, max, IntPtr.Zero, _cb, pid, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            if (g == IntPtr.Zero) throw new InvalidOperationException("SetWinEventHook falhou.");
            _ganchos.Add(g);
        }
    }

    public void Dispose()
    {
        foreach (var g in _ganchos) UnhookWinEvent(g);
        _ganchos.Clear();
    }
}
