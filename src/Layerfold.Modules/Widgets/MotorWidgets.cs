using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Layerfold.Core;
using Layerfold.Interop;

namespace Layerfold.Modules.Widgets;

/// <summary>
/// Mostra os widgets na área de trabalho: uma janela transparente por widget, numa thread própria (o painel
/// pode estar ocupado sem fazer o relógio engasgar). Nada no sistema é alterado: desligar é só fechar as janelas.
/// </summary>
public sealed class MotorWidgets
{
    public static MotorWidgets Instancia { get; } = new();

    private Dispatcher? _disp;
    private readonly Dictionary<string, JanelaWidget> _janelas = new();
    private OpcoesWidgets _opcoes = OpcoesWidgets.Padrao;
    private DispatcherTimer? _tique;
    private readonly LeituraSistema _leitor = new();
    private Leitura? _leitura;
    private Clima? _clima;
    private string? _estadoClima;
    private DateTime _proximoClima;
    private bool _buscandoClima;
    private InfoMidia? _midia;
    private bool _lendoMidia;
    private int _contador;
    private bool _naFrente;

    /// <summary>Quantos widgets estão na tela (diagnóstico).</summary>
    public int Abertos => _disp?.Invoke(() => _janelas.Count) ?? 0;

    /// <summary>Mostra os widgets ligados com estas opções (recria os que mudaram de aparência).</summary>
    public void Aplicar(OpcoesWidgets o)
    {
        GarantirThread();
        _disp!.Invoke(() => AplicarNaThread(o));
    }

    public void Parar() => _disp?.Invoke(() =>
    {
        _tique?.Stop(); _tique = null;
        foreach (var j in _janelas.Values) j.Fechar();
        _janelas.Clear();
    });

    /// <summary>Volta todos os widgets à posição inicial (coluna à direita da tela principal).</summary>
    public void RestaurarPosicoes()
    {
        try { File.Delete(Caminhos.Widgets); } catch (IOException) { }
        _disp?.Invoke(() => { foreach (var j in _janelas.Values) j.Fechar(); _janelas.Clear(); AplicarNaThread(_opcoes); });
    }

