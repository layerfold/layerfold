using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Layerfold.App.ViewModels;
using Layerfold.Core.Config;
using Layerfold.Core.Estado;

namespace Layerfold.App.Servicos;

/// <summary>
/// Modo de desenvolvimento (--capturas &lt;pasta&gt;): percorre as páginas nos dois temas e salva capturas.
/// Não aplica nada no sistema e não altera a configuração salva.
/// </summary>
public static class Capturas
{
    public static async Task Executar(Window janela, PrincipalViewModel vm, ConfigApp config, string pasta)
    {
        Directory.CreateDirectory(pasta);
        // Capturas vão para o README público: a página Apps usa uma lista fixa, não os programas deste PC.
        CatalogoApps.Demonstracao = () => [new("Google Chrome", null), new("Discord", null), new("Steam", null), new("Spotify", null), new("Microsoft Visual Studio Code", null), new("OBS Studio", null)];
        var original = vm.Rascunho();
        var perfil = vm.Perfis.First(p => p.Perfil.Id == "embutido-moderno");

        foreach (var tema in new[] { TemaApp.Escuro, TemaApp.Claro })
        {
            ServicoTema.Aplicar(tema, config.CorDestaque);
            foreach (var pagina in Enum.GetValues<Pagina>())
            {
                vm.PaginaAtual = pagina;
                if (pagina == Pagina.Modulos) vm.Experimentar(perfil.Perfil.Estado);
                else if (pagina == Pagina.Temas) vm.Experimentar(vm.Perfis.First(p => p.Perfil.Id == "tema-aurora").Perfil.Estado);
                else vm.Experimentar(original);
                await Task.Delay(900);
                var nome = $"{(int)pagina + 1}-{pagina}-{tema}".ToLowerInvariant();
                // Nunca copia a tela: o vidro da janela (e janelas por cima) mostrariam conteúdo do usuário.
                RenderizarEscala(janela, Path.Combine(pasta, nome + ".png"), 1.0);
                if (tema == TemaApp.Escuro && pagina is Pagina.Inicio or Pagina.Modulos)
                {
                    RenderizarEscala(janela, Path.Combine(pasta, nome + "-125.png"), 1.25);
                    RenderizarEscala(janela, Path.Combine(pasta, nome + "-150.png"), 1.5);
                }
            }
        }
        vm.Experimentar(original);
        ServicoTema.Aplicar(config.Tema, config.CorDestaque);
    }

    /// <summary>Renderiza o conteúdo em outra escala (simula DPI 125%/150%) sobre fundo sólido.</summary>
    private static void RenderizarEscala(Window janela, string arquivo, double escala)
    {
        var raiz = (FrameworkElement)janela.Content;
        int w = (int)(raiz.ActualWidth * escala), a = (int)(raiz.ActualHeight * escala);
        var rtb = new RenderTargetBitmap(w, a, 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.FindResource("FundoSolido"), null, new Rect(0, 0, raiz.ActualWidth, raiz.ActualHeight));
            dc.DrawRectangle(new VisualBrush(raiz), null, new Rect(0, 0, raiz.ActualWidth, raiz.ActualHeight));
        }
        rtb.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(arquivo);
        enc.Save(fs);
    }
}
