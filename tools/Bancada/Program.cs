// Bancada de medição do módulo de cantos. Só toca em janelas de teste que ela mesma cria
// (processos filhos), nunca em outros programas. As capturas só são salvas quando uma grade de pontos
// confirma que a janela de teste está visível, e mostram apenas a janela e o fundo neutro da bancada.
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Layerfold.Core;
using Layerfold.Interop;
using Layerfold.Modules;

Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
Console.OutputEncoding = Encoding.UTF8;
var modo = args.Length > 0 ? args[0] : "";
return modo switch
{
    "alvo" => Alvos.Rodar(args),
    "fundo" => Alvos.Fundo(args),
    "queda" => await Queda(args),
    "sonda" => SondaMain(),
    "barra" => Barra(),
    "folha-widgets" => await FW(args[1]),
    "teste-widgets" => await TW(),
    "folha-cenas" => FC(args[1]),
    "teste-cenas" => await TCe(args.Skip(1).ToArray()),
    "monitores" => MN(),
    "restaurar" => RS(args[1]),
    "teste-ajustes" => await TAj(),
    "gerar-gif" => GG(args[1]),
    "teste-animado" => await TAn(args.Length > 1 ? args[1] : "anim:aurora", args.Length > 2 ? args[2] : null),
    "teste-pacote" => await TPA(),
    "teste-pacotes" => TP(args[1]),
    "teste-temas" => await TT(),
    "teste-cores" => await TC(),
    "teste-uwp" => TU(),
    "sonda-titulo" => ST(),
    "teste-import" => TI(),
    "telas" => Tel(),
    "foto-barra" => await FB(args[1]),
    "repro" => Repro(args[1]),
    "elegiveis" => Eleg(),
    "estado" => Est(args[1]),
    "teste-mouse" => await TM(),
    "exp-msaa" => ExpM(),
    "exp-eventos" => ExpE(),
    "teste-barra" => await TesteBarra_(),
    "exp-tamanho" => ExpT(),
    "teste-cursor" => await TesteCursor(),
    "cursores" => Cursores_(args),
    "diag" => Diag(args.Length > 1 ? args[1] : null),
    "medir" => await Medir(args.Length > 1 ? args[1] : "bancada-saida"),
    _ => Desconhecido(modo),
};

static int Cursores_(string[] a) { FolhaCursores.Gerar(a[1], a.Length > 2 ? int.Parse(a[2]) : 32); return 0; }

static async Task<int> TesteCursor() { await TesteSistema.Cursor(); return 0; }

static int ExpT() { ExpTamanho.Rodar(); return 0; }

static async Task<int> TesteBarra_() { await TesteBarra.Rodar(); return 0; }

static int ExpE() { ExpEventos.Rodar(); return 0; }

static int ExpM() { ExpMsaa.Rodar(); return 0; }

static async Task<int> TM() { await TesteCantosMouse.Rodar(); return 0; }

static int Est(string r) { EstadoSistema.Mostrar(r); return 0; }

static int Eleg() { Elegiveis.Mostrar(); return 0; }

static int Repro(string r) { ReproAplicar.Rodar(r); return 0; }

static async Task<int> FB(string p) { await FotoBarra.Rodar(p); return 0; }

static int Tel() { InfoTelas.Mostrar(); return 0; }

static int TI() { TesteImportador.Rodar(); return 0; }

static int ST() { SondaTitulo.Rodar(); return 0; }

static int TU() { TesteUwp.Rodar(); return 0; }

static async Task<int> TC() { await TesteCoresItens.Rodar(); return 0; }

static int Desconhecido(string m) { Console.Error.WriteLine($"modo desconhecido: {m}"); return 64; }

static async Task<int> TT() { await TesteTemas.Rodar(); return 0; }

static int TP(string p) { TestePacotes.Rodar(p); return 0; }

static async Task<int> TPA() { await TestePacoteAplicar.Rodar(); return 0; }

