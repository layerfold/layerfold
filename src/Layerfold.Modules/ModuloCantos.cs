using System.IO;
using System.Diagnostics;
using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Geometria;
using Layerfold.Core.Modulos;
using Layerfold.Interop;

namespace Layerfold.Modules;

/// <summary>
/// Módulo 1 — cantos arredondados em janelas de outros programas, sem injeção.
///
/// Abordagem A ("Nítido"): região (SetWindowRgn) recortando os cantos da área visível da janela.
/// Abordagem A+B ("Suave"): a região exclui também os pixels parciais da borda do círculo, e 4 janelas
/// "camada" por janela-alvo pintam esses pixels com alfa = cobertura, na cor da borda da janela (antialiasing).
///
/// Todo o trabalho acontece numa thread própria com laço de mensagens; a interface nunca espera por ele
/// além do necessário para ativar/desativar.
/// </summary>
public sealed class ModuloCantos : IModulo
{
    private static readonly HashSet<string> ClassesIgnoradas =
    [
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "DV2ControlHost",
        "Windows.UI.Core.CoreWindow", "MultitaskingViewFrame", "TaskSwitcherWnd",
        "ForegroundStaging", "XamlExplorerHostIslandWindow", "Layerfold.Camada",
    ];

    private readonly string _caminhoRegistro;
    private readonly uint _meuPid = (uint)Environment.ProcessId;
    private readonly Dictionary<IntPtr, Alvo> _alvos = new();
    private readonly Dictionary<int, MascaraCanto> _mascaras = new();
    private LacoMensagens? _laco;
    private GanchoEventos? _gancho;
    // Movimento/tamanho: um gancho por processo com janela arredondada. Um gancho global receberia
    // cada movimento do ponteiro do mouse (milhares por segundo) só para descartar.
    private readonly Dictionary<uint, GanchoEventos> _ganchosPosicao = new();
    private readonly Dictionary<IntPtr, uint> _vigiadas = new(); // janelas candidatas → processo

    private int _raio = 8;
    private bool _suave = true;
    private bool _maximizadas;
    private bool _soInferioresNasClassicas;

    public ModuloCantos(bool suportado, string? caminhoRegistro = null)
    {
        SuportadoNesteSistema = suportado;
        _caminhoRegistro = caminhoRegistro ?? Caminhos.Regioes;
    }

    public DescritorModulo Descritor => CatalogoModulos.CantosRegiao;
    public bool SuportadoNesteSistema { get; }
    public bool Ativo { get; private set; }

    /// <summary>Se definido, só janelas destes processos são tocadas (usado nos testes).</summary>
    public HashSet<uint>? ApenasProcessos { get; set; }

