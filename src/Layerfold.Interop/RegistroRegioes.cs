using System.Globalization;

namespace Layerfold.Interop;

/// <summary>
/// Lista persistente das janelas que receberam região nossa. Regiões NÃO somem quando o nosso processo
/// morre; esta lista permite que o Guard (ou a próxima abertura) as remova.
/// </summary>
public static class RegistroRegioes
{
    private static readonly object _trava = new();

    public static void Gravar(string caminho, IEnumerable<IntPtr> janelas)
    {
        lock (_trava)
        {
            // hwnd;pid;classe — pid e classe evitam mexer em outra janela caso o handle tenha sido reutilizado.
            var linhas = janelas.Select(h => string.Join(";", h.ToInt64().ToString(CultureInfo.InvariantCulture), Janelas.Processo(h), Janelas.Classe(h))).ToArray();
            if (linhas.Length == 0)
            {
                if (File.Exists(caminho)) File.Delete(caminho);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
            var tmp = caminho + ".tmp";
            File.WriteAllLines(tmp, linhas);
            File.Move(tmp, caminho, true);
        }
    }

    /// <summary>Remove a região de todas as janelas da lista que ainda existem e apaga a lista.</summary>
    public static int Restaurar(string caminho)
    {
        lock (_trava)
        {
            if (!File.Exists(caminho)) return 0;
            int n = 0;
            foreach (var l in File.ReadAllLines(caminho))
            {
                var p = l.Split(';', 3);
                if (p.Length < 3 || !long.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) continue;
                var h = new IntPtr(v);
                if (!Janelas.IsWindow(h) || Janelas.Processo(h).ToString(CultureInfo.InvariantCulture) != p[1] || Janelas.Classe(h) != p[2]) continue;
                Regioes.Remover(h);
                n++;
            }
            File.Delete(caminho);
            return n;
        }
    }
}