static async Task<int> TAn(string c, string? m) { await TesteAnimado.Rodar(c, m); return 0; }

static int GG(string a) { GerarGif.Rodar(a); return 0; }

static async Task<int> TAj() { await TesteAjustes.Rodar(); return 0; }

static int RS(string raiz) { Caminhos.Raiz = raiz; foreach (var x in Restos.Desfazer()) Console.WriteLine("desfeito: " + x); return 0; }

static int MN() { Console.WriteLine(TesteAjustes.Monitores()); return 0; }

static async Task<int> TCe(string[] a) { await TesteCenas.Rodar(a); return 0; }

static int FC(string s) { FolhaCenas.Gerar(s); return 0; }

static async Task<int> FW(string s) { await TesteWidgets.Folha(s); return 0; }
static async Task<int> TW() { await TesteWidgets.AoVivo(); return 0; }

static int Barra() { SondaBarra.Rodar(); return 0; }

static int SondaMain()
{
    var p = Filho("alvo propria #F3F3F3 \"Própria\" 100 870");
    var c = Filho("alvo classica #F3F3F3 \"Clássica\" 660 870");
    Thread.Sleep(900);
    Sonda.Rodar(JanelaAlvo(p), "própria", Console.WriteLine);
    Sonda.Rodar(JanelaAlvo(c), "clássica", Console.WriteLine);
    p.Kill(); c.Kill();
    return 0;
}

static int Diag(string? pasta)
{
    Diagnostico.Pasta = pasta;
    var p = Filho("alvo classica #F3F3F3 \"Alvo diag\" 300 200");
    Thread.Sleep(800);
    Diagnostico.Rodar(JanelaAlvo(p), Console.WriteLine);
    p.Kill();
    return 0;
}

// ---------------------------------------------------------------- processo que "cai" com o módulo ativo
static async Task<int> Queda(string[] a)
{
    Caminhos.Raiz = a[1];
    uint alvo = uint.Parse(a[2]);
    if (a[3] == "guard")
        Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Layerfold.Guard.exe"), $"--pai {Environment.ProcessId} --raiz \"{a[1]}\"") { UseShellExecute = false, CreateNoWindow = true });
    var m = new ModuloCantos(true) { ApenasProcessos = [alvo] };
    await m.Configurar(Valores(8, "suave"));
    await m.Ativar();
    await Task.Delay(400);
    Environment.FailFast("queda simulada pela bancada");
    return 0;
}

static Dictionary<string, JsonElement> Valores(int raio, string acabamento, string classicas = "inferiores") => new()
{
    ["raio"] = JsonSerializer.SerializeToElement(raio),
    ["suavizacao"] = JsonSerializer.SerializeToElement(acabamento),
    ["maximizadas"] = JsonSerializer.SerializeToElement(false),
    ["classicas"] = JsonSerializer.SerializeToElement(classicas),
};

