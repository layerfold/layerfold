using System.Diagnostics;
using System.Text.Json;
using Layerfold.Core;
using Layerfold.Interop;
using Layerfold.Modules.Barra;
using Layerfold.Modules.Cursor;
using Microsoft.Win32;

/// <summary>Testes que mexem no sistema por poucos segundos e conferem que tudo volta ao original.</summary>
static class TesteSistema
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));

    static Dictionary<string, string> FotoRegistro()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")!;
        return k.GetValueNames().ToDictionary(n => n, n => $"{k.GetValueKind(n)}:{k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames)}");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr i, IntPtr id);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out IconInfo ii);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out Bmp b);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo c);
    struct CursorInfo { public int Tam, Flags; public IntPtr Cursor; public int X, Y; }
    struct IconInfo { public bool Icone; public int X, Y; public IntPtr Mascara, Cor; }
    struct Bmp { public int Tipo, W, H, Linha; public short Planos, Bits; public IntPtr Bits_; }
    static string TamanhoSeta()
    {
        var ci = new CursorInfo { Tam = System.Runtime.InteropServices.Marshal.SizeOf<CursorInfo>() };
        GetCursorInfo(ref ci);
        GetIconInfo(ci.Cursor, out var ii);
        GetObject(ii.Cor != IntPtr.Zero ? ii.Cor : ii.Mascara, System.Runtime.InteropServices.Marshal.SizeOf<Bmp>(), out var b);
        DeleteObject(ii.Cor); DeleteObject(ii.Mascara);
        return $"{b.W}x{b.H}";
    }

    public static async Task Cursor()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-cursor");
        var antes = FotoRegistro();
        Console.WriteLine($"seta antes: {TamanhoSeta()} px");
        var m = new ModuloCursor();
        var sw = Stopwatch.StartNew();
        await m.Configurar(V(("tema", "neon"), ("tamanho", 48)));
        await m.Ativar();
        Console.WriteLine($"aplicar (inclui gerar): {sw.ElapsedMilliseconds} ms");
        await Task.Delay(300);
        Console.WriteLine($"seta carregada pelo Windows: {TamanhoSeta()} px");
        using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")!)
            Console.WriteLine($"Arrow = {k.GetValue("Arrow")} | base = {k.GetValue("CursorBaseSize")} | esquema = {k.GetValue("")}");
        await Task.Delay(2500);
        sw.Restart();
        await m.Configurar(V(("tema", "por-do-sol"), ("tamanho", 32)));
        Console.WriteLine($"trocar tema ao vivo: {sw.ElapsedMilliseconds} ms");
        await Task.Delay(1500);
        await m.Reverter();
        var depois = FotoRegistro();
        Console.WriteLine($"seta depois de restaurar: {TamanhoSeta()} px");
        var dif = antes.Keys.Union(depois.Keys).Where(n => antes.GetValueOrDefault(n) != depois.GetValueOrDefault(n)).ToList();
        Console.WriteLine(dif.Count == 0 ? "registro restaurado exatamente: sim" : "DIFERENÇAS: " + string.Join("; ", dif.Select(n => $"{n}: {antes.GetValueOrDefault(n)} → {depois.GetValueOrDefault(n)}")));
        Console.WriteLine($"backup removido: {!File.Exists(Caminhos.BackupCursores)}");
    }
}

static class ExpTamanho
{
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint a, uint u, IntPtr p, uint f);
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint a, uint u, out uint p, uint f);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr LoadImage(IntPtr i, IntPtr nome, uint tipo, int w, int h, uint f);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out II ii);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out B b);
    struct II { public bool I; public int X, Y; public IntPtr M, C; }
    struct B { public int T, W, H, L; public short P, Bi; public IntPtr Bt; }
    static string Seta()
    {
        var h = LoadImage(IntPtr.Zero, (IntPtr)32512, 2, 0, 0, 0x40 /*LR_DEFAULTSIZE*/ | 0x8000 /*LR_SHARED*/);
        GetIconInfo(h, out var ii); GetObject(ii.C != IntPtr.Zero ? ii.C : ii.M, System.Runtime.InteropServices.Marshal.SizeOf<B>(), out var b);
        return $"{b.W}x{b.H}";
    }
    public static void Rodar()
    {
        SystemParametersInfo(0x2028, 0, out uint atual, 0);
        Console.WriteLine($"GET 0x2028 = {atual} (erro {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}), seta {Seta()}");
        bool a = SystemParametersInfo(0x2029, 0, (IntPtr)48, 3);
        Thread.Sleep(400);
        SystemParametersInfo(0x2028, 0, out uint depoisA, 0);
        Console.WriteLine($"SET pv=48 → {a}; GET = {depoisA}; seta {Seta()}");
        SystemParametersInfo(0x2029, 0, (IntPtr)atual, 3);
        Thread.Sleep(400);
        SystemParametersInfo(0x2028, 0, out uint fim, 0);
        Console.WriteLine($"restaurado: GET = {fim}; seta {Seta()}");
    }
}