    private void AplicarNaThread(OpcoesWidgets o)
    {
        bool climaMudou = o.Cidade != _opcoes.Cidade || o.Fahrenheit != _opcoes.Fahrenheit;
        bool visualMudou = o with { Relogio = false, Calendario = false, Clima = false, Desempenho = false, Midia = false, Notas = false, Travado = false, Camada = "" }
                           != _opcoes with { Relogio = false, Calendario = false, Clima = false, Desempenho = false, Midia = false, Notas = false, Travado = false, Camada = "" };
        _opcoes = o;
        if (climaMudou) { _clima = null; _estadoClima = null; _proximoClima = default; }

        var posicoes = LerPosicoes();
        // Widgets novos sem posição guardada entram abaixo dos que já estão na tela (ou numa coluna à esquerda).
        var livre = new Vaga(_janelas.Values.Select(j => j.Area).ToList());
        foreach (var id in Widget.Ids)
        {
            bool ligado = o.Ligado(id);
            if (!ligado)
            {
                if (_janelas.Remove(id, out var j)) j.Fechar();
                continue;
            }
            if (_janelas.TryGetValue(id, out var existente))
            {
                if (visualMudou) existente.TrocarConteudo(CriarWidget(id));
                existente.Configurar(o.Camada, o.Travado);
            }
            else
            {
                var janela = new JanelaWidget(id, CriarWidget(id), SalvarPosicao);
                janela.Configurar(o.Camada, o.Travado);
                janela.Mostrar(posicoes.TryGetValue(id, out var p) ? p : null, livre);
                _janelas[id] = janela;
            }
        }

        if (_janelas.Count > 0 && _tique is null)
        {
            _tique = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Tique(), _disp!);
            _tique.Start();
        }
        else if (_janelas.Count == 0) { _tique?.Stop(); _tique = null; }
        Tique(forcar: true);
    }

    private Widget CriarWidget(string id)
    {
        var w = Widget.Criar(id, _opcoes);
        w.PedirAtualizacao = () => { _contador = 0; _ = LerMidia(); };
        return w;
    }

    private void Tique(bool forcar = false)
    {
        _contador++;
        // Só lê o que algum widget ligado usa.
        if (_janelas.ContainsKey("desempenho") && (forcar || _contador % 2 == 0)) _leitura = _leitor.Ler();
        if (_janelas.ContainsKey("clima") && DateTime.UtcNow >= _proximoClima) _ = LerClima();
        if (_janelas.ContainsKey("midia") && (forcar || _contador % 2 == 0)) _ = LerMidia();
        var ctx = new ContextoWidget { Agora = DateTime.Now, Sistema = _leitura, Clima = _clima, EstadoClima = _estadoClima, Midia = _midia };
        foreach (var j in _janelas.Values) j.Atualizar(ctx);
        if (_opcoes.Camada != "topo") AcompanharAreaDeTrabalho();
    }

    /// <summary>
    /// Na camada "área de trabalho" os widgets ficam embaixo das janelas. Quando a pessoa mostra a área de
    /// trabalho (Win+D, clique no desktop), eles sobem para ficar visíveis; ao voltar para um programa, descem.
    /// </summary>
    private void AcompanharAreaDeTrabalho()
    {
        var frente = JanelasExtra.Frente();
        var classe = frente == IntPtr.Zero ? "" : Janelas.Classe(frente);
        bool desktop = classe is "WorkerW" or "Progman";
        bool deles = _janelas.Values.Any(j => j.Hwnd == frente);
        if (deles) return;
        if (desktop != _naFrente)
        {
            _naFrente = desktop;
            foreach (var j in _janelas.Values) j.Camada(desktop);
        }
    }

    private async Task LerClima()
    {
        if (_buscandoClima) return;
        if (_opcoes.Cidade.Trim().Length == 0) { _estadoClima = TextosWidget.T("clima.semcidade"); _proximoClima = DateTime.UtcNow.AddMinutes(1); return; }
        _buscandoClima = true;
        try
        {
            var c = await ServicoClima.Obter(_opcoes.Cidade, _opcoes.Fahrenheit);
            _clima = c;
            _estadoClima = c is null ? TextosWidget.T("clima.naoachou") : null;
            _proximoClima = DateTime.UtcNow.AddMinutes(c is null ? 10 : 20);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            if (_clima is null) _estadoClima = TextosWidget.T("clima.erro");
            _proximoClima = DateTime.UtcNow.AddMinutes(3);
        }
        finally { _buscandoClima = false; }
        if (_janelas.TryGetValue("clima", out var j)) j.Atualizar(new ContextoWidget { Clima = _clima, EstadoClima = _estadoClima });
    }

    private async Task LerMidia()
    {
        if (_lendoMidia || FonteMidia.Atual is not { } f) return;
        _lendoMidia = true;
        try { _midia = await f.Ler(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { _midia = null; }
        finally { _lendoMidia = false; }
        if (_janelas.TryGetValue("midia", out var j)) j.Atualizar(new ContextoWidget { Midia = _midia });
    }

    // ------------------------------------------------------------------ posições

    private sealed record Ponto(int X, int Y);

    private static Dictionary<string, Ponto> LerPosicoes()
    {
        try
        {
            if (File.Exists(Caminhos.Widgets))
                return JsonSerializer.Deserialize<Dictionary<string, Ponto>>(File.ReadAllText(Caminhos.Widgets)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException) { }
        return new();
    }

    private void SalvarPosicao(string id, int x, int y)
    {
        var p = LerPosicoes();
        p[id] = new Ponto(x, y);
        try
        {
            Directory.CreateDirectory(Caminhos.Raiz);
            File.WriteAllText(Caminhos.Widgets, JsonSerializer.Serialize(p));
        }
        catch (IOException) { }
    }

    private void GarantirThread()
    {
        if (_disp is not null) return;
        using var pronto = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            _disp = Dispatcher.CurrentDispatcher;
            ErrosThread.Proteger(_disp, "widgets");
            pronto.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Layerfold.Widgets" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        pronto.Wait();
    }

    /// <summary>Acha lugar para widgets novos: coluna à direita da tela principal, de cima para baixo.</summary>
    private sealed class Vaga(List<Retangulo> ocupados)
    {
        public (int X, int Y) Proxima(Retangulo area, int w, int h)
        {
            const int margem = 24, folga = 16;
            int direita = area.Direita - margem;
            for (int coluna = 0; coluna < 6; coluna++)
            {
                int x = direita - w;
                // Na coluna, abaixo do último widget que a ocupa.
                int y = area.Topo + margem;
                foreach (var o in ocupados.Where(o => o.Direita > x && o.Esquerda < x + w))
                    y = Math.Max(y, o.Base + folga);
                if (y + h <= area.Base - margem)
                {
                    var r = new Retangulo { Esquerda = x, Topo = y, Direita = x + w, Base = y + h };
                    ocupados.Add(r);
                    return (x, y);
                }
                direita = x - folga; // não cabe: próxima coluna à esquerda
            }
            return (area.Direita - margem - w, area.Topo + margem);
        }
    }

    // ================================================================== janela de um widget

    private sealed class JanelaWidget
    {
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint f);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Retangulo r);
        private const uint SemTamanho = 0x1, SemMover = 0x2, SemAtivar = 0x10;
        private static readonly IntPtr Fundo = new(1), Topo = IntPtr.Zero;

        private readonly Window _janela;
        private readonly string _id;
        private readonly Action<string, int, int> _salvar;
        private Widget _widget;
        private string _camada = "area";
        private bool _travado, _naFrente, _arrastando;

        public IntPtr Hwnd { get; private set; }

        public JanelaWidget(string id, Widget w, Action<string, int, int> salvar)
        {
            _id = id; _widget = w; _salvar = salvar;
            _janela = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, Title = "Layerfold.Widget." + id,
                Content = w, FontFamily = VisualWidget.Fonte,
            };
            _janela.MouseLeftButtonDown += (_, e) =>
            {
                if (_travado || e.ButtonState != MouseButtonState.Pressed) return;
                _arrastando = true;
                try { _janela.DragMove(); } catch (InvalidOperationException) { }
                _arrastando = false;
                if (GetWindowRect(Hwnd, out var r)) _salvar(_id, r.Esquerda, r.Topo);
                Camada(_naFrente);
            };
        }

        public void Configurar(string camada, bool travado)
        {
            _camada = camada; _travado = travado;
            _janela.Topmost = camada == "topo";
            _janela.Cursor = travado ? null : Cursors.SizeAll;
            if (Hwnd != IntPtr.Zero) Camada(_naFrente);
        }

        public void TrocarConteudo(Widget w) { _widget = w; _janela.Content = w; }

        public Retangulo Area => GetWindowRect(Hwnd, out var r) ? r : default;

        public void Mostrar(object? posicao, Vaga livre)
        {
            Hwnd = new WindowInteropHelper(_janela).EnsureHandle();
            // Fora do Alt+Tab; o de notas recebe teclado, os outros não roubam o foco.
            long ex = Janelas.EstiloEx(Hwnd) | 0x80 /*TOOLWINDOW*/;
            if (_id != "notas") ex |= 0x08000000 /*NOACTIVATE*/;
            Janelas.SetWindowLongPtr(Hwnd, -20, new IntPtr(ex));
            HwndSource.FromHwnd(Hwnd)?.AddHook(Gancho);
            _janela.Show();
            var area = Telas.Listar().FirstOrDefault(t => t.Principal)?.AreaTrabalho;
            _janela.UpdateLayout();
            if (posicao is Ponto p && Telas.Listar().Any(t => p.X >= t.Area.Esquerda - 40 && p.X < t.Area.Direita - 40 && p.Y >= t.Area.Topo - 20 && p.Y < t.Area.Base - 40))
                SetWindowPos(Hwnd, IntPtr.Zero, p.X, p.Y, 0, 0, SemTamanho | SemAtivar | 0x4 /*NOZORDER*/);
            else if (area is { } a && GetWindowRect(Hwnd, out var r))
            {
                var (x, y) = livre.Proxima(a, r.Largura, r.Altura);
                SetWindowPos(Hwnd, IntPtr.Zero, x, y, 0, 0, SemTamanho | SemAtivar | 0x4);
                _salvar(_id, x, y);
            }
            Camada(false);
        }

        public void Atualizar(ContextoWidget c)
        {
            try { _widget.Atualizar(c); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { /* um widget com problema não derruba os outros */ }
        }

        /// <summary>Embaixo das janelas (ou por cima delas enquanto a área de trabalho está à frente).</summary>
        public void Camada(bool naFrente)
        {
            _naFrente = naFrente;
            if (Hwnd == IntPtr.Zero || _camada == "topo") return;
            SetWindowPos(Hwnd, naFrente ? Topo : Fundo, 0, 0, 0, 0, SemTamanho | SemMover | SemAtivar);
        }

        private IntPtr Gancho(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratado)
        {
            // WM_WINDOWPOSCHANGING: na camada da área de trabalho, não deixa subir acima das janelas.
            if (msg == 0x46 && _camada != "topo" && !_naFrente && !_arrastando)
            {
                var pos = Marshal.PtrToStructure<PosicaoJanela>(l);
                if ((pos.Flags & 0x4) == 0) { pos.Depois = Fundo; Marshal.StructureToPtr(pos, l, false); }
            }
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PosicaoJanela { public IntPtr Hwnd, Depois; public int X, Y, Cx, Cy; public uint Flags; }

        public void Fechar()
        {
            if (_widget is WidgetNotas n) n.SomenteLeitura = false; // grava o que faltar
            _janela.Close();
        }
    }
}