// ---------------------------------------------------------------- medição
static async Task<int> Medir(string saida)
{
    Directory.CreateDirectory(saida);
    var raiz = Path.Combine(Path.GetTempPath(), "layerfold-bancada-" + Environment.ProcessId);
    Caminhos.Raiz = raiz;
    var rel = new StringBuilder();
    void L(string s) { Console.WriteLine(s); rel.AppendLine(s); }

    var propria = Filho("alvo propria #F3F3F3 \"Barra própria (como Chrome/VS Code/Office)\" 660 870");
    var classica = Filho("alvo classica #F3F3F3 \"Barra clássica (como Explorer)\" 1100 870");
    var escura = Filho("alvo propria #202020 \"Barra própria escura\" 1500 870");
    var filhos = new[] { propria, classica, escura };
    var pids = filhos.Select(p => (uint)p.Id).ToHashSet();
    await Task.Delay(1200);
    IntPtr hp = JanelaAlvo(propria), hc = JanelaAlvo(classica), he = JanelaAlvo(escura);
    L($"Sistema: {SistemaOperacional.VersaoExibicao} (build {SistemaOperacional.Build}) | escala {Janelas.Escala(hp):P0}");
    L($"Título próprio detectado: própria={Janelas.TituloProprio(hp)} clássica={Janelas.TituloProprio(hc)} escura={Janelas.TituloProprio(he)}");

    void Fotos(string prefixo)
    {
        foreach (var (h, nome, cor) in new[] { (hp, "propria", 0xF3F3F3u), (hc, "classica", 0xF3F3F3u), (he, "escura", 0x202020u) })
        {
            // Leva o alvo até o ponto livre da tela (o resto pode estar coberto por janelas do usuário).
            var antes = Janelas.Retangulo(h);
            SetWindowPos(h, new IntPtr(-1), PontoFotoAtual().X, PontoFotoAtual().Y, 0, 0, 0x1 | 0x10);
            var hf = GetWindow(h, 4 /*GW_OWNER*/);
            bool ok = false;
            for (int tentativa = 0; tentativa < 3 && !ok; tentativa++)
            {
                SetWindowPos(hf, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // dono no topo; o alvo vem junto, acima dele
                Thread.Sleep(400);
                ok = CapturaSegura.Capturar(h, Path.Combine(saida, $"{prefixo}-{nome}-janela.png"), 0, hf, cor)
                  && CapturaSegura.Capturar(h, Path.Combine(saida, $"{prefixo}-{nome}-cantos.png"), 8, hf, cor);
            }
            if (!ok) L($"  foto {prefixo}-{nome}: pulada ({CapturaSegura.Motivo})");
            SetWindowPos(h, new IntPtr(-1), antes.Esquerda, antes.Topo, 0, 0, 0x1 | 0x10); Thread.Sleep(200);
        }
    }

    Fotos("0-original");

    foreach (var acab in new[] { "nitida", "suave" })
    {
        var m = new ModuloCantos(true) { ApenasProcessos = pids };
        int erros = 0; m.Erro += ex => { erros++; L("ERRO: " + ex.Message); };
        await m.Configurar(Valores(8, acab));
        var sw = Stopwatch.StartNew();
        await m.Ativar();
        L($"\n== {acab} == ativar: {sw.ElapsedMilliseconds} ms, janelas: {await m.ContarAlvos()}");
        await Task.Delay(500);
        Fotos($"1-{acab}");

        var cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
        await Task.Delay(5000);
        var cpuRep = Process.GetCurrentProcess().TotalProcessorTime - cpu0;
        L($"CPU em repouso (5 s): {cpuRep.TotalMilliseconds:N0} ms ({cpuRep.TotalMilliseconds / 5000 / Environment.ProcessorCount:P2} da máquina)");

        // 300 movimentos + 100 redimensionamentos feitos por programa (equivale a arrastar devagar).
        var ev0 = m.Contadores.Eventos;
        cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
        sw.Restart();
        var r = Janelas.Retangulo(hp);
        for (int i = 0; i < 300; i++) { Mover(hp, r.Esquerda + i % 60, r.Topo + i % 40, r.Largura, r.Altura); await Task.Delay(4); }
        for (int i = 0; i < 100; i++) { Mover(hp, r.Esquerda, r.Topo, r.Largura + i, r.Altura + i / 2); await Task.Delay(4); }
        Mover(hp, r.Esquerda, r.Topo, r.Largura, r.Altura);
        await Task.Delay(300);
        var cpuMov = Process.GetCurrentProcess().TotalProcessorTime - cpu0;
        L($"400 movimentos/redimensionamentos em {sw.ElapsedMilliseconds} ms: CPU do Layerfold {cpuMov.TotalMilliseconds:N0} ms, eventos {m.Contadores.Eventos - ev0}");
        L($"região acompanha o tamanho após redimensionar: {(RegiaoConfere(hp) ? "sim" : "NÃO")}");

        ShowWindow(hp, 3); await Task.Delay(400);
        L($"maximizada → região: {(Janelas.TipoRegiao(hp, out _) == 0 ? "removida (ok)" : "AINDA APLICADA")}");
        ShowWindow(hp, 9); await Task.Delay(400);
        L($"restaurada → região: {(Janelas.TipoRegiao(hp, out _) > 1 ? "reaplicada (ok)" : "AUSENTE")}");
        ShowWindow(hp, 6); await Task.Delay(400); ShowWindow(hp, 9); await Task.Delay(400);
        L($"minimizar/restaurar → região: {(Janelas.TipoRegiao(hp, out _) > 1 ? "ok" : "AUSENTE")}");

        await m.Configurar(Valores(14, acab)); await Task.Delay(400);
        Fotos($"2-{acab}-raio14");

        await m.Configurar(Valores(14, acab, "ignorar")); await Task.Delay(400);
        L($"clássicas = ignorar → região na clássica: {(Janelas.TipoRegiao(hc, out _) == 0 ? "removida (ok)" : "AINDA APLICADA")}, na própria: {(Janelas.TipoRegiao(hp, out _) > 1 ? "mantida (ok)" : "AUSENTE")}");

        L($"contadores: {m.Contadores}  erros: {erros}");
        sw.Restart();
        await m.Reverter();
        L($"reverter: {sw.ElapsedMilliseconds} ms → regiões restantes: {filhos.Count(p => Janelas.TipoRegiao(JanelaAlvo(p), out _) != 0)}, registro existe: {File.Exists(Caminhos.Regioes)}");
        await Task.Delay(300);
    }

    foreach (var guard in new[] { "guard", "sem-guard" })
    {
        var q = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"queda \"{raiz}\" {propria.Id} {guard}") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true })!;
        q.WaitForExit();
        await Task.Delay(1500);
        int tipo = Janelas.TipoRegiao(hp, out _);
        L($"\nqueda ({guard}): código {q.ExitCode:X}, região após a queda: {(tipo == 0 ? "removida" : "ficou")}, registro existe: {File.Exists(Caminhos.Regioes)}");
        if (tipo != 0)
        {
            int n = RegistroRegioes.Restaurar(Caminhos.Regioes);
            L($"  recuperação na próxima abertura: {n} janela(s) restaurada(s), região agora: {Janelas.TipoRegiao(hp, out _)}");
        }
    }

    var eu = Process.GetCurrentProcess();
    L($"\nmemória da bancada (inclui WinForms e o módulo): working set {eu.WorkingSet64 / 1048576} MB");
    foreach (var p in filhos) p.Kill();
    File.WriteAllText(Path.Combine(saida, "medicoes.txt"), rel.ToString());
    try { Directory.Delete(raiz, true); } catch { }
    return 0;
}

