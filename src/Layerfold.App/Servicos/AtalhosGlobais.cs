using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Layerfold.App.Servicos;

/// <summary>
/// Atalhos que funcionam em qualquer lugar (RegisterHotKey, sem gancho de teclado):
/// Ctrl+Alt+Shift+R reverte tudo; Ctrl+Alt+Shift+P aplica o próximo perfil em destaque.
/// </summary>
public sealed class AtalhosGlobais : IDisposable
{
    private const int WM_HOTKEY = 0x0312, IdReverter = 0x4C46, IdPerfil = 0x4C47;
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);

    private readonly HwndSource _janela;
    private readonly Action _reverter, _proximoPerfil;
    private bool _registrados;

    public AtalhosGlobais(Action reverter, Action proximoPerfil)
    {
        _reverter = reverter;
        _proximoPerfil = proximoPerfil;
        // Janela só de mensagens (não aparece).
        _janela = new HwndSource(new HwndSourceParameters("Layerfold.Atalhos") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
        _janela.AddHook(Mensagem);
    }

    /// <summary>Liga ou desliga. Devolve falso se outro programa já usa a combinação.</summary>
    public bool Definir(bool ligado)
    {
        if (ligado == _registrados) return true;
        if (!ligado)
        {
            UnregisterHotKey(_janela.Handle, IdReverter);
            UnregisterHotKey(_janela.Handle, IdPerfil);
            _registrados = false;
            return true;
        }
        uint mods = MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT;
        bool a = RegisterHotKey(_janela.Handle, IdReverter, mods, 'R');
        bool b = RegisterHotKey(_janela.Handle, IdPerfil, mods, 'P');
        _registrados = a || b;
        return a && b;
    }

    private IntPtr Mensagem(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratado)
    {
        if (msg != WM_HOTKEY) return IntPtr.Zero;
        if (w.ToInt32() == IdReverter) { _reverter(); tratado = true; }
        else if (w.ToInt32() == IdPerfil) { _proximoPerfil(); tratado = true; }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Definir(false);
        _janela.Dispose();
    }
}
