using System.Runtime.InteropServices;
using System.Text.Json;

namespace Layerfold.Interop;

/// <summary>
/// Papel de parede por monitor e posição pela interface oficial IDesktopWallpaper (Windows 8+, inclusive 10 e 11).
/// Guarda, antes da primeira mudança, a imagem original de cada monitor e a posição, para devolver exatamente.
/// </summary>
public static class PapelPorTela
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
        uint GetMonitorDevicePathCount();
        Retangulo GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
        int GetPosition();
        // (métodos de apresentação de slides não usados)
    }

    /// <summary>Posições: 0 centro, 1 lado a lado, 2 esticar, 3 ajustar, 4 preencher, 5 estender.</summary>
    public static int Posicao(string proporcao) => proporcao switch
    {
        "centralizar" => 0, "lado" => 1, "esticar" => 2, "ajustar" => 3, "estender" => 5, _ => 4,
    };

    private sealed record Original(int Posicao, Dictionary<string, string> Monitores);

    // Criado pelo CLSID e pedido pela interface (QueryInterface): funciona mesmo se o mesmo objeto COM já
    // tiver sido criado por outro código do processo com outra classe .NET.
    private static IDesktopWallpaper Criar() =>
        (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))!)!;

    /// <summary>
    /// Aplica a imagem na(s) tela(s): "todas", "principal" ou o dispositivo (\\.\DISPLAYn) de um monitor.
    /// </summary>
    public static void Definir(string backup, string imagem, string telas, string proporcao)
    {
        var dw = Criar();
        try
        {
            Guardar(backup, dw);
            dw.SetPosition(Posicao(proporcao));
            var alvo = Alvos(dw, telas);
            if (alvo.Count == 0 || telas is "todas" or "") dw.SetWallpaper(null, imagem);
            else foreach (var id in alvo) dw.SetWallpaper(id, imagem);
        }
        finally { Marshal.ReleaseComObject(dw); }
    }

    /// <summary>Devolve a imagem de cada monitor e a posição originais. Falso se não havia nada guardado.</summary>
    public static bool Restaurar(string backup)
    {
        if (!File.Exists(backup)) return false;
        var o = JsonSerializer.Deserialize<Original>(File.ReadAllText(backup));
        if (o is not null)
        {
            var dw = Criar();
            try
            {
                dw.SetPosition(o.Posicao);
                // Papel definido do jeito clássico (SPI) aparece como caminho vazio: nesse caso quem devolve é
                // o registro (o chamador repinta), em vez de aplicar uma imagem vazia.
                if (o.Monitores.Values.All(string.IsNullOrEmpty)) { File.Delete(backup); return false; }
                foreach (var (id, img) in o.Monitores)
                    try { if (!string.IsNullOrEmpty(img)) dw.SetWallpaper(id, img); } catch (COMException) { /* monitor desconectado */ }
            }
            finally { Marshal.ReleaseComObject(dw); }
        }
        File.Delete(backup);
        return true;
    }

    private static void Guardar(string backup, IDesktopWallpaper dw)
    {
        if (File.Exists(backup)) return; // guarda só o PRIMEIRO original
        var mon = new Dictionary<string, string>();
        for (uint i = 0; i < dw.GetMonitorDevicePathCount(); i++)
        {
            var id = dw.GetMonitorDevicePathAt(i);
            try { mon[id] = dw.GetWallpaper(id) ?? ""; } catch (COMException) { }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        File.WriteAllText(backup, JsonSerializer.Serialize(new Original(dw.GetPosition(), mon)));
    }

    /// <summary>Ids (caminhos de dispositivo) dos monitores escolhidos, casando pelo retângulo da tela.</summary>
    private static List<string> Alvos(IDesktopWallpaper dw, string telas)
    {
        var escolhidas = Telas.Listar().Where(t => telas == "principal" ? t.Principal : string.Equals(t.Dispositivo, telas, StringComparison.OrdinalIgnoreCase)).ToList();
        var ids = new List<string>();
        for (uint i = 0; i < dw.GetMonitorDevicePathCount(); i++)
        {
            var id = dw.GetMonitorDevicePathAt(i);
            try
            {
                var r = dw.GetMonitorRECT(id);
                if (escolhidas.Any(t => t.Area.Esquerda == r.Esquerda && t.Area.Topo == r.Topo && t.Area.Largura == r.Largura)) ids.Add(id);
            }
            catch (COMException) { }
        }
        return ids;
    }
}
