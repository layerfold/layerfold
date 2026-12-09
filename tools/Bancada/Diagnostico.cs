using System.Diagnostics;
using System.Runtime.InteropServices;
using Layerfold.Core.Geometria;
using Layerfold.Interop;

/// <summary>Teste isolado: região grande em uma janela-alvo nossa; compara hit-test e pixel no canto. Não salva imagens.</summary>
static class Diagnostico
{
    [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);

    public static string? Pasta;
    static void Foto(IntPtr h, string nome, Action<string> L)
    {
        if (Pasta is null) return;
        Directory.CreateDirectory(Pasta);
        bool a = CapturaSegura.Capturar(h, Path.Combine(Pasta, nome + "-janela.png"));
        bool b = CapturaSegura.Capturar(h, Path.Combine(Pasta, nome + "-cantos.png"), 8);
        L($"  foto {nome}: {(a && b ? "ok" : "PULADA (janela coberta)")}");
    }

    static IntPtr Raiz(int x, int y) => GetAncestor(WindowFromPoint(new P { X = x, Y = y }), 2);

    public static void Rodar(IntPtr h, Action<string> L)
    {
        var m = Janelas.MolduraVisivel(h);
        L($"alvo no ponto central: {Raiz(m.Esquerda + m.Largura / 2, m.Topo + m.Altura / 2) == h}");
        DwmGetWindowAttribute(h, 1 /*NCRENDERING_ENABLED*/, out int nc, 4);
        L($"DWM desenha a moldura (antes): {nc}");
        void Amostra(string rotulo)
        {
            Thread.Sleep(300);
            var j = Janelas.Retangulo(h);
            DwmGetWindowAttribute(h, 1, out int n, 4);
            L($"[{rotulo}] ncDWM={n} região={Janelas.TipoRegiao(h, out var cx)} {cx} | canto(+3,+3): hit={(Raiz(m.Esquerda + 3, m.Topo + 3) == h ? "alvo" : "outro")} cor={Tela.Pixel(m.Esquerda + 3, m.Topo + 3):X6} | inf.esq(+3,-4): hit={(Raiz(m.Esquerda + 3, m.Base - 4) == h ? "alvo" : "outro")} cor={Tela.Pixel(m.Esquerda + 3, m.Base - 4):X6}");
        }
        Amostra("sem região");
        Foto(h, "a-original", L);
        var rgn = Regioes.Criar(m.Esquerda - Janelas.Retangulo(h).Esquerda, m.Topo - Janelas.Retangulo(h).Topo, m.Largura, m.Altura, new MascaraCanto(30), 0.5);
        Regioes.Aplicar(h, rgn);
        Amostra("região raio 30");
        Foto(h, "b-regiao-moldura-dwm", L);
        int pol = 2; // DWMNCRP_ENABLED
        int hr = DwmSetWindowAttribute(h, 2 /*NCRENDERING_POLICY*/, ref pol, 4);
        L($"forçar moldura DWM de outro processo: HRESULT {hr:X8}");
        Amostra("região + política");
        pol = 1; // DWMNCRP_DISABLED
        hr = DwmSetWindowAttribute(h, 2, ref pol, 4);
        L($"desligar moldura DWM: HRESULT {hr:X8}");
        Regioes.Aplicar(h, Regioes.Criar(m.Esquerda - Janelas.Retangulo(h).Esquerda, m.Topo - Janelas.Retangulo(h).Topo, m.Largura, m.Altura, new MascaraCanto(30), 0.5));
        Amostra("região + moldura DWM desligada");
        Foto(h, "c-regiao-moldura-classica", L);
        pol = 0; DwmSetWindowAttribute(h, 2, ref pol, 4);
        Regioes.Remover(h);
        Amostra("removida");
    }
}

static class CapturaSegura
{
    [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

    /// <summary>
    /// Captura só o retângulo visível da janela, e só se uma grade de pontos internos pertence a ela
    /// (garante que nenhuma outra janela do usuário entre na imagem). Fora dos cantos recortados,
    /// aparece apenas o que está imediatamente atrás (poucos pixels).
    /// </summary>
    public static string Motivo = "";

    static bool Perto(uint? c, uint alvo, int tol) => c is uint v
        && Math.Abs((int)(v >> 16 & 0xFF) - (int)(alvo >> 16 & 0xFF)) <= tol
        && Math.Abs((int)(v >> 8 & 0xFF) - (int)(alvo >> 8 & 0xFF)) <= tol
        && Math.Abs((int)(v & 0xFF) - (int)(alvo & 0xFF)) <= tol;
    public static bool Capturar(IntPtr h, string arquivo, int ampliarCanto = 0, IntPtr fundo = default, uint corAlvo = 0)
    {
        var m = Janelas.MolduraVisivel(h);
        if (fundo == IntPtr.Zero) { Motivo = "sem fundo neutro da bancada"; return false; }
        // Verificação por cor: fora dos cantos tem que estar o fundo da bancada; dentro, a cor do alvo.
        if (fundo != IntPtr.Zero)
            foreach (var (x, y) in new[] { (m.Esquerda - 12, m.Topo - 12), (m.Direita + 12, m.Topo - 12), (m.Esquerda - 12, m.Base + 12), (m.Direita + 12, m.Base + 12) })
                if (!Perto(Tela.Pixel(x, y), 0x4A6F96, 24)) { Motivo = $"fora ({x},{y}) = {Tela.Pixel(x, y):X6}"; return false; }
        for (int gx = 1; gx < 8; gx++)
        for (int gy = 4; gy < 8; gy++)
        {
            int x = m.Esquerda + m.Largura * gx / 8, y = m.Topo + m.Altura * gy / 8;
            if (fundo != IntPtr.Zero && Tela.Pixel(x, y) != corAlvo) { Motivo = $"dentro ({x},{y}) = {Tela.Pixel(x, y):X6} ≠ {corAlvo:X6}"; return false; }
        }
        using var bmp = new System.Drawing.Bitmap(m.Largura, m.Altura);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            var dst = g.GetHdc(); var tela = GetDC(IntPtr.Zero);
            BitBlt(dst, 0, 0, m.Largura, m.Altura, tela, m.Esquerda, m.Topo, 0x00CC0020 | 0x40000000);
            ReleaseDC(IntPtr.Zero, tela); g.ReleaseHdc(dst);
        }
        if (ampliarCanto <= 0) { bmp.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png); return true; }
        // Mosaico 2x2 dos quatro cantos (20x20 px cada), ampliados.
        const int t = 20; int z = ampliarCanto;
        using var mos = new System.Drawing.Bitmap(2 * t * z + z, 2 * t * z + z);
        using (var g = System.Drawing.Graphics.FromImage(mos))
        {
            g.Clear(System.Drawing.Color.Magenta);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            var origens = new[] { (0, 0), (m.Largura - t, 0), (0, m.Altura - t), (m.Largura - t, m.Altura - t) };
            for (int i = 0; i < 4; i++)
            {
                var (ox, oy) = origens[i];
                int dx = (i % 2) * (t * z + z), dy = (i / 2) * (t * z + z);
                g.DrawImage(bmp, new System.Drawing.Rectangle(dx, dy, t * z, t * z), new System.Drawing.Rectangle(ox, oy, t, t), System.Drawing.GraphicsUnit.Pixel);
            }
        }
        mos.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png);
        return true;
    }
}
