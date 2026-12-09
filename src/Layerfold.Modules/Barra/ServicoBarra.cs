using System.IO;
using Layerfold.Core;
using Layerfold.Core.Geometria;
using Layerfold.Interop;

namespace Layerfold.Modules.Barra;

/// <param name="Estilo">"inteira" (uma barra com pontas arredondadas) ou "dividida" (Iniciar, apps e notificações em pílulas).</param>
/// <param name="Telas">"todas", "principal" ou o dispositivo de um monitor (ex.: \\.\DISPLAY2).</param>
public sealed record ConfigFlutuante(int Margem, int Raio, string Estilo = "inteira", string Telas = "todas");
public sealed record ConfigTransparencia(string Efeito, int Opacidade, bool OpacaMaximizada, string Telas = "todas");
public sealed record ConfigCentro(bool Animar, string Telas = "todas");

/// <summary>
/// Serviço único por trás dos três módulos da barra (flutuante, transparente, ícones centralizados).
/// Uma thread própria segue o Explorer por ganchos WinEvent (sem injeção) e reaplica o que o Explorer desfaz.
///
/// - Flutuante: região arredondada na janela da barra (SetWindowRgn); no modo dividido, união de três pílulas
///   (ideia do "split mode" do RoundedTB, GPL; implementação própria).
/// - Transparente: SetWindowCompositionAttribute; o Explorer às vezes reseta, então reaplicamos em eventos
///   e numa checagem leve a cada 1 s.
/// - Centralizados: move a lista de botões (MSTaskListWClass) dentro do pai (mesma ideia do TaskbarX, MIT),
///   medindo os botões por MSAA (oleacc), bem mais leve que UI Automation.
/// Cada módulo pode valer para todas as telas, só a principal ou um monitor específico.
/// </summary>
public sealed class ServicoBarra
{
    public static ServicoBarra Instancia { get; } = new();

    private readonly object _trava = new();
    private LacoMensagens? _laco;
    private GanchoEventos? _ganchoExplorer, _ganchoGlobal;
    private Timer? _timer;
    private uint _pidExplorer;
    private List<InfoBarra> _barras = new();

    private ConfigFlutuante? _flutuante;
    private ConfigTransparencia? _transparencia;
    private ConfigCentro? _centro;

    // estado aplicado, por barra
    private readonly Dictionary<IntPtr, string> _regiaoAplicada = new();
    private readonly Dictionary<IntPtr, (int Esq, int Dir)> _extensao = new(); // botões dos apps (coordenadas de tela)
    private readonly HashSet<IntPtr> _efeitoNormal = new();     // barras devolvidas ao efeito do Explorer
    private readonly HashSet<IntPtr> _jaAplicouEfeito = new();  // barras em que pusemos efeito nosso
    private readonly Dictionary<IntPtr, int> _deslocamento = new(); // lista de tarefas → x aplicado
    private readonly HashSet<IntPtr> _maximizadas = new();
    private int _centroPendente, _medidaPendente, _ticks;
    private volatile bool _medindo;

    /// <summary>Contadores para diagnóstico de desempenho.</summary>
    public long EventosExplorer, EventosGlobais, Medicoes, Checagens, Reaplicacoes;
    public TimeSpan TempoChecagem, TempoMedicao, TempoMaximizada;

    public event Action<Exception>? Erro;

    private ServicoBarra() { }

    public Task DefinirFlutuante(ConfigFlutuante? c) => Mudar(() => _flutuante = c);
    public Task DefinirTransparencia(ConfigTransparencia? c) => Mudar(() => _transparencia = c);
    public Task DefinirCentro(ConfigCentro? c) => Mudar(() => _centro = c);

    private static bool Vale(string? telas, InfoBarra b) => telas switch
    {
        null or "" or "todas" => true,
        "principal" => b.Principal,
        _ => string.Equals(telas, b.Tela, StringComparison.OrdinalIgnoreCase),
    };