static class TesteBarra
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));

    public static string Estado()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var b in BarraTarefas.Encontrar())
        {
            int tipo = Janelas.TipoRegiao(b.Janela, out var cx);
            var pos = b.ListaTarefas == IntPtr.Zero ? (-1, -1) : BarraTarefas.PosicaoNoPai(b.ListaTarefas, b.PaiLista);
            sb.Append($"[{(b.Principal ? "principal" : "secundária")} {Janelas.Retangulo(b.Janela)} região={tipo} {cx} lista.x={pos.Item1}] ");
        }
        return sb.ToString();
    }

    public static async Task Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-barra");
        ServicoBarra.Instancia.Erro += ex => Console.WriteLine("ERRO: " + ex);
        Console.WriteLine("antes: " + Estado());
        var flut = new ModuloBarraFlutuante(true);
        var transp = new ModuloBarraTransparente(true);
        var centro = new ModuloIconesCentralizados(true);
        var sw = Stopwatch.StartNew();
        await flut.Configurar(V(("margem", 8), ("raio", 12))); await flut.Ativar();
        await transp.Configurar(V(("efeito", "acrilico"), ("opacidade", 40), ("opacaMaximizada", true))); await transp.Ativar();
        if (Environment.GetEnvironmentVariable("SEM_CENTRO") is null) { await centro.Configurar(V(("animar", true))); await centro.Ativar(); }
        Console.WriteLine($"ativar os três: {sw.ElapsedMilliseconds} ms");
        await Task.Delay(5000);
        Console.WriteLine("ligado: " + Estado());
        var s0 = ServicoBarra.Instancia; long m0 = s0.Medicoes, c0 = s0.Checagens;

        var eu = Process.GetCurrentProcess(); eu.Refresh();
        var cpu0 = eu.TotalProcessorTime;
        await Task.Delay(8000);
        eu.Refresh();
        var cpu = eu.TotalProcessorTime - cpu0;
        var s = ServicoBarra.Instancia;
        Console.WriteLine($"eventos explorer={s.EventosExplorer} globais={s.EventosGlobais} medições={s.Medicoes - m0} checagens={s.Checagens - c0} reaplicações={s.Reaplicacoes} tempoChecagem={s.TempoChecagem.TotalMilliseconds:N0}ms tempoMedição={s.TempoMedicao.TotalMilliseconds:N0}ms tempoMaximizada={s.TempoMaximizada.TotalMilliseconds:N0}ms");
        Console.WriteLine($"CPU em 8 s com os três ligados: {cpu.TotalMilliseconds:N0} ms ({cpu.TotalMilliseconds / 8000 / Environment.ProcessorCount:P2} da máquina); memória {eu.WorkingSet64 / 1048576} MB; marca existe: {File.Exists(Restos.MarcaBarra)}");

        await flut.Configurar(V(("margem", 4), ("raio", 6))); await Task.Delay(400);
        Console.WriteLine("margem 4/raio 6: " + Estado());

        sw.Restart();
        await centro.Reverter(); await transp.Reverter(); await flut.Reverter();
        Console.WriteLine($"reverter os três: {sw.ElapsedMilliseconds} ms");
        await Task.Delay(800);
        Console.WriteLine("depois: " + Estado());
        Console.WriteLine($"marca removida: {!File.Exists(Restos.MarcaBarra)}, registro de regiões removido: {!File.Exists(Caminhos.RegioesBarra)}");
    }
}

static class ExpEventos
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Pt p);
    struct Pt { public int X, Y; }
    public static void Rodar()
    {
        uint pidExplorer = Janelas.Processo(BarraTarefas.Encontrar()[0].Janela);
        using var laco = new LacoMensagens("exp");
        int global = 0, globalCursor = 0, filtrado = 0, filtradoCursor = 0;
        GanchoEventos? g1 = null, g2 = null;
        laco.Executar(() =>
        {
            g1 = new GanchoEventos((ev, h, o, f) => { global++; if (o == -9) globalCursor++; }, (GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE, GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE));
            g2 = new GanchoEventos((ev, h, o, f) => { filtrado++; if (o == -9) filtradoCursor++; }, pidExplorer, (GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE, GanchoEventos.EVENT_OBJECT_LOCATIONCHANGE));
        }).Wait();
        GetCursorPos(out var orig);
        for (int i = 0; i < 200; i++) { SetCursorPos(1200 + i % 50, 700 + i % 30); Thread.Sleep(5); }
        SetCursorPos(orig.X, orig.Y);
        Thread.Sleep(300);
        laco.Executar(() => { g1!.Dispose(); g2!.Dispose(); }).Wait();
        Console.WriteLine($"200 movimentos do mouse: global={global} (cursor {globalCursor}) | filtrado pelo Explorer={filtrado} (cursor {filtradoCursor})");
    }
}

static class ExpMsaa
{
    [System.Runtime.InteropServices.DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr h, uint obj, ref Guid iid, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] out object o);
    [System.Runtime.InteropServices.DllImport("oleacc.dll")]
    static extern int AccessibleChildren(Accessibility.IAccessible pai, int inicio, int n, [System.Runtime.InteropServices.Out] object[] filhos, out int obtidos);

    static void Arvore(Accessibility.IAccessible a, int nivel)
    {
        int n = a.accChildCount;
        var filhos = new object[n];
        AccessibleChildren(a, 0, n, filhos, out int obtidos);
        for (int i = 0; i < obtidos; i++)
        {
            if (filhos[i] is Accessibility.IAccessible f)
            {
                f.accLocation(out int l, out int t, out int w, out int h, 0);
                Console.WriteLine($"{new string(' ', nivel * 2)}obj role={f.get_accRole(0)} nome={f.get_accName(0)} ({l},{t} {w}x{h}) filhos={f.accChildCount}");
                if (nivel < 2) Arvore(f, nivel + 1);
            }
            else if (filhos[i] is int id)
            {
                a.accLocation(out int l, out int t, out int w, out int h, id);
                Console.WriteLine($"{new string(' ', nivel * 2)}id={id} role={a.get_accRole(id)} nome={a.get_accName(id)} ({l},{t} {w}x{h})");
            }
        }
    }

    public static void Rodar()
    {
        var b = BarraTarefas.Encontrar()[0];
        var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        AccessibleObjectFromWindow(b.ListaTarefas, 0xFFFFFFFC, ref iid, out var o);
        Arvore((Accessibility.IAccessible)o, 0);
        Console.WriteLine($"tempo: {sw.ElapsedMilliseconds} ms");
        var cpu0 = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; sw.Restart();
        for (int k = 0; k < 20; k++)
        {
            AccessibleObjectFromWindow(b.ListaTarefas, 0xFFFFFFFC, ref iid, out var o2);
            var a = (Accessibility.IAccessible)o2;
            var f = new object[a.accChildCount]; AccessibleChildren(a, 0, f.Length, f, out _);
        }
        Console.WriteLine($"20 leituras do nível 1: {sw.ElapsedMilliseconds} ms, CPU {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu0).TotalMilliseconds:N0} ms");
    }
}