static Process Filho(string argumentos)
{
    var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, argumentos) { UseShellExecute = false })!;
    for (int i = 0; i < 100 && p.MainWindowHandle == IntPtr.Zero; i++) { Thread.Sleep(50); p.Refresh(); }
    return p;
}

/// <summary>A janela-alvo (com barra de título) do processo filho; o fundo neutro dele não tem.</summary>
/// <summary>Onde os alvos são fotografados (variável BANCADA_FOTO="x,y"; padrão: monitor da direita).</summary>
static Point PontoFotoAtual() => Environment.GetEnvironmentVariable("BANCADA_FOTO") is { } v && v.Split(',') is [var x, var y]
    ? new Point(int.Parse(x), int.Parse(y)) : new Point(2700, 500);

static IntPtr JanelaAlvo(Process p) => Janelas.TodasDeNivelSuperior().First(w =>
    Janelas.Processo(w) == (uint)p.Id && Janelas.IsWindowVisible(w) && (Janelas.Estilo(w) & Janelas.WS_CAPTION) == Janelas.WS_CAPTION);

static bool RegiaoConfere(IntPtr h)
{
    var m = Janelas.MolduraVisivel(h); var j = Janelas.Retangulo(h);
    Janelas.TipoRegiao(h, out var cx);
    return Math.Abs(cx.Largura - m.Largura) <= 1 && Math.Abs(cx.Altura - m.Altura) <= 1 && Math.Abs(cx.Esquerda - (m.Esquerda - j.Esquerda)) <= 1;
}