    /// <summary>Processos que o usuário excluiu (ex.: "game.exe").</summary>
    public HashSet<string> ProcessosExcluidos { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Contadores para o relatório de desempenho.</summary>
    public Estatisticas Contadores { get; } = new();

    public event Action<Exception>? Erro;

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value) };
        int raio = (int)Math.Round(e.Numero("raio", 8));
        bool suave = e.Texto("suavizacao", "suave") == "suave";
        bool max = e.Logico("maximizadas", false);
        bool inf = e.Texto("classicas", "ignorar") == "inferiores";
        bool mudou = raio != _raio || suave != _suave || max != _maximizadas || inf != _soInferioresNasClassicas;
        _raio = Math.Clamp(raio, 2, 32);
        _suave = suave;
        _maximizadas = max;
        _soInferioresNasClassicas = inf;
        if (Ativo && mudou && _laco is not null)
            return _laco.Executar(ReaplicarTodas);
        return Task.CompletedTask;
    }

    public async Task Ativar()
    {
        if (Ativo || !SuportadoNesteSistema) return;
        _laco = new LacoMensagens("Layerfold.Cantos");
        _laco.Erro += ex => Erro?.Invoke(ex);
        await _laco.Executar(() =>
        {
            _gancho = new GanchoEventos(AoEvento,
                (GanchoEventos.EVENT_SYSTEM_FOREGROUND, GanchoEventos.EVENT_SYSTEM_FOREGROUND),
                (GanchoEventos.EVENT_SYSTEM_MOVESIZESTART, GanchoEventos.EVENT_SYSTEM_MOVESIZEEND),
                (GanchoEventos.EVENT_SYSTEM_MINIMIZESTART, GanchoEventos.EVENT_SYSTEM_MINIMIZEEND),
                (GanchoEventos.EVENT_OBJECT_DESTROY, GanchoEventos.EVENT_OBJECT_REORDER),
                (GanchoEventos.EVENT_OBJECT_CLOAKED, GanchoEventos.EVENT_OBJECT_UNCLOAKED));
            foreach (var h in Janelas.TodasDeNivelSuperior()) Avaliar(h);
            GravarRegistro();
        });
        Ativo = true;
    }

    public Task Desativar() => Reverter();

    public async Task Reverter()
    {
        if (_laco is not null)
        {
            await _laco.Executar(() =>
            {
                _gancho?.Dispose();
                _gancho = null;
                foreach (var g in _ganchosPosicao.Values) g.Dispose();
                _ganchosPosicao.Clear();
                _vigiadas.Clear();
                foreach (var h in _alvos.Keys.ToList()) Soltar(h, removerRegiao: true);
                GravarRegistro();
            });
            _laco.Dispose();
            _laco = null;
        }
        // Mesmo sem laço (ex.: após queda), desfaz o que estiver registrado.
        RegistroRegioes.Restaurar(_caminhoRegistro);
        Ativo = false;
    }

    // ------------------------------------------------------------------ eventos

    private void AoEvento(uint ev, IntPtr h, int idObjeto, int idFilho)
    {
        if (h == IntPtr.Zero || idObjeto != 0 || idFilho != 0) return; // só a própria janela (OBJID_WINDOW)
        Contadores.Eventos++;
        var sw = Stopwatch.StartNew();
        try
        {
            bool rastreada = _alvos.TryGetValue(h, out var alvo);
            switch (ev)
            {
                case GanchoEventos.EVENT_OBJECT_DESTROY:
                    if (rastreada) { Soltar(h, removerRegiao: false); GravarRegistro(); }
                    Esquecer(h);
                    break;
                case GanchoEventos.EVENT_OBJECT_HIDE:
                case GanchoEventos.EVENT_OBJECT_CLOAKED:
                case GanchoEventos.EVENT_SYSTEM_MINIMIZESTART:
                    alvo?.EsconderCamadas();
                    break;
                case GanchoEventos.EVENT_SYSTEM_MOVESIZESTART:
                    // A sobreposição chegaria um quadro atrasada durante o arrasto: esconde e volta no fim.
                    if (alvo is not null) { alvo.Arrastando = true; alvo.EsconderCamadas(); }
                    break;
                case GanchoEventos.EVENT_SYSTEM_MOVESIZEEND:
                    if (alvo is not null) { alvo.Arrastando = false; alvo.CoresLidas = false; Avaliar(h); }
                    break;
                case GanchoEventos.EVENT_OBJECT_REORDER:
                case GanchoEventos.EVENT_SYSTEM_FOREGROUND:
                    if (!rastreada) { if (Avaliar(h)) GravarRegistro(); }
                    if (ev == GanchoEventos.EVENT_SYSTEM_FOREGROUND && alvo is not null) alvo.CoresLidas = false;
                    OrdenarCamadas();
                    break;
                default: // SHOW, UNCLOAKED, MINIMIZEEND, LOCATIONCHANGE, CREATE
                    if (rastreada && ev == GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE && alvo!.Arrastando)
                    {
                        // Durante o redimensionamento a região precisa acompanhar o novo tamanho.
                        AtualizarRegiao(h, alvo);
                        break;
                    }
                    bool antes = rastreada;
                    if (Avaliar(h) != antes) GravarRegistro();
                    break;
            }
        }
        catch (Exception ex) { Erro?.Invoke(ex); }
        finally
        {
            Contadores.TempoTotal += sw.Elapsed;
            if (sw.Elapsed > Contadores.PiorEvento) Contadores.PiorEvento = sw.Elapsed;
        }
    }

    // ------------------------------------------------------------------ decisão por janela

    /// <summary>Aplica, atualiza ou remove o arredondamento conforme a janela está agora. Devolve se está rastreada.</summary>
    private bool Avaliar(IntPtr h)
    {
        bool rastreada = _alvos.TryGetValue(h, out var alvo);
        // Janelas candidatas (mesmo maximizadas agora) mantêm o gancho de posição do processo, para que
        // restaurar/desmaximizar seja percebido.
        if (Candidata(h)) Vigiar(h);
        if (!Elegivel(h, rastreada))
        {
            if (rastreada) Soltar(h, removerRegiao: Janelas.IsWindow(h));
            return false;
        }
        if (alvo is null)
        {
            alvo = _alvos[h] = new Alvo(h) { Pid = Janelas.Processo(h) };
            Vigiar(h);
        }
        AtualizarRegiao(h, alvo);
        // As camadas existem nos dois acabamentos: no Suave fazem a suavização e, nos dois, apagam a "quina"
        // que a borda de 1 px do DWM deixa fora da curva.
        if (!alvo.Arrastando) AtualizarCamadas(alvo);
        else alvo.EsconderCamadas();
        return true;
    }

    /// <summary>Critérios que não mudam com o estado da janela (tipo, processo, classe).</summary>
    private bool Candidata(IntPtr h)
    {
        if (!Janelas.IsWindow(h) || !Janelas.EhRaiz(h)) return false;
        long s = Janelas.Estilo(h), ex = Janelas.EstiloEx(h);
        if ((s & Janelas.WS_CAPTION) != Janelas.WS_CAPTION || (s & Janelas.WS_CHILD) != 0) return false;
        if ((ex & Janelas.WS_EX_TOOLWINDOW) != 0) return false;
        uint pid = Janelas.Processo(h);
        if (pid == _meuPid || (ApenasProcessos is not null && !ApenasProcessos.Contains(pid))) return false;
        if (ClassesIgnoradas.Contains(Janelas.Classe(h))) return false;
        if (ProcessosExcluidos.Count > 0 && ProcessosExcluidos.Contains(Janelas.NomeProcesso(pid))) return false;
        return true;
    }

    /// <summary>Garante o gancho de posição do processo da janela (um por processo).</summary>
    private void Vigiar(IntPtr h)
    {
        if (_vigiadas.ContainsKey(h)) return;
        uint pid = Janelas.Processo(h);
        _vigiadas[h] = pid;
        if (!_ganchosPosicao.ContainsKey(pid))
            _ganchosPosicao[pid] = new GanchoEventos(AoEvento, pid, (GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE, GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE));
    }

    /// <summary>A janela deixou de existir: se era a última do processo, solta o gancho.</summary>
    private void Esquecer(IntPtr h)
    {
        if (!_vigiadas.Remove(h, out var pid)) return;
        if (!_vigiadas.ContainsValue(pid) && _ganchosPosicao.Remove(pid, out var g)) g.Dispose();
    }

    private bool Elegivel(IntPtr h, bool rastreada)
    {
        if (!Candidata(h) || !Janelas.IsWindowVisible(h) || Janelas.IsIconic(h) || Janelas.Oculta(h)) return false;
        if (Janelas.IsZoomed(h) && !_maximizadas) return false;
        if (!Janelas.IsZoomed(h) && Janelas.TelaCheia(h)) return false;
        // Respeita janelas que já têm região própria (não é nossa).
        if (!rastreada && Janelas.TipoRegiao(h, out _) > 1) return false;
        // Barra de título do sistema: o DWM não recorta os cantos de cima (ver docs/tecnico/cantos-arredondados.md).
        if (!Janelas.TituloProprio(h) && !_soInferioresNasClassicas) return false;
        return true;
    }

    private MascaraCanto Mascara(int raio)
    {
        if (!_mascaras.TryGetValue(raio, out var m)) _mascaras[raio] = m = new MascaraCanto(raio);
        return m;
    }

    private void AtualizarRegiao(IntPtr h, Alvo alvo)
    {
        var janela = Janelas.Retangulo(h);
        var moldura = Janelas.MolduraVisivel(h);
        int raio = (int)Math.Round(_raio * Janelas.Escala(h));
        // A posição na tela não muda a região (ela é relativa à janela); só tamanho, moldura e raio.
        bool superiores = Janelas.TituloProprio(h);
        var chave = (janela.Largura, janela.Altura, moldura.Esquerda - janela.Esquerda, moldura.Topo - janela.Topo, moldura.Largura, moldura.Altura, raio * (superiores ? 1 : -1));
        alvo.Moldura = moldura;
        alvo.Superiores = superiores;
        alvo.Raio = raio;
        if (alvo.ChaveRegiao == chave) return;
        // "Suave": tira todos os pixels parciais (a franja os pinta). "Nítido": corta pela metade da cobertura.
        var rgn = Regioes.Criar(chave.Item3, chave.Item4, moldura.Largura, moldura.Altura, Mascara(raio), _suave ? MascaraCanto.LimiarRegiao : 0.5, superiores);
        if (Regioes.Aplicar(h, rgn))
        {
            alvo.ChaveRegiao = chave;
            Contadores.RegioesAplicadas++;
        }
        else Contadores.Falhas++;
    }

    private void Soltar(IntPtr h, bool removerRegiao)
    {
        if (!_alvos.Remove(h, out var alvo)) return;
        alvo.Dispose();
        if (removerRegiao) Regioes.Remover(h);
    }

    private void ReaplicarTodas()
    {
        foreach (var (h, alvo) in _alvos.ToList())
        {
            alvo.ChaveRegiao = default;
            alvo.CoresLidas = false;
            Avaliar(h);
        }
        GravarRegistro();
    }

    private void GravarRegistro()
    {
        try { RegistroRegioes.Gravar(_caminhoRegistro, _alvos.Keys); }
        catch (IOException ex) { Erro?.Invoke(ex); }
    }

    // ------------------------------------------------------------------ franja suavizada (abordagem B)

    private void AtualizarCamadas(Alvo alvo)
    {
        var m = alvo.Moldura;
        int r = alvo.Raio;
        if (r < 2 || m.Largura < 2 * r || m.Altura < 2 * r) { alvo.EsconderCamadas(); return; }

        if (!alvo.CoresLidas || alvo.RaioDesenhado != r)
        {
            // Cor do conteúdo logo ao lado de cada canto, 2 px para dentro (fora da borda de 1 px do DWM).
            // A leitura da tela ignora janelas "camada", então não lê as nossas franjas.
            const int d = 2;
            alvo.Cores[0] = Media(Tela.Pixel(m.Esquerda + r + 1, m.Topo + d), Tela.Pixel(m.Esquerda + d, m.Topo + r + 1));
            alvo.Cores[1] = Media(Tela.Pixel(m.Direita - r - 2, m.Topo + d), Tela.Pixel(m.Direita - 1 - d, m.Topo + r + 1));
            alvo.Cores[2] = Media(Tela.Pixel(m.Esquerda + r + 1, m.Base - 1 - d), Tela.Pixel(m.Esquerda + d, m.Base - r - 2));
            alvo.Cores[3] = Media(Tela.Pixel(m.Direita - r - 2, m.Base - 1 - d), Tela.Pixel(m.Direita - 1 - d, m.Base - r - 2));
            // Cor do que está ATRÁS da janela, logo fora de cada canto (para cobrir a borda do DWM fora da curva).
            int meio = Math.Max(1, r / 3);
            alvo.Fundos[0] = Media(Tela.Pixel(m.Esquerda + meio, m.Topo - 1), Tela.Pixel(m.Esquerda - 1, m.Topo + meio));
            alvo.Fundos[1] = Media(Tela.Pixel(m.Direita - 1 - meio, m.Topo - 1), Tela.Pixel(m.Direita, m.Topo + meio));
            alvo.Fundos[2] = Media(Tela.Pixel(m.Esquerda + meio, m.Base), Tela.Pixel(m.Esquerda - 1, m.Base - 1 - meio));
            alvo.Fundos[3] = Media(Tela.Pixel(m.Direita - 1 - meio, m.Base), Tela.Pixel(m.Direita, m.Base - 1 - meio));
            Contadores.LeiturasDeCor++;
            alvo.CoresLidas = true;
            var mask = Mascara(r);
            for (int c = 0; c < 4; c++)
            {
                alvo.Camadas[c] ??= new JanelaCamada();
                alvo.Camadas[c]!.Desenhar(Franja(mask, c, alvo.Cores[c], alvo.Fundos[c], _suave), 0, 0, r, r);
            }
            alvo.RaioDesenhado = r;
        }

        PosicionarCamadas(alvo);
    }

    private static void PosicionarCamadas(Alvo alvo)
    {
        var m = alvo.Moldura; int r = alvo.Raio;
        var posicoes = new (int X, int Y)[]
        {
            (m.Esquerda, m.Topo), (m.Direita - r, m.Topo), (m.Esquerda, m.Base - r), (m.Direita - r, m.Base - r),
        };
        var acima = AcimaDe(alvo);
        for (int c = 0; c < 4; c++)
        {
            if (c < 2 && !alvo.Superiores) alvo.Camadas[c]?.Esconder();
            else alvo.Camadas[c]?.Posicionar(posicoes[c].X, posicoes[c].Y, acima);
        }
        alvo.CamadasVisiveis = true;
    }

    /// <summary>Janela logo acima do alvo que não seja uma das nossas camadas (para inserir as camadas abaixo dela).</summary>
    private static IntPtr AcimaDe(Alvo alvo)
    {
        var a = Tela.Acima(alvo.Handle);
        while (a != IntPtr.Zero && alvo.EhCamada(a)) a = Tela.Acima(a);
        if (a != IntPtr.Zero) return a;
        // Nada acima: topo da faixa certa (janelas "sempre visíveis" precisam de HWND_TOPMOST).
        return (Janelas.EstiloEx(alvo.Handle) & Janelas.WS_EX_TOPMOST) != 0 ? new IntPtr(-1) /*TOPMOST*/ : new IntPtr(-2) /*NOTOPMOST: topo da faixa normal*/;
    }

    private void OrdenarCamadas()
    {
        foreach (var alvo in _alvos.Values)
        {
            if (alvo.CamadasVisiveis) PosicionarCamadas(alvo);
        }
    }

    /// <summary>
    /// Pixels BGRA pré-multiplicados do canto <paramref name="canto"/> (0=SE, 1=SD, 2=IE, 3=ID):
    /// - borda externa (linha/coluna de 1 px que o DWM desenha e a região não recorta): pintada opaca,
    ///   misturando conteúdo e fundo pela cobertura (assim a "quina" desaparece);
    /// - pixels parciais da curva (só no Suave): conteúdo com alfa = cobertura.
    /// </summary>
    private static byte[] Franja(MascaraCanto mask, int canto, uint conteudo, uint fundo, bool suave)
    {
        int r = mask.Raio;
        var px = new byte[r * r * 4];
        for (int y = 0; y < r; y++)
        for (int x = 0; x < r; x++)
        {
            int mx = canto is 1 or 3 ? r - 1 - x : x;
            int my = canto is 2 or 3 ? r - 1 - y : y;
            double cov = mask.Cobertura(mx, my);
            if (!suave) cov = cov >= 0.5 ? 1 : 0;
            int i = (y * r + x) * 4;
            bool borda = mx == 0 || my == 0;
            if (borda && cov < MascaraCanto.LimiarRegiao)
            {
                Pintar(px, i, Misturar(conteudo, fundo, cov), 1);
                continue;
            }
            if (!suave || cov <= 0 || cov >= MascaraCanto.LimiarRegiao) continue; // fora do círculo, ou já é janela
            Pintar(px, i, conteudo, cov);
        }
        return px;
    }

    private static void Pintar(byte[] px, int i, uint rgb, double alfa)
    {
        byte a = (byte)Math.Round(alfa * 255);
        px[i] = (byte)((rgb & 0xFF) * a / 255);
        px[i + 1] = (byte)((rgb >> 8 & 0xFF) * a / 255);
        px[i + 2] = (byte)((rgb >> 16 & 0xFF) * a / 255);
        px[i + 3] = a;
    }

    private static uint Misturar(uint a, uint b, double t)
    {
        uint C(int d) => (uint)Math.Round(((a >> d) & 0xFF) * t + ((b >> d) & 0xFF) * (1 - t));
        return C(16) << 16 | C(8) << 8 | C(0);
    }

    private static uint Media(uint? a, uint? b)
    {
        if (a is null) return b ?? 0x808080;
        if (b is null) return a.Value;
        uint x = a.Value, y = b.Value;
        return (((x >> 16 & 0xFF) + (y >> 16 & 0xFF)) / 2) << 16 | (((x >> 8 & 0xFF) + (y >> 8 & 0xFF)) / 2) << 8 | ((x & 0xFF) + (y & 0xFF)) / 2;
    }

    // ------------------------------------------------------------------ tipos auxiliares

    private sealed class Alvo(IntPtr handle) : IDisposable
    {
        public IntPtr Handle { get; } = handle;
        public uint Pid;
        public Retangulo Moldura;
        public int Raio, RaioDesenhado;
        public (int, int, int, int, int, int, int) ChaveRegiao;
        public bool Arrastando, CoresLidas, CamadasVisiveis, Superiores = true;
        public readonly uint[] Cores = new uint[4];
        public readonly uint[] Fundos = new uint[4];
        public readonly JanelaCamada?[] Camadas = new JanelaCamada?[4];

        public bool EhCamada(IntPtr h) => Camadas.Any(c => c?.Handle == h);

        public void EsconderCamadas()
        {
            foreach (var c in Camadas) c?.Esconder();
            CamadasVisiveis = false;
        }

        public void Dispose()
        {
            for (int i = 0; i < 4; i++) { Camadas[i]?.Dispose(); Camadas[i] = null; }
        }
    }

    public sealed class Estatisticas
    {
        public long Eventos, RegioesAplicadas, LeiturasDeCor, Falhas;
        public TimeSpan TempoTotal, PiorEvento;
        public int JanelasRastreadas;
        public override string ToString() =>
            $"eventos={Eventos} regiões={RegioesAplicadas} leiturasCor={LeiturasDeCor} falhas={Falhas} " +
            $"tempoTotal={TempoTotal.TotalMilliseconds:N1}ms piorEvento={PiorEvento.TotalMilliseconds:N2}ms";
    }

    /// <summary>Quantas janelas estão arredondadas agora (consultado na thread do laço).</summary>
    public Task<int> ContarAlvos() => _laco is null ? Task.FromResult(0) : ContarNoLaco();

    private async Task<int> ContarNoLaco()
    {
        int n = 0;
        await _laco!.Executar(() => n = _alvos.Count);
        return n;
    }
}