static class TesteCantosMouse
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Pt p);
    struct Pt { public int X, Y; }
    public static async Task Rodar()
    {
        // Só janelas de teste próprias; mede o custo do módulo enquanto o ponteiro se move.
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-mouse");
        var alvo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "alvo propria #F3F3F3 \"Teste\" 2700 500") { UseShellExecute = false })!;
        await Task.Delay(1200);
        var m = new Layerfold.Modules.ModuloCantos(true) { ApenasProcessos = [(uint)alvo.Id] };
        await m.Configurar(V(("raio", 8), ("suavizacao", "suave"), ("maximizadas", false), ("classicas", "ignorar")));
        await m.Ativar();
        await Task.Delay(800);
        GetCursorPos(out var orig);
        var eu = System.Diagnostics.Process.GetCurrentProcess(); var cpu0 = eu.TotalProcessorTime; var ev0 = m.Contadores.Eventos;
        for (int i = 0; i < 400; i++) { SetCursorPos(1200 + i % 80, 700 + i % 40); await Task.Delay(5); }
        SetCursorPos(orig.X, orig.Y);
        eu.Refresh();
        Console.WriteLine($"400 movimentos do mouse com cantos ativo: CPU {(eu.TotalProcessorTime - cpu0).TotalMilliseconds:N0} ms, eventos recebidos {m.Contadores.Eventos - ev0}");
        await m.Reverter(); alvo.Kill();
    }
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));
}

static class EstadoSistema
{
    public static void Mostrar(string raiz)
    {
        Caminhos.Raiz = raiz;
        using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")!;
        Console.WriteLine($"cursor: Arrow={k.GetValue("Arrow")} esquema={k.GetValue("")} backup={File.Exists(Caminhos.BackupCursores)}");
        Console.WriteLine("barra: " + TesteBarra.Estado());
        int comRegiao = Janelas.TodasDeNivelSuperior().Count(h => Janelas.IsWindowVisible(h) && Janelas.TipoRegiao(h, out _) > 1);
        Console.WriteLine($"janelas visíveis com região: {comRegiao}; regioes.txt: {(File.Exists(Caminhos.Regioes) ? File.ReadAllLines(Caminhos.Regioes).Length + " linhas" : "não existe")}; marca barra: {File.Exists(Restos.MarcaBarra)}");
    }
}

static class Elegiveis
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Retangulo r);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Pt p);
    struct Pt { public int X, Y; }
    public static void Mostrar()
    {
        foreach (var h in Janelas.TodasDeNivelSuperior())
        {
            if (!Janelas.IsWindowVisible(h) || Janelas.Oculta(h) || Janelas.IsIconic(h)) continue;
            long s = Janelas.Estilo(h), ex = Janelas.EstiloEx(h);
            var r = Janelas.Retangulo(h); if (r.Largura < 200) continue;
            var p = new Pt(); ClientToScreen(h, ref p); var m = Janelas.MolduraVisivel(h);
            Console.WriteLine($"{Janelas.NomeProcesso(Janelas.Processo(h)),-22} {Janelas.Classe(h),-28} caption={(s & Janelas.WS_CAPTION) == Janelas.WS_CAPTION} tool={(ex & 0x80) != 0} zoom={Janelas.IsZoomed(h)} cheia={Janelas.TelaCheia(h)} tituloProprio={Janelas.TituloProprio(h)} clienteTopo={p.Y} molduraTopo={m.Topo} regiao={Janelas.TipoRegiao(h, out _)}");
        }
    }
}

static class ReproAplicar
{
    sealed class Espiao(Layerfold.Core.Modulos.IModulo m) : Layerfold.Core.Modulos.IModulo
    {
        public Layerfold.Core.Modulos.DescritorModulo Descritor => m.Descritor;
        public bool SuportadoNesteSistema => m.SuportadoNesteSistema;
        public bool Ativo => m.Ativo;
        async Task Log(string o, Func<Task> f) { var sw = Stopwatch.StartNew(); Console.WriteLine($"  {Descritor.Id}.{o}…"); await f(); Console.WriteLine($"  {Descritor.Id}.{o} ok {sw.ElapsedMilliseconds} ms"); }
        public Task Ativar() => Log("Ativar", m.Ativar);
        public Task Desativar() => Log("Desativar", m.Desativar);
        public Task Reverter() => Log("Reverter", m.Reverter);
        public Task Configurar(IReadOnlyDictionary<string, JsonElement> v) => Log("Configurar", () => m.Configurar(v));
    }

    public static void Rodar(string raiz)
    {
        Caminhos.Raiz = raiz;
        // Igual ao app: roda na thread de interface (com SynchronizationContext).
        var form = new System.Windows.Forms.Form { ShowInTaskbar = false, Opacity = 0 };
        form.Shown += async (_, _) =>
        {
            var g = new Layerfold.Core.Modulos.GerenciadorModulos(Layerfold.Modules.CatalogoModulos.Criar().Select(m => (Layerfold.Core.Modulos.IModulo)new Espiao(m)).ToList(), Path.Combine(raiz, "estado.json"));
            var alvo = new Layerfold.Core.Estado.EstadoModulos();
            foreach (var d in Layerfold.Modules.CatalogoModulos.Todos)
            {
                var e = alvo.Modulos[d.Id] = new Layerfold.Core.Estado.EstadoModulo { Ativo = Environment.GetEnvironmentVariable("SO") is not { } so || so == d.Id };
                foreach (var c in d.Configuracoes)
                    e.Valores[c.Chave] = c switch
                    {
                        Layerfold.Core.Modulos.ConfigSlider s => JsonSerializer.SerializeToElement(s.Padrao),
                        Layerfold.Core.Modulos.ConfigSelecao s => JsonSerializer.SerializeToElement(s.Padrao),
                        Layerfold.Core.Modulos.ConfigAlternar s => JsonSerializer.SerializeToElement(s.Padrao),
                        _ => default,
                    };
            }
            Console.WriteLine("Aplicar…");
            var erros = await g.Aplicar(alvo);
            Console.WriteLine($"Aplicar terminou, erros: {erros.Count} {string.Join("; ", erros.Select(x => x.Erro.Message))}");
            await Task.Delay(1500);
            await g.ReverterTudo();
            Console.WriteLine("ReverterTudo terminou");
            form.Close();
        };
        System.Windows.Forms.Application.Run(form);
    }
}

