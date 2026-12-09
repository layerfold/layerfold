using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Layerfold.Core;

namespace Layerfold.App.Servicos;

/// <summary>
/// Ícones da página Apps.
/// 1) App instalado: o ícone do próprio programa (DisplayIcon do desinstalador), sem internet.
/// 2) Senão: o ícone do site oficial, baixado uma vez (mesmo serviço que a página meus-apps usava) e guardado
///    em AppData\Layerfold\icones-apps. Só o endereço do site do app é enviado.
/// Se nada der certo, a interface mostra a letra colorida.
/// </summary>
public static class IconesApps
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static string Pasta => Path.Combine(Caminhos.Raiz, "icones-apps");

    static IconesApps() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Layerfold");

    public static async Task<ImageSource?> Obter(AppCatalogo app, string? iconeLocal)
    {
        if (iconeLocal is not null && await Task.Run(() => DoArquivo(iconeLocal)) is { } local) return local;

        var host = new Uri(app.Url).Host;
        var cache = Path.Combine(Pasta, host + ".png");
        if (File.Exists(cache) && Carregar(await File.ReadAllBytesAsync(cache)) is { } salvo) return salvo;

        try
        {
            var bytes = await Http.GetByteArrayAsync($"https://www.google.com/s2/favicons?sz=64&domain={Uri.EscapeDataString(host)}");
            // O serviço devolve um globo genérico de 16 px quando não conhece o site: nesse caso fica a letra.
            if (Carregar(bytes) is not BitmapSource img || img.PixelWidth <= 16) return null;
            Directory.CreateDirectory(Pasta);
            await File.WriteAllBytesAsync(cache, bytes);
            return img;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or NotSupportedException) { return null; }
    }

    /// <summary>"C:\...\app.exe,0" ou "C:\...\icone.ico" → imagem de até 64 px.</summary>
    private static ImageSource? DoArquivo(string displayIcon)
    {
        try
        {
            var texto = displayIcon.Trim().Trim('"');
            int indice = 0;
            int virgula = texto.LastIndexOf(',');
            if (virgula > 2 && int.TryParse(texto[(virgula + 1)..].Trim(), out var i)) { indice = i; texto = texto[..virgula].Trim().Trim('"'); }
            texto = Environment.ExpandEnvironmentVariables(texto);
            if (!File.Exists(texto)) return null;
            using var icone = texto.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)
                ? new System.Drawing.Icon(texto, 64, 64)
                : System.Drawing.Icon.ExtractIcon(texto, indice, 64);
            if (icone is null) return null;
            var bmp = Imaging.CreateBitmapSourceFromHIcon(icone.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException) { return null; }
    }

    private static BitmapSource? Carregar(byte[] bytes)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException) { return null; }
    }
}