    private bool Dividida(InfoBarra b) => _flutuante is { Estilo: "dividida" } f && Vale(f.Telas, b);

    private async Task Mudar(Action a)
    {
        LacoMensagens laco;
        lock (_trava)
        {
            a();
            _laco ??= Iniciar();
            laco = _laco;
        }
        await laco.Executar(() => AplicarTudo(forcar: true));
        if (_flutuante is null && _transparencia is null && _centro is null) Parar();
    }

    private LacoMensagens Iniciar()
    {
        var laco = new LacoMensagens("Layerfold.Barra");
        laco.Erro += ex => Erro?.Invoke(ex);
        laco.Executar(() =>
        {
            _ganchoGlobal = new GanchoEventos(AoEventoGlobal,
                (GanchoEventos.EVENT_SYSTEM_FOREGROUND, GanchoEventos.EVENT_SYSTEM_FOREGROUND),
                // Sem LOCATIONCHANGE global: ele recebe cada movimento do mouse. Maximizar é detectado aqui
                // (fim de arrasto, minimizar, foco) e na checagem de 1 s.
                (GanchoEventos.EVENT_SYSTEM_MOVESIZESTART, GanchoEventos.EVENT_SYSTEM_MOVESIZEEND),
                (GanchoEventos.EVENT_SYSTEM_MINIMIZESTART, GanchoEventos.EVENT_SYSTEM_MINIMIZEEND),
                (GanchoEventos.EVENT_OBJECT_CLOAKED, GanchoEventos.EVENT_OBJECT_UNCLOAKED));
        }).Wait();
        _timer = new Timer(_ => _laco?.Executar(Checagem), null, 1000, 1000);
        return laco;
    }

    private void Parar()
    {
        LacoMensagens? laco;
        lock (_trava)
        {
            if (_flutuante is not null || _transparencia is not null || _centro is not null) return;
            laco = _laco; _laco = null;
        }
        _timer?.Dispose(); _timer = null;
        if (laco is null) return;
        laco.Executar(() =>
        {
            _ganchoGlobal?.Dispose(); _ganchoGlobal = null;
            _ganchoExplorer?.Dispose(); _ganchoExplorer = null;
            _pidExplorer = 0;
        }).Wait();
        laco.Dispose();
    }

    // ------------------------------------------------------------------ eventos