static class FotoBarra
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pt p);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    struct Pt { public int X, Y; }
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));

    static void Cap(int x, int y, int w, int h, int z, string arq)
    {
        using var b = new System.Drawing.Bitmap(w, h);
        using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(x, y, 0, 0, b.Size);
        using var o = new System.Drawing.Bitmap(w * z, h * z);
        using (var g = System.Drawing.Graphics.FromImage(o))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(b, 0, 0, w * z, h * z);
        }
        o.Save(arq);
    }

    public static async Task Rodar(string pasta)
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-foto-barra");
        var f = new ModuloBarraFlutuante(true); var t = new ModuloBarraTransparente(true); var c = new ModuloIconesCentralizados(true);
        await f.Configurar(V(("margem", 8), ("raio", 12), ("estilo", Environment.GetEnvironmentVariable("ESTILO") ?? "inteira"), ("telas", Environment.GetEnvironmentVariable("TELAS") ?? "todas"))); await f.Ativar();
        if (Environment.GetEnvironmentVariable("SO_FLUT") is null) { await t.Configurar(V(("efeito", "acrilico"), ("opacidade", 45), ("opacaMaximizada", true))); await t.Ativar(); }
        await c.Configurar(V(("animar", true), ("telas", Environment.GetEnvironmentVariable("TELAS") ?? "todas"))); await c.Ativar();
        await Task.Delay(2500);
        foreach (var b in BarraTarefas.Encontrar())
        {
            var rr = Janelas.Retangulo(b.Janela);
            var w = WindowFromPoint(new Pt { X = rr.Esquerda + 2, Y = rr.Base - 2 });
            var raizW = GetAncestor(w, 2);
            Console.WriteLine($"ponto recortado ({rr.Esquerda + 2},{rr.Base - 2}): janela {Janelas.Classe(raizW)} ({Janelas.NomeProcesso(Janelas.Processo(raizW))}) cor {Tela.Pixel(rr.Esquerda + 2, rr.Base - 2):X6} | acima da barra {Tela.Pixel(rr.Esquerda + 2, rr.Topo - 3):X6}");
        }
        Console.WriteLine(TesteBarra.Estado());
        Cap(0, 1400, 90, 40, 8, Path.Combine(pasta, "barra-esq.png"));
        Cap(0, 1400, 2560, 40, 1, Path.Combine(pasta, "barra-inteira.png"));
        Cap(1000, 1400, 560, 40, 3, Path.Combine(pasta, "barra-centro.png"));
        Cap(2470, 1400, 90, 40, 8, Path.Combine(pasta, "barra-dir.png"));
        Cap(2560, 1265, 90, 40, 8, Path.Combine(pasta, "barra-sec-dir.png"));
        Cap(-1920, 1265, 90, 40, 8, Path.Combine(pasta, "barra-sec-esq.png"));
        await c.Reverter(); await t.Reverter(); await f.Reverter();
        await Task.Delay(500);
        Console.WriteLine("revertido: " + TesteBarra.Estado());
    }
}

static class InfoTelas
{
    public static void Mostrar()
    {
        foreach (var b in BarraTarefas.Encontrar())
        {
            var r = Janelas.Retangulo(b.Janela);
            Console.WriteLine($"{(b.Principal ? "principal" : "secundária")} {r} escala={Janelas.Escala(b.Janela)} iniciar={BarraTarefas.BotaoIniciar(b.Janela)}");
        }
    }
}

static class TesteImportador
{
    public static void Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-import");
        if (Directory.Exists(Caminhos.Raiz)) Directory.Delete(Caminhos.Raiz, true);
        var gerados = GeradorCursores.Gerar(Path.Combine(Caminhos.Raiz, "fonte"), "oceano", 32);
        string[] nomes = ["Normal Select", "Help Select", "Working In Background", "Busy", "Precision Select", "Text Select", "Handwriting", "Unavailable", "Vertical Resize", "Horizontal Resize", "Diagonal Resize 1", "Diagonal Resize 2", "Move", "Alternate Select", "Link Select"];
        var pacote = Path.Combine(Caminhos.Raiz, "pacote"); Directory.CreateDirectory(pacote);
        for (int i = 0; i < Cursores.Nomes.Length; i++) File.Copy(gerados[Cursores.Nomes[i]], Path.Combine(pacote, nomes[i] + ".cur"));
        File.WriteAllText(Path.Combine(pacote, "leiame.exe"), "MZ não deve ser copiado");
        var vars = string.Join("\r\n", nomes.Select((n, i) => $"c{i} = \"{n}.cur\""));
        var lista = string.Join(",", nomes.Select((_, i) => $@"%10%\%CUR_DIR%\%c{i}%"));
        File.WriteAllText(Path.Combine(pacote, "install.inf"),
            "[Version]\r\nsignature=\"$CHICAGO$\"\r\n\r\n[Scheme.Reg]\r\nHKCU,\"Control Panel\\Cursors\\Schemes\",\"%SCHEME_NAME%\",,\"" + lista +
            "\"\r\n\r\n[Strings]\r\nCUR_DIR = \"Cursors\\Oceano Teste\"\r\nSCHEME_NAME = \"Oceano Teste\"\r\n" + vars + "\r\n");
        var zip = Path.Combine(Caminhos.Raiz, "Oceano.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(pacote, zip);

        var t = ImportadorCursores.Importar([zip]);
        Console.WriteLine($"com install.inf: nome='{t.Nome}' cursores={t.Arquivos.Count} → {string.Join(", ", t.Arquivos.Select(kv => kv.Key))}");
        Console.WriteLine($"  exe copiado? {Directory.EnumerateFiles(Path.Combine(ImportadorCursores.Pasta, t.Id)).Any(f => f.EndsWith(".exe"))}");

        File.Delete(Path.Combine(pacote, "install.inf"));
        var t2 = ImportadorCursores.Importar(Directory.GetFiles(pacote));
        Console.WriteLine($"sem .inf (pelos nomes): nome='{t2.Nome}' cursores={t2.Arquivos.Count} → {string.Join(", ", t2.Arquivos.Select(kv => $"{kv.Key}={kv.Value}"))}");
        Console.WriteLine($"listados: {string.Join(" | ", ImportadorCursores.Listar().Select(x => x.Nome))}");
        try { ImportadorCursores.Importar([Path.Combine(pacote, "leiame.exe")]); Console.WriteLine("ERRO: aceitou .exe"); }
        catch (InvalidDataException e) { Console.WriteLine("arquivo inválido recusado: " + e.Message); }
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class SondaTitulo
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Retangulo r, int s);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool b);
    public static void Rodar()
    {
        foreach (var h in Janelas.TodasDeNivelSuperior())
        {
            if (!Janelas.IsWindowVisible(h) || Janelas.Oculta(h) || (Janelas.Estilo(h) & Janelas.WS_CAPTION) != Janelas.WS_CAPTION) continue;
            int hr = DwmGetWindowAttribute(h, 5 /*CAPTION_BUTTON_BOUNDS*/, out Retangulo cb, 16);
            DwmGetWindowAttribute(h, 1 /*NCRENDERING_ENABLED*/, out int nc, 4);
            Console.WriteLine($"{Janelas.NomeProcesso(Janelas.Processo(h)),-20} {Janelas.Classe(h),-26} tituloProprio={Janelas.TituloProprio(h)} ncDWM={nc} botoesDWM(hr={hr:X}) {cb}");
        }
    }
}