static void Mover(IntPtr h, int x, int y, int w, int a) => SetWindowPos(h, IntPtr.Zero, x, y, w, a, 0x4 | 0x10);

[DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr d, int x, int y, int w, int a, uint f);
[DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);

/// <summary>Janelas de teste (rodam em processos filhos da bancada).</summary>
static class Alvos
{
    /// <summary>Fundo neutro, sempre visível, atrás dos alvos: garante que as capturas não mostram nada do usuário.</summary>
    public static int Fundo(string[] a)
    {
        var f = new Form
        {
            FormBorderStyle = FormBorderStyle.None, BackColor = Color.FromArgb(0x4A, 0x6F, 0x96), TopMost = true, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4])),
        };
        Application.Run(f);
        return 0;
    }

    /// <summary>alvo &lt;classica|propria&gt; &lt;cor&gt; &lt;título&gt; &lt;x&gt; &lt;y&gt;</summary>
    public static int Rodar(string[] a)
    {
        var cor = ColorTranslator.FromHtml(a[2]);
        Form f = a[1] == "propria" ? new FormBarraPropria(a[3], cor) : new Form { Text = a[3], BackColor = cor };
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(int.Parse(a[4]), int.Parse(a[5]));
        f.Size = new Size(520, 340);
        f.TopMost = true;
        f.Controls.Add(new Label { Text = a[3], AutoSize = true, Location = new Point(16, a[1] == "propria" ? 48 : 16), ForeColor = cor.GetBrightness() > 0.5 ? Color.Black : Color.White, BackColor = Color.Transparent });
        // Fundo neutro como janela DONA do alvo: o Windows mantém o alvo sempre logo acima dele, e os dois
        // sobem juntos. Assim as capturas mostram só o alvo e esse fundo, nunca janelas do usuário.
        var fundo = new Form
        {
            FormBorderStyle = FormBorderStyle.None, BackColor = Color.FromArgb(0x4A, 0x6F, 0x96), TopMost = true, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
        };
        void Seguir(object? _, EventArgs __) { var b = f.Bounds; b.Inflate(40, 40); fundo.Bounds = b; }
        f.LocationChanged += Seguir; f.SizeChanged += Seguir;
        Seguir(null, EventArgs.Empty);
        fundo.Show();
        f.Owner = fundo;
        Application.Run(f);
        return 0;
    }

    /// <summary>Remove a barra de título do sistema e desenha a sua, como Chrome, VS Code e Office fazem.</summary>
    private sealed class FormBarraPropria : Form
    {
        private readonly string _titulo;
        public FormBarraPropria(string titulo, Color fundo)
        {
            _titulo = titulo; Text = titulo; BackColor = fundo; DoubleBuffered = true;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84;
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                int topo = Marshal.ReadInt32(m.LParam, 4);
                base.WndProc(ref m);
                Marshal.WriteInt32(m.LParam, 4, topo); // área de cliente começa no topo (sem barra do sistema)
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result == (IntPtr)1 && PointToClient(Cursor.Position).Y < 32) m.Result = (IntPtr)2; // arrastar pela barra
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool claro = BackColor.GetBrightness() > 0.5;
            using var barra = new SolidBrush(claro ? Color.FromArgb(0xE3, 0xE3, 0xE3) : Color.FromArgb(0x2B, 0x2B, 0x2B));
            e.Graphics.FillRectangle(barra, 0, 0, ClientSize.Width, 32);
            TextRenderer.DrawText(e.Graphics, _titulo, Font, new Point(12, 9), claro ? Color.Black : Color.White);
            TextRenderer.DrawText(e.Graphics, "—   ☐   ✕", Font, new Point(ClientSize.Width - 92, 9), claro ? Color.Black : Color.White);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
    }
}
