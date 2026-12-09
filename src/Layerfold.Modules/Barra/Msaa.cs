using System.Runtime.InteropServices;
using Accessibility;

namespace Layerfold.Modules.Barra;

/// <summary>Leitura dos botões da barra por MSAA (oleacc): nativo, sem injeção, ~2 ms por leitura.</summary>
internal static class Msaa
{
    private static readonly Guid IID_IAccessible = new("618736E0-3C3D-11CF-810C-00AA00389B71");
    private const uint OBJID_CLIENT = 0xFFFFFFFC;

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr h, uint obj, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [DllImport("oleacc.dll")]
    private static extern int AccessibleChildren(IAccessible pai, int inicio, int n, [Out] object[] filhos, out int obtidos);

    /// <summary>Extremos horizontais (tela) dos botões visíveis da lista de tarefas, ou null.</summary>
    public static (int Esquerda, int Direita)? ExtensaoBotoes(IntPtr lista)
    {
        var iid = IID_IAccessible;
        if (AccessibleObjectFromWindow(lista, OBJID_CLIENT, ref iid, out var o) != 0 || o is not IAccessible a) return null;
        try
        {
            int n = a.accChildCount;
            if (n <= 0) return null;
            var filhos = new object[n];
            AccessibleChildren(a, 0, n, filhos, out int obtidos);
            int esq = int.MaxValue, dir = int.MinValue;
            for (int i = 0; i < obtidos; i++)
            {
                int l, w;
                if (filhos[i] is int id) a.accLocation(out l, out _, out w, out _, id);
                else if (filhos[i] is IAccessible f) f.accLocation(out l, out _, out w, out _, 0);
                else continue;
                if (w <= 0) continue;
                esq = Math.Min(esq, l); dir = Math.Max(dir, l + w);
            }
            return esq == int.MaxValue ? null : (esq, dir);
        }
        finally { Marshal.ReleaseComObject(a); }
    }
}