static class TesteUwp
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr d, int x, int y, int w, int a, uint f);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    public static void Rodar()
    {
        var antes = Janelas.TodasDeNivelSuperior().ToHashSet();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:") { UseShellExecute = true });
        IntPtr h = IntPtr.Zero;
        for (int i = 0; i < 40 && h == IntPtr.Zero; i++)
        {
            Thread.Sleep(250);
            h = Janelas.TodasDeNivelSuperior().FirstOrDefault(w => !antes.Contains(w) && Janelas.Classe(w) == "ApplicationFrameWindow" && Janelas.IsWindowVisible(w));
        }
        if (h == IntPtr.Zero) { Console.WriteLine("configurações não abriu"); return; }
        ShowWindow(h, 9);
        SetWindowPos(h, new IntPtr(-1), 2700, 400, 400, 520, 0x10); // topmost no monitor da direita
        Thread.Sleep(1500);
        var m = Janelas.MolduraVisivel(h); var j = Janelas.Retangulo(h);
        Console.WriteLine($"configurações: tituloProprio={Janelas.TituloProprio(h)} moldura={m} janela={j}");
        string Amostra() => $"canto(+2,+2)={Tela.Pixel(m.Esquerda + 2, m.Topo + 2):X6} inf(+2,-3)={Tela.Pixel(m.Esquerda + 2, m.Base - 3):X6} dentro={Tela.Pixel(m.Esquerda + 40, m.Topo + 60):X6} fora={Tela.Pixel(m.Esquerda - 12, m.Topo + 60):X6}";
        Console.WriteLine("sem região: " + Amostra());
        Regioes.Aplicar(h, Regioes.Criar(m.Esquerda - j.Esquerda, m.Topo - j.Topo, m.Largura, m.Altura, new Layerfold.Core.Geometria.MascaraCanto(14), 0.5));
        Thread.Sleep(600);
        Console.WriteLine("com região: " + Amostra());
        Regioes.Remover(h);
        Thread.Sleep(300);
        PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
        Thread.Sleep(500);
        Console.WriteLine($"fechada: {!Janelas.IsWindow(h) || !Janelas.IsWindowVisible(h)}");
    }
}