    /// <summary>A cada 1 s: confere barras (Explorer reiniciado?) e reaplica o efeito que o Explorer pode ter desfeito.</summary>
    private void Checagem()
    {
        Checagens++;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _ticks++;
            AplicarTudo(forcar: false);
            if (_ticks % 10 == 0) // rede de segurança: a cada 10 s
            {
                if (_centro is not null) PedirCentro();
                if (_flutuante is { Estilo: "dividida" }) PedirMedida();
            }
        }
        finally { TempoChecagem += sw.Elapsed; }
    }

    private void AoEventoGlobal(uint ev, IntPtr h, int obj, int filho)
    {
        EventosGlobais++;
        if (obj != 0 || _transparencia is null) return;
        if (ev == GanchoEventos.EVENT_SYSTEM_FOREGROUND) { AplicarTransparencia(); return; }
        if (!_transparencia.OpacaMaximizada) return;
        // Só reavalia quando alguma janela entra ou sai do estado "maximizada e visível".
        bool max = Janelas.IsWindow(h) && Janelas.IsWindowVisible(h) && !Janelas.IsIconic(h) && Janelas.IsZoomed(h) && !Janelas.Oculta(h);
        if (max ? _maximizadas.Add(h) : _maximizadas.Remove(h)) AplicarTransparencia();
    }

    private void AoEventoExplorer(uint ev, IntPtr h, int obj, int filho)
    {
        EventosExplorer++;
        bool posicao = ev == GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE;
        // Qualquer mudança dentro do Explorer pode ter resetado o efeito ou mudado os botões.
        if (_transparencia is not null && !posicao) AplicarTransparencia();
        if (_centro is not null)
        {
            // Botões criados/removidos mudam a largura. Movimento da lista só importa se o Explorer a
            // reposicionou (os nossos próprios movimentos também geram este evento e não devem realimentar).
            if (!posicao) PedirCentro();
            else if (_deslocamento.TryGetValue(h, out int x) && _barras.FirstOrDefault(b => b.ListaTarefas == h) is { } b
                     && Math.Abs(BarraTarefas.PosicaoNoPai(h, b.PaiLista).X - x) > 1) PedirCentro();
        }
        if (_flutuante is not null)
        {
            if (posicao && _barras.Any(b => b.Janela == h)) AplicarFlutuante();
            else if (!posicao && _flutuante.Estilo == "dividida" && _centro is null) PedirMedida();
        }
    }

    // ------------------------------------------------------------------ aplicação

    private void AplicarTudo(bool forcar)
    {
        try
        {
            var atuais = BarraTarefas.Encontrar();
            bool mudou = !atuais.Select(b => b.Janela).SequenceEqual(_barras.Select(b => b.Janela));
            _barras = atuais;
            if (mudou)
            {
                // Explorer reiniciado ou monitores mudaram: esquece o estado aplicado.
                _regiaoAplicada.Clear(); _extensao.Clear(); _efeitoNormal.Clear(); _jaAplicouEfeito.Clear();
                _deslocamento.Clear(); _maximizadas.Clear();
                forcar = true;
            }
            var pid = _barras.Count > 0 ? Janelas.Processo(_barras[0].Janela) : 0;
            if (pid != _pidExplorer)
            {
                _ganchoExplorer?.Dispose(); _ganchoExplorer = null;
                _pidExplorer = pid;
                if (pid != 0)
                    _ganchoExplorer = new GanchoEventos(AoEventoExplorer, pid,
                        (GanchoEventos.EVENT_OBJECT_CREATE, GanchoEventos.EVENT_OBJECT_REORDER),
                        (GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE, GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE));
            }
            AplicarFlutuante(medir: forcar);
            AplicarTransparencia();
            RestaurarCentroForaDoAlvo();
            if (_centro is not null && forcar) PedirCentro();
            GravarRegistro();
            AtualizarMarca();
        }
        catch (Exception ex) { Erro?.Invoke(ex); }
    }

    // ---- flutuante

    private void AplicarFlutuante(bool medir = false)
    {
        foreach (var b in _barras)
        {
            var f = _flutuante;
            if (f is null || !Vale(f.Telas, b) || !BarraTarefas.Horizontal(b.Janela))
            {
                if (_regiaoAplicada.Remove(b.Janela)) Regioes.Remover(b.Janela);
                continue;
            }
            if (f.Estilo == "dividida" && (medir || !_extensao.ContainsKey(b.Janela))) Medir(b);
            var pilulas = CalcularPilulas(b, f);
            if (pilulas.Count == 0) continue;
            var chave = string.Join(";", pilulas);
            if (_regiaoAplicada.TryGetValue(b.Janela, out var atual) && atual == chave) continue;
            var partes = pilulas.Select(p => Regioes.Criar(p.X, p.Y, p.W, p.H, new MascaraCanto(p.Raio), 0.5)).ToList();
            if (Regioes.Aplicar(b.Janela, Regioes.Unir(partes))) _regiaoAplicada[b.Janela] = chave;
        }
        foreach (var h in _regiaoAplicada.Keys.Except(_barras.Select(b => b.Janela)).ToList()) _regiaoAplicada.Remove(h);
    }

    private readonly record struct Pilula(int X, int Y, int W, int H, int Raio);

    /// <summary>Retângulos arredondados (coordenadas da janela da barra) que formam a região.</summary>
    private List<Pilula> CalcularPilulas(InfoBarra b, ConfigFlutuante f)
    {
        var lista = new List<Pilula>();
        var r = Janelas.Retangulo(b.Janela);
        double esc = Janelas.Escala(b.Janela);
        int lado = (int)Math.Round(f.Margem * esc);
        // Recuo só em cima, e pequeno: o Windows desenha o traço dos apps abertos nos 2 px de BAIXO
        // da barra, então qualquer recuo embaixo apagaria os indicadores.
        int topo = Math.Min(lado, Math.Max(0, (r.Altura - (int)Math.Round(26 * esc)) / 2));
        int h = r.Altura - topo;
        if (r.Largura < 100 || h < 10) return lista;
        int raio = Math.Min((int)Math.Round(f.Raio * esc), h / 2);

        // A curva do canto esquerdo não pode alcançar o logotipo do botão Iniciar.
        int ladoEsq = lado, raioEsq = raio;
        if (BarraTarefas.BotaoIniciar(b.Janela) is { } ini)
        {
            int icone = (int)Math.Round((r.Altura >= 38 * esc ? 24 : 16) * esc);
            int iconeEsq = ini.Esquerda - r.Esquerda + (ini.Largura - icone) / 2;
            int iconeTopo = (r.Altura - icone) / 2;
            int dIcone = Math.Max(0, Math.Min(iconeTopo - topo, r.Altura - (iconeTopo + icone)));
            if (iconeEsq - ladoEsq < 2) ladoEsq = Math.Max(0, iconeEsq - 2);
            raioEsq = GeometriaBarra.RaioSemCortarIcone(raio, iconeEsq - ladoEsq, dIcone);
        }

        if (f.Estilo != "dividida")
        {
            lista.Add(new Pilula(ladoEsq, topo, r.Largura - ladoEsq - lado, h, Math.Min(raio, raioEsq)));
            return lista;
        }

        int pad = (int)Math.Round(6 * esc), vao = (int)Math.Round(4 * esc);
        // 1) Iniciar (+ pesquisa/visão de tarefas): da margem até onde começa a área dos apps.
        int fimEsq = b.PaiLista != IntPtr.Zero ? Janelas.Retangulo(b.PaiLista).Esquerda - r.Esquerda : (int)Math.Round(40 * esc);
        // 3) Notificações/relógio.
        int iniDir = b.Notificacao != IntPtr.Zero && Janelas.IsWindowVisible(b.Notificacao)
            ? Janelas.Retangulo(b.Notificacao).Esquerda - r.Esquerda - pad : r.Largura - lado;
        // 2) Apps: em volta dos botões.
        int appsEsq = fimEsq + vao, appsDir = iniDir - vao;
        if (_extensao.TryGetValue(b.Janela, out var ext) && ext.Dir > ext.Esq)
        {
            appsEsq = Math.Max(fimEsq + vao, ext.Esq - r.Esquerda - pad);
            appsDir = Math.Min(iniDir - vao, ext.Dir - r.Esquerda + pad);
        }
        lista.Add(new Pilula(ladoEsq, topo, Math.Max(10, fimEsq - ladoEsq), h, raioEsq));
        if (appsDir - appsEsq > 10) lista.Add(new Pilula(appsEsq, topo, appsDir - appsEsq, h, raio));
        if (r.Largura - lado - iniDir > 10) lista.Add(new Pilula(iniDir, topo, r.Largura - lado - iniDir, h, raio));
        return lista;
    }

    /// <summary>Mede onde estão os botões dos apps (para a pílula do meio no modo dividido).</summary>
    private void Medir(InfoBarra b)
    {
        try
        {
            if (b.ListaTarefas != IntPtr.Zero && Msaa.ExtensaoBotoes(b.ListaTarefas) is { } e) _extensao[b.Janela] = (e.Esquerda, e.Direita);
            else _extensao.Remove(b.Janela);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or InvalidCastException) { }
    }

    /// <summary>Remede depois de uma rajada de eventos (no máximo uma vez a cada 150 ms).</summary>
    private void PedirMedida()
    {
        if (Interlocked.Exchange(ref _medidaPendente, 1) == 1) return;
        Task.Delay(150).ContinueWith(_ =>
        {
            Interlocked.Exchange(ref _medidaPendente, 0);
            _laco?.Executar(() => AplicarFlutuante(medir: true));
        });
    }

    private void AtualizarMarca()
    {
        try
        {
            bool ativo = _flutuante is not null || _transparencia is not null || _centro is not null;
            if (ativo && !File.Exists(Restos.MarcaBarra)) { Directory.CreateDirectory(Caminhos.Raiz); File.WriteAllText(Restos.MarcaBarra, ""); }
            else if (!ativo && File.Exists(Restos.MarcaBarra)) File.Delete(Restos.MarcaBarra);
        }
        catch (IOException ex) { Erro?.Invoke(ex); }
    }

    private void GravarRegistro()
    {
        try { RegistroRegioes.Gravar(Caminhos.RegioesBarra, _regiaoAplicada.Keys); }
        catch (IOException ex) { Erro?.Invoke(ex); }
    }

    // ---- transparente

    /// <summary>Aplica (ou reaplica) o efeito. Devolve ao Explorer só uma vez quando o efeito deve sair.</summary>
    private void AplicarTransparencia()
    {
        foreach (var b in _barras)
        {
            var t = _transparencia;
            bool normal = t is null || !Vale(t.Telas, b) || (t.OpacaMaximizada && TemMaximizada(b.Janela));
            if (normal)
            {
                // Explorer não gosta de receber esta mensagem toda hora: só na transição.
                if (_efeitoNormal.Add(b.Janela) && _jaAplicouEfeito.Contains(b.Janela)) BarraTarefas.RestaurarEfeito(b.Janela);
                _jaAplicouEfeito.Remove(b.Janela);
                continue;
            }
            _efeitoNormal.Remove(b.Janela);
            _jaAplicouEfeito.Add(b.Janela);
            var efeito = t!.Efeito switch
            {
                "transparente" => EfeitoFundo.GradienteTransparente,
                "desfoque" => EfeitoFundo.Desfoque,
                _ => EfeitoFundo.Acrilico,
            };
            uint alfa = (uint)Math.Clamp(Math.Round(t.Opacidade * 2.55), efeito == EfeitoFundo.Acrilico ? 1 : 0, 255);
            Reaplicacoes++;
            EfeitosJanela.DefinirFundo(b.Janela, efeito, alfa << 24 /* tinta preta */);
        }
    }

    private bool TemMaximizada(IntPtr barra)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try { return TemMaximizadaCore(barra); } finally { TempoMaximizada += sw.Elapsed; }
    }

    private static bool TemMaximizadaCore(IntPtr barra)
    {
        var mon = BarraTarefas.Monitor(barra);
        foreach (var h in Janelas.TodasDeNivelSuperior())
        {
            if (!Janelas.IsWindowVisible(h) || Janelas.IsIconic(h) || !Janelas.IsZoomed(h) || Janelas.Oculta(h)) continue;
            if (BarraTarefas.Monitor(h) == mon) return true;
        }
        return false;
    }

    // ---- centralizados

    private void PedirCentro()
    {
        // Agrupa rajadas de eventos: mede no máximo uma vez por vez, fora da thread do laço (a leitura
        // conversa com o Explorer e pode demorar se ele estiver ocupado).
        if (Interlocked.Exchange(ref _centroPendente, 1) == 1 || _medindo) return;
        _medindo = true;
        var c = _centro;
        var barras = _barras.Where(b => c is not null && Vale(c.Telas, b)).ToList();
        bool animar = c?.Animar ?? false;
        Task.Run(async () =>
        {
            await Task.Delay(120);
            Interlocked.Exchange(ref _centroPendente, 0);
            Interlocked.Increment(ref Medicoes);
            var swm = System.Diagnostics.Stopwatch.StartNew();
            var alvos = new List<(InfoBarra Barra, int X, int Y, (int, int)? Ext)>();
            foreach (var b in barras)
            {
                try { if (CalcularCentro(b) is { } pos) alvos.Add((b, pos.X, pos.Y, pos.Ext)); }
                catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or InvalidCastException) { }
            }
            TempoMedicao += swm.Elapsed;
            var laco = _laco;
            if (laco is not null && _centro is not null)
                await laco.Executar(() => { foreach (var (b, x, y, ext) in alvos) MoverLista(b, x, y, ext, animar); });
            _medindo = false;
            if (_centroPendente == 1) { Interlocked.Exchange(ref _centroPendente, 0); _laco?.Executar(PedirCentro); }
        });
    }

    /// <summary>Posição (relativa ao pai) que centraliza os botões na barra, ou null se não se aplica.</summary>
    private static (int X, int Y, (int, int) Ext)? CalcularCentro(InfoBarra b)
    {
        if (b.ListaTarefas == IntPtr.Zero || !BarraTarefas.Horizontal(b.Janela)) return null;
        if (Msaa.ExtensaoBotoes(b.ListaTarefas) is not { } ext) return null;
        int largura = ext.Direita - ext.Esquerda;
        var barra = Janelas.Retangulo(b.Janela);
        var pai = Janelas.Retangulo(b.PaiLista);
        var (_, yAtual) = BarraTarefas.PosicaoNoPai(b.ListaTarefas, b.PaiLista);
        int alvoTela = barra.Esquerda + (barra.Largura - largura) / 2;
        // Não invade o botão Iniciar nem a área de notificação.
        int x = Math.Clamp(alvoTela - pai.Esquerda, 0, Math.Max(0, pai.Largura - largura));
        return (x, yAtual, (ext.Esquerda, ext.Direita));
    }

    private void MoverLista(InfoBarra b, int x, int y, (int Esq, int Dir)? ext, bool animar)
    {
        var (xAtual, _) = BarraTarefas.PosicaoNoPai(b.ListaTarefas, b.PaiLista);
        int dx = x - xAtual;
        bool dividida = Dividida(b);
        if (Math.Abs(dx) <= 1)
        {
            _deslocamento[b.ListaTarefas] = x;
            if (dividida && ext is { } e0) { _extensao[b.Janela] = e0; AplicarFlutuante(); }
            return;
        }
        if (dividida && ext is { } e)
        {
            // Durante a animação a pílula dos apps cobre a posição de saída e a de chegada.
            _extensao[b.Janela] = (Math.Min(e.Esq, e.Esq + dx), Math.Max(e.Dir, e.Dir + dx));
            AplicarFlutuante();
        }
        if (animar && Math.Abs(dx) > 4)
        {
            const int passos = 12;
            for (int i = 1; i < passos; i++)
            {
                double t = i / (double)passos, ease = 1 - Math.Pow(1 - t, 3); // ease-out cúbico, ~200 ms
                BarraTarefas.MoverFilha(b.ListaTarefas, (int)Math.Round(xAtual + dx * ease), y);
                Thread.Sleep(16);
            }
        }
        BarraTarefas.MoverFilha(b.ListaTarefas, x, y);
        _deslocamento[b.ListaTarefas] = x;
        if (dividida && ext is { } fim) { _extensao[b.Janela] = (fim.Esq + dx, fim.Dir + dx); AplicarFlutuante(); }
    }

    /// <summary>Devolve à posição original as listas de barras onde a centralização não vale (mais).</summary>
    private void RestaurarCentroForaDoAlvo()
    {
        if (_deslocamento.Count == 0) return;
        foreach (var b in _barras.Where(b => _deslocamento.ContainsKey(b.ListaTarefas)).ToList())
        {
            if (_centro is not null && Vale(_centro.Telas, b)) continue;
            var (_, y) = BarraTarefas.PosicaoNoPai(b.ListaTarefas, b.PaiLista);
            BarraTarefas.MoverFilha(b.ListaTarefas, 0, y);
            _deslocamento.Remove(b.ListaTarefas);
            if (Dividida(b)) PedirMedida();
        }
        foreach (var l in _deslocamento.Keys.Except(_barras.Select(b => b.ListaTarefas)).ToList()) _deslocamento.Remove(l);
    }
}
