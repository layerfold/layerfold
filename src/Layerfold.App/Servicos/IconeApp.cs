using System.IO;
using System.Windows.Media.Imaging;
using Layerfold.App.Controles;

namespace Layerfold.App.Servicos;

/// <summary>Ícone do app: o logo das camadas, na cor de destaque atual.</summary>
public static class IconeApp
{
    /// <summary>Imagem para Window.Icon (barra de tarefas e Alt+Tab).</summary>
    public static BitmapSource Janela() => Logo.Renderizar(64);

    /// <summary>Grava um .ico com várias resoluções (entradas PNG, aceitas desde o Windows Vista).</summary>
    public static void SalvarIco(string arquivo)
    {
        int[] tamanhos = [16, 20, 24, 32, 40, 48, 64, 128, 256];
        var pngs = tamanhos.Select(t =>
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Logo.Renderizar(t)));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }).ToList();
        using var fs = File.Create(arquivo);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)tamanhos.Length);
        int offset = 6 + 16 * tamanhos.Length;
        for (int i = 0; i < tamanhos.Length; i++)
        {
            w.Write((byte)(tamanhos[i] >= 256 ? 0 : tamanhos[i])); w.Write((byte)(tamanhos[i] >= 256 ? 0 : tamanhos[i]));
            w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
            w.Write(pngs[i].Length); w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
    }
}