static class TesteCoresItens
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));
    static string Foto(params string[] chaves) => string.Join("\n", chaves.SelectMany(c =>
    {
        using var k = Registry.CurrentUser.OpenSubKey(c);
        if (k is null) return new List<string> { "(sem chave) " + c };
        return k.GetValueNames().OrderBy(n => n).Select(n => c + "\\" + $"{n}={(k.GetValue(n) is byte[] b ? Convert.ToHexString(b) : k.GetValue(n))}").ToList();
    }));

    public static async Task Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-cores");
        string[] chaves = [@"Software\Microsoft\Windows\DWM", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", @"Control Panel\Desktop"];
        var antes = Foto(chaves);
        var m = new Layerfold.Modules.ModuloCores();
        var vals = Layerfold.Modules.CatalogoModulos.Cores.Configuracoes.ToDictionary(c => c.Chave, c => c.ValorPadrao);
        await m.Configurar(vals); await m.Ativar();
        Console.WriteLine($"ativar com os padrões (estado atual) mudou o registro? {antes != Foto(chaves)}");
        vals["destaque"] = JsonSerializer.SerializeToElement("verde");
        await m.Configurar(vals);
        Console.WriteLine("destaque verde: AccentColor=" + ((int?)Registry.CurrentUser.OpenSubKey(chaves[0])!.GetValue("AccentColor"))?.ToString("X8"));
        await Task.Delay(4000);
        await m.Reverter();
        var depois = Foto(chaves);
        Console.WriteLine(antes == depois ? "cores restauradas exatamente: sim" : "DIFERENÇAS:\n" + string.Join("\n", depois.Split('\n').Except(antes.Split('\n'))));

        var itensChaves = new[] { @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" };
        var antesI = Foto(itensChaves);
        var mi = new Layerfold.Modules.Barra.ModuloItensBarra();
        var vi = Layerfold.Modules.CatalogoModulos.ItensBarra.Configuracoes.ToDictionary(c => c.Chave, c => c.ValorPadrao);
        await mi.Configurar(vi); await mi.Ativar();
        Console.WriteLine($"itens: ativar com os padrões mudou o registro? {antesI != Foto(itensChaves)}");
        vi["visaoTarefas"] = JsonSerializer.SerializeToElement(false);
        await mi.Configurar(vi);
        Console.WriteLine("Visão de Tarefas escondida: ShowTaskViewButton=" + Registry.CurrentUser.OpenSubKey(itensChaves[0])!.GetValue("ShowTaskViewButton"));
        await Task.Delay(3000);
        await mi.Reverter();
        Console.WriteLine(antesI == Foto(itensChaves) ? "itens restaurados exatamente: sim" : "DIFERENÇAS nos itens");
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class TesteTemas
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));
    static string Foto()
    {
        var linhas = new List<string>();
        void Chave(string c, bool sub)
        {
            using var k = Registry.CurrentUser.OpenSubKey(c);
            if (k is null) { linhas.Add("(sem) " + c); return; }
            foreach (var n in k.GetValueNames().OrderBy(n => n)) linhas.Add(c + "\\" + n + "=" + k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
            if (sub) foreach (var s in k.GetSubKeyNames()) Chave(c + "\\" + s, true);
        }
        Chave(@"Control Panel\Desktop", false);
        Chave(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID", true);
        Chave(@"AppEvents\Schemes", true);
        return string.Join("\n", linhas);
    }

    public static async Task Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-temas");
        var antes = Foto();
        var mods = new Layerfold.Core.Modulos.IModulo[] { new Layerfold.Modules.Temas.ModuloPapelParede(), new Layerfold.Modules.Temas.ModuloIconesSistema(), new Layerfold.Modules.Temas.ModuloSons() };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var m in mods) { await m.Configurar(V(("tema", "aurora"))); await m.Ativar(); }
        Console.WriteLine($"aplicar 3 módulos: {sw.ElapsedMilliseconds} ms");
        using (var d = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) Console.WriteLine("WallPaper = " + d!.GetValue("WallPaper"));
        using (var c = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}\DefaultIcon")) Console.WriteLine("Este Computador = " + c?.GetValue(""));
        using (var s = Registry.CurrentUser.OpenSubKey(@"AppEvents\Schemes\Apps\.Default\SystemAsterisk\.Current")) Console.WriteLine("Asterisco = " + s?.GetValue(""));
        Console.WriteLine("arquivos gerados: " + Directory.GetFiles(Caminhos.Temas).Length);
        await Task.Delay(5000);
        foreach (var m in mods.Reverse()) await m.Reverter();
        var depois = Foto();
        if (antes == depois) Console.WriteLine("restaurado exatamente: sim");
        else
        {
            Console.WriteLine("DIFERENÇAS:");
            foreach (var l in depois.Split('\n').Except(antes.Split('\n'))) Console.WriteLine("  + " + l);
            foreach (var l in antes.Split('\n').Except(depois.Split('\n'))) Console.WriteLine("  - " + l);
        }
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class TestePacotes
{
    public static void Rodar(string pasta)
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-pacotes");
        if (Directory.Exists(Caminhos.Raiz)) Directory.Delete(Caminhos.Raiz, true);
        foreach (var z in Directory.GetFiles(pasta, "*.zip").OrderBy(x => x))
        {
            try
            {
                var t = ImportadorCursores.Importar([z]);
                Console.WriteLine($"{Path.GetFileName(z),-40} {t.Arquivos.Count,2} cursores  nome='{t.Nome}'  faltam: {string.Join(",", Cursores.Nomes.Except(t.Arquivos.Keys))}");
            }
            catch (Exception e) { Console.WriteLine($"{Path.GetFileName(z),-40} ERRO {e.Message}"); }
        }
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class TestePacoteAplicar
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));
    static string Foto()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")!;
        return string.Join("\n", k.GetValueNames().OrderBy(n => n).Select(n => n + "=" + k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames)));
    }
    public static async Task Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-pacote");
        var antes = Foto();
        var m = new Layerfold.Modules.Cursor.ModuloCursor();
        foreach (var p in Layerfold.Modules.Cursor.PacotesCursor.Todos)
            Console.WriteLine($"{p.Id,-30} {Layerfold.Modules.Cursor.PacotesCursor.Arquivos(p).Count} cursores extraídos");
        await m.Configurar(V(("tema", "pacote:mechtafork-clear-light"), ("tamanho", 32))); await m.Ativar();
        using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")!) Console.WriteLine("esquema: " + k.GetValue("") + " | Arrow = " + Path.GetFileName(k.GetValue("Arrow") as string ?? ""));
        await Task.Delay(3000);
        await m.Reverter();
        Console.WriteLine(antes == Foto() ? "cursores restaurados exatamente: sim" : "DIFERENÇAS nos cursores");
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class TesteAnimado
{
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string? c, string? t);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));

    public static async Task Rodar(string conteudo, string? midia)
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-animado");
        if (Directory.Exists(Caminhos.Raiz)) Directory.Delete(Caminhos.Raiz, true);
        string papelAntes;
        using (var d = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) papelAntes = d!.GetValue("WallPaper") as string ?? "";
        if (midia is not null)
        {
            var item = Layerfold.Modules.Animado.BibliotecaPapeis.Importar(Layerfold.Modules.Animado.TipoPapel.Animado, midia, "teste");
            Layerfold.Modules.CatalogoModulos.AtualizarPapeis();
            conteudo = "midia:" + item.Id;
        }
        var m = new Layerfold.Modules.Animado.ModuloPapelAnimado();
        var proc = System.Diagnostics.Process.GetCurrentProcess();
        await m.Configurar(V(("conteudo", conteudo), ("pausar", true), ("bateria", true)));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await m.Ativar();
        Console.WriteLine($"ativar: {sw.ElapsedMilliseconds} ms");
        await Task.Delay(1500);
        var janelas = Janelas.TodasDeNivelSuperior().Count; // as nossas não são de nível superior: são filhas do fundo
        IntPtr nossa = IntPtr.Zero;
        foreach (var p in new[] { FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null) })
        {
            var w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null);
            while (w != IntPtr.Zero && nossa == IntPtr.Zero) { nossa = FindWindowEx(w, IntPtr.Zero, null, "Layerfold.PapelAnimado"); w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null); }
            if (nossa == IntPtr.Zero) nossa = FindWindowEx(p, IntPtr.Zero, null, "Layerfold.PapelAnimado");
        }
        Console.WriteLine($"janela atrás dos ícones: {(nossa != IntPtr.Zero ? "sim, pai = " + Janelas.Classe(GetParent(nossa)) : "NÃO encontrada")}");
        Console.WriteLine($"telas animando: {Layerfold.Modules.Animado.MotorAnimado.Instancia.Animando}");
        proc.Refresh(); var cpu0 = proc.TotalProcessorTime; var t0 = DateTime.UtcNow;
        await Task.Delay(6000);
        proc.Refresh();
        double pct = (proc.TotalProcessorTime - cpu0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100;
        Console.WriteLine($"trocas de quadro de GIF: {Layerfold.Modules.Animado.Midias.TrocasGif}");
        Console.WriteLine($"CPU durante a animação: {pct:N2}% da máquina | memória {proc.WorkingSet64 / 1048576} MB");
        await m.Reverter();
        await Task.Delay(800);
        using (var d = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) Console.WriteLine("papel de parede restaurado: " + ((d!.GetValue("WallPaper") as string ?? "") == papelAntes));
        Console.WriteLine($"telas animando depois: {Layerfold.Modules.Animado.MotorAnimado.Instancia.Animando}");
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class GerarGif
{
    public static void Rodar(string arquivo)
    {
        var t = new Thread(() =>
        {
            var enc = new System.Windows.Media.Imaging.GifBitmapEncoder();
            for (int i = 0; i < 12; i++)
            {
                var dv = new System.Windows.Media.DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)(i * 20), 40, 120)), null, new System.Windows.Rect(0, 0, 320, 180));
                    dc.DrawEllipse(System.Windows.Media.Brushes.White, null, new System.Windows.Point(20 + i * 25, 90), 15, 15);
                }
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(320, 180, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(dv);
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            }
            using var fs = File.Create(arquivo); enc.Save(fs);
        });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
    }
}

