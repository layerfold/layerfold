using System.IO;
using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;
using Layerfold.Modules.Temas;

namespace Layerfold.Modules.Animado;

/// <summary>
/// Papel de parede animado (Windows 10 e 11): um tema animado, uma das cenas, um GIF ou um vídeo, atrás dos
/// ícones da área de trabalho. Tela, proporção, velocidade e cores mudam ao vivo. O papel de parede comum fica
/// por baixo como reserva (aparece quando a animação pausa). Ao desligar, tudo volta ao original.
/// </summary>
public sealed class ModuloPapelAnimado : IModulo
{
    public const string Id = "papel-animado";

    public static DescritorModulo CriarDescritor()
    {
        var midias = BibliotecaPapeis.Listar(TipoPapel.Animado);
        var opcoes = CatalogoTemas.Ids.Select(t => "anim:" + t).Concat(CenasExtras.Todas.Select(c => "cena:" + c.Id)).Concat(midias.Select(m => "midia:" + m.Id)).ToList();
        var rotulos = CatalogoTemas.Todos.ToDictionary(t => "anim:" + t.Id, t => TextosModulos.Traduzir(t.ChaveNome) + " ▶")
            .Concat(CenasExtras.Todas.ToDictionary(c => "cena:" + c.Id, c => TextosModulos.Traduzir(c.ChaveNome)))
            .Concat(midias.ToDictionary(m => "midia:" + m.Id, m => "📁 " + m.Nome)).ToDictionary(kv => kv.Key, kv => kv.Value);
        var itens = new List<DefinicaoConfig> { new ConfigSelecao("conteudo", "Mod.Animado.Conteudo", opcoes, opcoes[0]) { Rotulos = rotulos } };
        if (CatalogoModulos.OpcaoTelas("Mod.Telas") is { } telas) itens.Add(telas);
        itens.AddRange(OpcoesImagem(animado: true));
        itens.Add(new ConfigAlternar("pausar", "Mod.Animado.Pausar", true) { ChaveAviso = "Aviso.Animado" });
        itens.Add(new ConfigAlternar("bateria", "Mod.Animado.Bateria", true));
        return new(Id, "Mod.Animado", "IcoAnimado", "Tag.Tema", itens);
    }

    /// <summary>Proporção, velocidade (só animado) e cores — as mesmas opções do papel de parede comum.</summary>
    public static IEnumerable<DefinicaoConfig> OpcoesImagem(bool animado)
    {
        yield return new ConfigSelecao("proporcao", "Mod.Imagem.Proporcao",
            animado ? ["preencher", "ajustar", "esticar", "centralizar"] : ["preencher", "ajustar", "esticar", "centralizar", "lado", "estender"], "preencher");
        if (animado) yield return new ConfigSlider("velocidade", "Mod.Imagem.Velocidade", 25, 300, 100, 5, "%");
        yield return new ConfigSlider("brilho", "Mod.Imagem.Brilho", -50, 50, 0, 1, "%");
        yield return new ConfigSlider("contraste", "Mod.Imagem.Contraste", 50, 150, 100, 1, "%");
        yield return new ConfigSlider("saturacao", "Mod.Imagem.Saturacao", 0, 200, 100, 1, "%");
        yield return new ConfigSlider("matiz", "Mod.Imagem.Matiz", -180, 180, 0, 1, "°");
    }

    public static AjusteCor LerCor(EstadoModulo e) => new(
        e.Numero("brilho", 0) / 100.0, e.Numero("contraste", 100) / 100.0, e.Numero("saturacao", 100) / 100.0, e.Numero("matiz", 0));

    private string _conteudo = "anim:aurora", _telas = "todas";
    private AjustesAnimado _ajustes = new("todas", "preencher", 1, AjusteCor.Neutro, true, true);

    public DescritorModulo Descritor => CatalogoModulos.PapelAnimado;
    public bool SuportadoNesteSistema => true;
    public bool Ativo { get; private set; }

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        var e = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        var conteudo = e.Texto("conteudo", "anim:aurora");
        var telas = e.Texto("telas", "todas");
        _ajustes = new AjustesAnimado(telas, e.Texto("proporcao", "preencher"), e.Numero("velocidade", 100) / 100.0, LerCor(e),
            e.Logico("pausar", true), e.Logico("bateria", true));
        bool reiniciar = conteudo != _conteudo || telas != _telas;
        _conteudo = conteudo; _telas = telas;
        if (!Ativo) return Task.CompletedTask;
        // Só conteúdo e tela exigem recriar as janelas; o resto muda ao vivo, sem piscar.
        return reiniciar ? Task.Run(Aplicar) : Task.Run(() => MotorAnimado.Instancia.AjustarAoVivo(_ajustes));
    }

    public async Task Ativar() { await Task.Run(Aplicar); Ativo = true; }
    public Task Desativar() => Reverter();

    public Task Reverter()
    {
        Ativo = false;
        return Task.Run(() =>
        {
            MotorAnimado.Instancia.Parar();
            if (!AparenciaSistema.RestaurarPapel(Caminhos.BackupPapelAnimado)) AparenciaSistema.RepintarPapel();
            try { File.Delete(Caminhos.MarcaAnimado); } catch (IOException) { }
        });
    }

    private void Aplicar()
    {
        Directory.CreateDirectory(Caminhos.Raiz);
        File.WriteAllText(Caminhos.MarcaAnimado, ""); // se o app cair, o vigia repinta o fundo
        var tela = Telas.Listar().FirstOrDefault(t => t.Principal);
        int w = Math.Clamp(tela?.Area.Largura ?? 1920, 800, 3840), h = Math.Clamp(tela?.Area.Altura ?? 1080, 600, 2160);
        Func<double, double, MotorAnimado.Velocidade, System.Windows.FrameworkElement> criar;
        if (_conteudo.StartsWith("midia:") && BibliotecaPapeis.Obter(TipoPapel.Animado, _conteudo[6..]) is { } m)
        {
            var arq = m.Caminho(TipoPapel.Animado);
            criar = (lw, lh, vel) => Midias.Criar(arq, lw, lh, vel);
        }
        else if (_conteudo.StartsWith("cena:") && CenasExtras.Obter(_conteudo[5..]) is { } cena)
        {
            AparenciaSistema.DefinirPapel(Caminhos.BackupPapelAnimado, FotoCena.Gerar(cena, w, h, Caminhos.Temas));
            criar = (lw, lh, _) => cena.Criar(lw, lh);
        }
        else
        {
            var tema = CatalogoTemas.Obter(_conteudo.StartsWith("anim:") ? _conteudo[5..] : "aurora");
            // Reserva: o papel de parede estático do mesmo tema (aparece quando a animação pausa).
            AparenciaSistema.DefinirPapel(Caminhos.BackupPapelAnimado, GeradorPapelParede.Gerar(tema, w, h, Caminhos.Temas));
            criar = (lw, lh, _) => CenasAnimadas.Criar(tema, lw, lh);
        }
        MotorAnimado.Instancia.Iniciar(criar, _ajustes);
    }
}
