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
        // Nem a música que está tocando nem a cidade da pessoa aparecem nas capturas.
        Layerfold.Modules.Widgets.FonteMidia.Atual = new MidiaDemonstracao();
        WidgetsViewModel.CidadeDemonstracao = "Rio de Janeiro";
        WidgetsViewModel.LeituraDemonstracao = new Layerfold.Modules.Widgets.Leitura(23, 44, 7.1, 16, 61, "C:", 188, 1240, 96);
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
                var ocioso = System.Diagnostics.Stopwatch.StartNew();
                var espera = janela.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle).Task;
                bool chegou = await Task.WhenAny(espera, Task.Delay(5000)) == espera;
                Atividade.Registrar($"Capturas: {pagina}/{tema} ocioso {(chegou ? ocioso.ElapsedMilliseconds + " ms" : "NUNCA (5 s)")}");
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
        // Extra: cartão do cursor ligado, com um pacote incluído escolhido (galeria + ponteiros).
        ServicoTema.Aplicar(TemaApp.Escuro, config.CorDestaque);
        var comCursor = original.Clonar();
        var cur = comCursor.Obter(Layerfold.Modules.IdsModulo.Cursor);
        cur.Ativo = true;
        cur.Valores["tema"] = System.Text.Json.JsonSerializer.SerializeToElement("pacote:mechtafork-gradient-light");
        comCursor.Modulos[Layerfold.Modules.IdsModulo.Cursor] = cur;
        vm.PaginaAtual = Pagina.Modulos;
        vm.Experimentar(comCursor);
        await Task.Delay(1200);
        if (Descendentes(janela).OfType<FrameworkElement>().FirstOrDefault(e => e.DataContext is ModuloViewModel m && m.EhCursor && e is System.Windows.Controls.ContentPresenter) is { } cartao)
        {
            cartao.BringIntoView(new Rect(0, Math.Max(0, cartao.ActualHeight - 520), cartao.ActualWidth, 520)); // galeria e ponteiros
            await Task.Delay(700);
        }
        RenderizarEscala(janela, Path.Combine(pasta, "10-cursor-escuro.png"), 1.0);

        // Extra: painel rápido da bandeja.
        vm.Experimentar(original);
        var rapido = new Views.PainelRapido(vm, () => { });
        rapido.Mostrar();
        await Task.Delay(700);
        RenderizarEscala(rapido, Path.Combine(pasta, "11-bandeja-escuro.png"), 1.0);
        rapido.Close();

        vm.Experimentar(original);
        ServicoTema.Aplicar(config.Tema, config.CorDestaque);
    }

    private static IEnumerable<DependencyObject> Descendentes(DependencyObject d)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var f = VisualTreeHelper.GetChild(d, i);
            yield return f;
            foreach (var x in Descendentes(f)) yield return x;
        }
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

/// <summary>Música de demonstração para as capturas (nunca a que está tocando no PC).</summary>
internal sealed class MidiaDemonstracao : Layerfold.Modules.Widgets.IFonteMidia
{
    public Task<Layerfold.Modules.Widgets.InfoMidia?> Ler() =>
        Task.FromResult<Layerfold.Modules.Widgets.InfoMidia?>(new("Noite Estrelada", "Orquestra Layerfold", true, null, "Spotify"));
    public Task Comando(Layerfold.Modules.Widgets.ComandoMidia c) => Task.CompletedTask;
}