static class TesteAjustes
{
    static Dictionary<string, JsonElement> V(params (string K, object V)[] kv) => kv.ToDictionary(x => x.K, x => JsonSerializer.SerializeToElement(x.V));
    [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    interface IDW { void SetWallpaper([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string? m, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string w);
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string GetWallpaper([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string? m);
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i); uint GetMonitorDevicePathCount(); }
    [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DW { }
    public static string Monitores()
    {
        var d = (IDW)new DW();
        var r = string.Join(" | ", Enumerable.Range(0, (int)d.GetMonitorDevicePathCount()).Select(i => Path.GetFileName(d.GetWallpaper(d.GetMonitorDevicePathAt((uint)i))) is { Length: > 0 } n ? n : "(sem imagem)"));
        return r;
    }

    public static async Task Rodar()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-ajustes");
        if (Directory.Exists(Caminhos.Raiz)) Directory.Delete(Caminhos.Raiz, true);
        var antes = Monitores();
        Console.WriteLine("antes:   " + antes);
        var direita = Telas.Listar().OrderBy(t => t.Area.Esquerda).Last();
        var p = new Layerfold.Modules.Temas.ModuloPapelParede();
        await p.Configurar(V(("tema", "aurora"), ("telas", direita.Dispositivo), ("proporcao", "ajustar"), ("saturacao", 160), ("matiz", 40)));
        await p.Ativar();
        Console.WriteLine("aplicado: " + Monitores() + $"  (só {direita.Dispositivo})");
        await Task.Delay(3000);
        await p.Reverter();
        var depois = Monitores();
        Console.WriteLine("revertido: " + depois);
        Console.WriteLine("papel de cada monitor restaurado exatamente: " + (antes == depois));

        bool shader = false;
        var t = new Thread(() => shader = Layerfold.Modules.Temas.EfeitoCor.Shader is not null);
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        Console.WriteLine("shader de cor compilado: " + shader);

        var a = new Layerfold.Modules.Animado.ModuloPapelAnimado();
        var cfg = new List<(string, object)> { ("conteudo", "cena:galaxia"), ("velocidade", 100) };
        await a.Configurar(V(cfg.ToArray())); await a.Ativar();
        await Task.Delay(2500);
        var proc = System.Diagnostics.Process.GetCurrentProcess(); proc.Refresh(); var c0 = proc.TotalProcessorTime; var t0 = DateTime.UtcNow;
        await Task.Delay(4000); proc.Refresh();
        Console.WriteLine($"galáxia 100%: CPU {(proc.TotalProcessorTime - c0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100:N2}% | telas {Layerfold.Modules.Animado.MotorAnimado.Instancia.Animando}");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await a.Configurar(V(("conteudo", "cena:galaxia"), ("velocidade", 200), ("saturacao", 170), ("matiz", 90), ("brilho", 10)));
        Console.WriteLine($"ajuste ao vivo (velocidade 200%, cor): {sw.ElapsedMilliseconds} ms, telas animando {Layerfold.Modules.Animado.MotorAnimado.Instancia.Animando}");
        proc.Refresh(); c0 = proc.TotalProcessorTime; t0 = DateTime.UtcNow;
        await Task.Delay(4000); proc.Refresh();
        Console.WriteLine($"galáxia 200% + cor (shader): CPU {(proc.TotalProcessorTime - c0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100:N2}%");
        await a.Reverter();
        Console.WriteLine("reanexações automáticas: " + Layerfold.Modules.Animado.MotorAnimado.Instancia.Recriacoes);
        Console.WriteLine("após desligar: " + Monitores() + " | igual ao início: " + (Monitores() == antes));
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class TesteCenas
{
    public static async Task Rodar(string[] ids)
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-cenas");
        var a = new Layerfold.Modules.Animado.ModuloPapelAnimado();
        var lista = ids.Length > 0 ? ids : Layerfold.Modules.Animado.CenasExtras.Todas.Select(c => c.Id).ToArray();
        var proc = System.Diagnostics.Process.GetCurrentProcess();
        foreach (var id in lista)
        {
            var v = new Dictionary<string, JsonElement> { ["conteudo"] = JsonSerializer.SerializeToElement("cena:" + id), ["pausar"] = JsonSerializer.SerializeToElement(false) };
            await a.Configurar(v);
            if (!a.Ativo) await a.Ativar();
            await Task.Delay(1500);
            proc.Refresh(); var c0 = proc.TotalProcessorTime; var t0 = DateTime.UtcNow;
            await Task.Delay(3000); proc.Refresh();
            Console.WriteLine($"{id,-10} CPU {(proc.TotalProcessorTime - c0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100,5:N2}%  mem {proc.WorkingSet64 / 1048576} MB");
        }
        await a.Reverter();
        Directory.Delete(Caminhos.Raiz, true);
    }
}

static class FolhaCenas
{
    public static void Gerar(string saida)
    {
        var png = Layerfold.Modules.Temas.Arquivos.EmSta(() =>
        {
            var grade = new System.Windows.Controls.Canvas { Width = 5 * 480, Height = 3 * 270, Background = System.Windows.Media.Brushes.Black };
            var todas = Layerfold.Modules.Animado.CenasExtras.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                var img = new System.Windows.Controls.Image { Source = Layerfold.Modules.Animado.FotoCena.Desenhar(todas[i], 1920, 1080), Width = 476, Height = 266 };
                System.Windows.Controls.Canvas.SetLeft(img, (i % 5) * 480 + 2); System.Windows.Controls.Canvas.SetTop(img, (i / 5) * 270 + 2);
                grade.Children.Add(img);
                var tb = new System.Windows.Controls.TextBlock { Text = todas[i].Id, Foreground = System.Windows.Media.Brushes.White, FontSize = 16, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(150, 0, 0, 0)), Padding = new System.Windows.Thickness(6, 2, 6, 2) };
                System.Windows.Controls.Canvas.SetLeft(tb, (i % 5) * 480 + 8); System.Windows.Controls.Canvas.SetTop(tb, (i / 5) * 270 + 8);
                grade.Children.Add(tb);
            }
            grade.Measure(new System.Windows.Size(grade.Width, grade.Height)); grade.Arrange(new System.Windows.Rect(0, 0, grade.Width, grade.Height)); grade.UpdateLayout();
            return Layerfold.Modules.Temas.Arquivos.Png(Layerfold.Modules.Temas.Arquivos.Rasterizar(grade, (int)grade.Width, (int)grade.Height));
        });
        File.WriteAllBytes(saida, png);
    }
}

static class TesteWidgets
{
    sealed class MidiaFalsa : Layerfold.Modules.Widgets.IFonteMidia
    {
        public Task<Layerfold.Modules.Widgets.InfoMidia?> Ler() => Task.FromResult<Layerfold.Modules.Widgets.InfoMidia?>(new("Noite Estrelada", "Orquestra Layerfold", true, null, "Spotify"));
        public Task Comando(Layerfold.Modules.Widgets.ComandoMidia c) => Task.CompletedTask;
    }

