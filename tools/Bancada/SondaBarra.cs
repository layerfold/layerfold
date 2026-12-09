using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Layerfold.Interop;

/// <summary>Sonda da barra de tarefas: estrutura, leitura do efeito e com que frequência o Explorer o reseta.</summary>
static class SondaBarra
{
    [StructLayout(LayoutKind.Sequential)] struct Accent { public int Estado, Flags, Cor, Anim; }
    [StructLayout(LayoutKind.Sequential)] struct Dados { public int Atributo; public IntPtr Dado; public int Tamanho; }
    [DllImport("user32.dll")] static extern bool GetWindowCompositionAttribute(IntPtr h, ref Dados d);
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr h, ref Dados d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr pai, IntPtr depois, string? cls, string? nome);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    static Accent Ler(IntPtr h)
    {
        var a = new Accent(); var p = Marshal.AllocHGlobal(16);
        try { Marshal.StructureToPtr(a, p, false); var d = new Dados { Atributo = 19, Dado = p, Tamanho = 16 }; GetWindowCompositionAttribute(h, ref d); return Marshal.PtrToStructure<Accent>(p); }
        finally { Marshal.FreeHGlobal(p); }
    }
    static void Escrever(IntPtr h, Accent a)
    {
        var p = Marshal.AllocHGlobal(16);
        try { Marshal.StructureToPtr(a, p, false); var d = new Dados { Atributo = 19, Dado = p, Tamanho = 16 }; SetWindowCompositionAttribute(h, ref d); }
        finally { Marshal.FreeHGlobal(p); }
    }

    static void Arvore(IntPtr h, int nivel)
    {
        for (var c = FindWindowEx(h, IntPtr.Zero, null, null); c != IntPtr.Zero; c = FindWindowEx(h, c, null, null))
        {
            Console.WriteLine($"{new string(' ', nivel * 2)}{Janelas.Classe(c)} {Janelas.Retangulo(c)} vis={Janelas.IsWindowVisible(c)}");
            if (nivel < 4) Arvore(c, nivel + 1);
        }
    }

    public static void Rodar()
    {
        var barra = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        Console.WriteLine($"Shell_TrayWnd {Janelas.Retangulo(barra)} pid {Janelas.Processo(barra)}");
        Arvore(barra, 1);
        for (var s = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_SecondaryTrayWnd", null); s != IntPtr.Zero; s = FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null))
        {
            Console.WriteLine($"Shell_SecondaryTrayWnd {Janelas.Retangulo(s)}");
            Arvore(s, 1);
        }
        var orig = Ler(barra);
        Console.WriteLine($"efeito original: estado={orig.Estado} flags={orig.Flags} cor={orig.Cor:X8}");

        // Cor sólida identificável (ABGR): verde-azulado 0x806020.
        var meu = new Accent { Estado = 1, Flags = 2, Cor = unchecked((int)0xFF806020) };
        Escrever(barra, meu);
        Thread.Sleep(200);
        var r = Janelas.Retangulo(barra);
        int px = r.Esquerda + r.Largura * 3 / 4, py = r.Topo + r.Altura - 3;
        Console.WriteLine($"pixel após aplicar: {Tela.Pixel(px, py):X6}");
        int perdidos = 0, amostras = 0; var sw = Stopwatch.StartNew(); var tempos = new List<long>();
        bool tinha = true;
        while (sw.ElapsedMilliseconds < 10000)
        {
            Thread.Sleep(50); amostras++;
            var c = Tela.Pixel(px, py) ?? 0;
            bool tem = Math.Abs((int)(c >> 16 & 0xFF) - 0x20) < 24 && Math.Abs((int)(c >> 8 & 0xFF) - 0x60) < 24 && Math.Abs((int)(c & 0xFF) - 0x80) < 24;
            if (!tem) perdidos++;
            if (tinha && !tem) tempos.Add(sw.ElapsedMilliseconds);
            tinha = tem;
        }
        Console.WriteLine($"10 s sem reaplicar: {perdidos}/{amostras} amostras sem o efeito; perdeu em {string.Join(",", tempos)} ms; pixel final {Tela.Pixel(px, py):X6}");
        SendMessage(barra, 0x031E /*WM_DWMCOMPOSITIONCHANGED*/, (IntPtr)1, IntPtr.Zero);
        Thread.Sleep(300);
        var fim = Ler(barra);
        Console.WriteLine($"após restaurar: estado={fim.Estado} flags={fim.Flags} cor={fim.Cor:X8}");
    }
}
