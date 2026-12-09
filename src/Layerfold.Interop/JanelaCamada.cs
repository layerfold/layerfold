using System.Runtime.InteropServices;

namespace Layerfold.Interop;

/// <summary>
/// Janela "camada" (layered) com alfa por pixel, que não recebe cliques nem foco e não aparece na
/// barra de tarefas. Usada para desenhar a franja suavizada dos cantos. Criar/usar só na thread do laço.
/// </summary>
public sealed class JanelaCamada : IDisposable
{
    private const string Classe = "Layerfold.Camada";
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX = 0x80000 /*LAYERED*/ | 0x20 /*TRANSPARENT*/ | 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_HIDEWINDOW = 0x80, SWP_NOOWNERZORDER = 0x200;
    private const uint ULW_ALPHA = 2;

    private static WndProc? _proc;
    private static bool _registrada;

    public IntPtr Handle { get; private set; }
    private int _w, _h;
    private bool _visivel;

    private delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClass
    {
        public uint style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string? lpszMenuName; public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Ponto { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Tamanho { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] private struct Blend { public byte Op, Flags, Alpha, Format; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WndClass wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint ex, string cls, string nome, uint estilo, int x, int y, int w, int h, IntPtr pai, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dcTela, ref Ponto pos, ref Tamanho tam, IntPtr dcOrigem, ref Ponto posOrigem, int chave, ref Blend b, uint f);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader bi, uint uso, out IntPtr bits, IntPtr secao, uint offset);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? nome);

    public JanelaCamada()
    {
        if (!_registrada)
        {
            _proc = (h, m, w, l) => DefWindowProc(h, m, w, l);
            var wc = new WndClass { lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc), hInstance = GetModuleHandle(null), lpszClassName = Classe };
            RegisterClass(ref wc);
            _registrada = true;
        }
        Handle = CreateWindowEx(WS_EX, Classe, "", WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        if (Handle == IntPtr.Zero) throw new InvalidOperationException("Não foi possível criar a janela de camada.");
    }

    /// <summary>Desenha pixels BGRA pré-multiplicados (w*h*4 bytes, linha 0 no topo) na posição de tela (x, y).</summary>
    public void Desenhar(byte[] bgra, int x, int y, int w, int h)
    {
        var tela = GetDC(IntPtr.Zero);
        var mem = CreateCompatibleDC(tela);
        var bi = new BitmapInfoHeader { biSize = Marshal.SizeOf<BitmapInfoHeader>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var bmp = CreateDIBSection(mem, ref bi, 0, out var bits, IntPtr.Zero, 0);
        try
        {
            Marshal.Copy(bgra, 0, bits, w * h * 4);
            var antigo = SelectObject(mem, bmp);
            var pos = new Ponto { X = x, Y = y };
            var tam = new Tamanho { W = w, H = h };
            var orig = new Ponto();
            var blend = new Blend { Op = 0, Alpha = 255, Format = 1 /*AC_SRC_ALPHA*/ };
            UpdateLayeredWindow(Handle, tela, ref pos, ref tam, mem, ref orig, 0, ref blend, ULW_ALPHA);
            SelectObject(mem, antigo);
            _w = w; _h = h;
        }
        finally
        {
            DeleteObject(bmp);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, tela);
        }
    }

    /// <summary>Move para (x, y) e coloca logo abaixo de <paramref name="inserirDepois"/> na ordem Z (sem roubar foco).</summary>
    public void Posicionar(int x, int y, IntPtr inserirDepois)
    {
        uint f = SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | (_visivel ? 0 : SWP_SHOWWINDOW);
        SetWindowPos(Handle, inserirDepois, x, y, 0, 0, f);
        _visivel = true;
    }

    public void Esconder()
    {
        if (!_visivel) return;
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_HIDEWINDOW | 0x4 /*NOZORDER*/);
        _visivel = false;
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
        Handle = IntPtr.Zero;
    }
}

/// <summary>Leitura de pixels da tela (não inclui janelas "camada", então não lê as nossas sobreposições).</summary>
public static class Tela
{
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);

    /// <summary>Cor 0x00RRGGBB do pixel, ou null se fora da tela.</summary>
    public static uint? Pixel(int x, int y)
    {
        var dc = GetDC(IntPtr.Zero);
        try
        {
            uint c = GetPixel(dc, x, y);
            if (c == 0xFFFFFFFF) return null;
            return ((c & 0xFF) << 16) | (c & 0xFF00) | ((c >> 16) & 0xFF); // COLORREF (BGR) → RGB
        }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    /// <summary>Janela imediatamente acima na ordem Z (GW_HWNDPREV).</summary>
    public static IntPtr Acima(IntPtr h) => GetWindow(h, 3);
}