    public static async Task Folha(string saida)
    {
        Layerfold.Modules.Widgets.Clima? clima = null;
        try { clima = await Layerfold.Modules.Widgets.ServicoClima.Obter("São Paulo", false); Console.WriteLine($"clima: {clima?.Lugar} {clima?.Temperatura}° código {clima?.Codigo}, {clima?.Proximos.Count} dias"); }
        catch (Exception ex) { Console.WriteLine("clima falhou: " + ex.Message); }
        var leitor = new Layerfold.Modules.Widgets.LeituraSistema(); leitor.Ler(); await Task.Delay(1000);
        var leitura = leitor.Ler();
        if (!saida.Contains("scratchpad")) leitura = new Layerfold.Modules.Widgets.Leitura(23, 44, 7.1, 16, 61, "C:", 188, 1240, 96); // documentação: números de demonstração
        Console.WriteLine($"sistema: CPU {leitura.Cpu:0}% RAM {leitura.Ram:0}% ({leitura.RamUsadaGb:0.0}/{leitura.RamTotalGb:0} GB) disco {leitura.Unidade} {leitura.Disco:0}% rede ↓{leitura.DescidaKbs:0} ↑{leitura.SubidaKbs:0} KB/s");
        var png = Layerfold.Modules.Temas.Arquivos.EmSta(() =>
        {
            var ctx = new Layerfold.Modules.Widgets.ContextoWidget { Agora = new DateTime(2026, 12, 14, 9, 41, 27), Sistema = leitura, Clima = clima,
                Midia = new("Noite Estrelada", "Orquestra Layerfold", true, null, "Spotify") };
            var fundo = new System.Windows.Controls.Grid { Width = 4 * 360, Background = new System.Windows.Media.ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new Uri(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Layerfold", "temas", "papel-aurora-2560x1440.png")))) { Stretch = System.Windows.Media.Stretch.UniformToFill } };
            var colunas = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new System.Windows.Thickness(20) };
            foreach (var estilo in new[] { "vidro", "escuro", "claro", "destaque" })
            {
                var o = Layerfold.Modules.Widgets.OpcoesWidgets.Padrao with { Estilo = estilo, Segundos = estilo == "vidro", Cor = System.Windows.Media.Color.FromRgb(0xFF, 0x7A, 0x59) };
                var col = new System.Windows.Controls.StackPanel { Width = 340 };
                foreach (var id in Layerfold.Modules.Widgets.Widget.Ids)
                {
                    var w = Layerfold.Modules.Widgets.Widget.Criar(id, o);
                    w.Atualizar(ctx);
                    w.Margin = new System.Windows.Thickness(0, 0, 0, 14); w.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                    col.Children.Add(w);
                }
                colunas.Children.Add(col);
            }
            fundo.Children.Add(colunas);
            fundo.Measure(new System.Windows.Size(fundo.Width, double.PositiveInfinity));
            fundo.Arrange(new System.Windows.Rect(fundo.DesiredSize)); fundo.UpdateLayout();
            return Layerfold.Modules.Temas.Arquivos.Png(Layerfold.Modules.Temas.Arquivos.Rasterizar(fundo, (int)fundo.ActualWidth, (int)fundo.ActualHeight));
        });
        File.WriteAllBytes(saida, png);
    }

    public static async Task AoVivo()
    {
        Caminhos.Raiz = Path.Combine(Path.GetTempPath(), "layerfold-teste-widgets");
        Layerfold.Modules.Widgets.FonteMidia.Atual = new MidiaFalsa();
        var m = new Layerfold.Modules.Widgets.ModuloWidgets();
        var v = new Dictionary<string, JsonElement>();
        foreach (var id in Layerfold.Modules.Widgets.Widget.Ids) v[id] = JsonSerializer.SerializeToElement(true);
        v["cidade"] = JsonSerializer.SerializeToElement("Curitiba");
        await m.Configurar(v); 
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await m.Ativar();
        Console.WriteLine($"ativar: {sw.ElapsedMilliseconds} ms, janelas {Layerfold.Modules.Widgets.MotorWidgets.Instancia.Abertos}");
        await Task.Delay(4000);
        var proc = System.Diagnostics.Process.GetCurrentProcess();
        proc.Refresh(); var c0 = proc.TotalProcessorTime; var t0 = DateTime.UtcNow;
        await Task.Delay(10000); proc.Refresh();
        Console.WriteLine($"6 widgets (sem segundos): CPU {(proc.TotalProcessorTime - c0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100:N2}% | memória {proc.WorkingSet64 / 1048576} MB");
        v["segundos"] = JsonSerializer.SerializeToElement(true); v["estilo"] = JsonSerializer.SerializeToElement("claro");
        sw.Restart(); await m.Configurar(v);
        Console.WriteLine($"trocar estilo ao vivo: {sw.ElapsedMilliseconds} ms");
        proc.Refresh(); c0 = proc.TotalProcessorTime; t0 = DateTime.UtcNow;
        await Task.Delay(8000); proc.Refresh();
        Console.WriteLine($"6 widgets (com segundos): CPU {(proc.TotalProcessorTime - c0).TotalMilliseconds / (DateTime.UtcNow - t0).TotalMilliseconds / Environment.ProcessorCount * 100:N2}%");
        await m.Reverter();
        Console.WriteLine($"desligado: janelas {Layerfold.Modules.Widgets.MotorWidgets.Instancia.Abertos}");
        if (Directory.Exists(Caminhos.Raiz)) Directory.Delete(Caminhos.Raiz, true);
    }
}
