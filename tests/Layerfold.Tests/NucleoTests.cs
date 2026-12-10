using System.Text.Json;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Core.Perfis;

namespace Layerfold.Tests;

public class EstadoModulosTests
{
    private static EstadoModulos Estado(bool ativo, double raio) => new()
    {
        Modulos = { ["cantos"] = new EstadoModulo { Ativo = ativo, Valores = { ["raio"] = JsonSerializer.SerializeToElement(raio) } } },
    };

    [Fact]
    public void Valores_de_modulo_desligado_nao_contam_na_comparacao()
    {
        Assert.True(Estado(false, 4).Equivalente(Estado(false, 12)));
    }

    [Fact]
    public void Diferenca_de_valor_em_modulo_ligado_conta()
    {
        Assert.False(Estado(true, 4).Equivalente(Estado(true, 12)));
        Assert.True(Estado(true, 8).Equivalente(Estado(true, 8)));
    }

    [Fact]
    public void Modulo_ausente_equivale_a_desligado()
    {
        Assert.True(new EstadoModulos().Equivalente(Estado(false, 8)));
        Assert.False(new EstadoModulos().Equivalente(Estado(true, 8)));
    }
}

public class PerfisTests
{
    [Fact]
    public void Exportar_e_importar_preserva_estado_e_gera_novo_id()
    {
        var p = new Perfil { Nome = "Teste", Estado = new EstadoModulos { Modulos = { ["cursor"] = new EstadoModulo { Ativo = true } } } };
        var importado = RepositorioPerfis.Importar(RepositorioPerfis.Exportar(p));
        Assert.Equal("Teste", importado.Nome);
        Assert.NotEqual(p.Id, importado.Id);
        Assert.True(importado.Estado.Equivalente(p.Estado));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"nome\":\"x\",\"formato\":99}")]
    public void Importar_rejeita_arquivos_invalidos(string json)
    {
        Assert.Throws<FormatException>(() => RepositorioPerfis.Importar(json));
    }

    [Fact]
    public void Repositorio_grava_e_le_da_pasta()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "layerfold-teste-" + Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new RepositorioPerfis(pasta);
            repo.Salvar(new Perfil { Nome = "B" });
            repo.Salvar(new Perfil { Nome = "A" });
            File.WriteAllText(Path.Combine(pasta, "lixo.json"), "{ quebrado");
            Assert.Equal(["A", "B"], repo.CarregarDoUsuario().Select(p => p.Nome));
        }
        finally { Directory.Delete(pasta, true); }
    }
}

public class GerenciadorTests
{
    private sealed class ModuloFalso(string id, bool falha = false) : IModulo
    {
        public DescritorModulo Descritor { get; } = new(id, id, "", "", []);
        public bool SuportadoNesteSistema => true;
        public bool Ativo { get; private set; }
        public int Reversoes { get; private set; }
        public Task Ativar() { if (falha) throw new InvalidOperationException("falhou"); Ativo = true; return Task.CompletedTask; }
        public Task Desativar() { Ativo = false; return Task.CompletedTask; }
        public Task Configurar(IReadOnlyDictionary<string, JsonElement> v) => Task.CompletedTask;
        public Task Reverter() { Ativo = false; Reversoes++; return Task.CompletedTask; }
    }

    private static string Journal() => Path.Combine(Path.GetTempPath(), "layerfold-journal-" + Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public async Task Falha_em_um_modulo_nao_impede_os_outros_e_e_revertida()
    {
        var bom = new ModuloFalso("bom");
        var ruim = new ModuloFalso("ruim", falha: true);
        var g = new GerenciadorModulos([bom, ruim], Journal());
        var alvo = new EstadoModulos { Modulos = { ["bom"] = new() { Ativo = true }, ["ruim"] = new() { Ativo = true } } };

        var erros = await g.Aplicar(alvo);

        Assert.Single(erros);
        Assert.True(bom.Ativo);
        Assert.Equal(1, ruim.Reversoes);
        Assert.True(g.EstadoAplicado.Obter("bom").Ativo);
        Assert.False(g.EstadoAplicado.Obter("ruim").Ativo);
    }

    [Fact]
    public async Task Fechamento_anormal_e_detectado_na_proxima_abertura()
    {
        var caminho = Journal();
        var g1 = new GerenciadorModulos([new ModuloFalso("m")], caminho);
        await g1.Aplicar(new EstadoModulos { Modulos = { ["m"] = new() { Ativo = true } } });
        // simula queda: não chama Encerrar()

        var g2 = new GerenciadorModulos([new ModuloFalso("m")], caminho);
        Assert.True(g2.PrecisaRecuperar);
        await g2.Encerrar();

        var g3 = new GerenciadorModulos([new ModuloFalso("m")], caminho);
        Assert.False(g3.PrecisaRecuperar);
        Assert.True(g3.EstadoAplicado.Obter("m").Ativo); // lembra para reaplicar ao abrir
    }
}

public class MascaraCantoTests
{
    [Fact]
    public void Canto_externo_fica_fora_e_interno_fica_dentro()
    {
        var m = new Layerfold.Core.Geometria.MascaraCanto(8);
        Assert.Equal(0, m.Cobertura(0, 0));
        Assert.Equal(1, m.Cobertura(7, 7));
        Assert.Equal(8, m.ExcluidosNaLinha(0) is > 0 and <= 8 ? 8 : -1);
    }

    [Fact]
    public void Mascara_e_simetrica_na_diagonal_e_monotona_na_linha()
    {
        var m = new Layerfold.Core.Geometria.MascaraCanto(12);
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 12; x++)
        {
            Assert.Equal(m.Cobertura(x, y), m.Cobertura(y, x), 6);
            if (x > 0) Assert.True(m.Cobertura(x, y) >= m.Cobertura(x - 1, y));
        }
        // Quanto mais perto do topo, mais pixels ficam de fora.
        for (int y = 1; y < 12; y++) Assert.True(m.ExcluidosNaLinha(y) <= m.ExcluidosNaLinha(y - 1));
    }

    [Fact]
    public void Raio_zero_nao_quebra()
    {
        var m = new Layerfold.Core.Geometria.MascaraCanto(0);
        Assert.Equal(0, m.Raio);
    }
}

public class GeometriaBarraTests
{
    [Fact]
    public void Raio_e_reduzido_para_nao_cortar_o_icone()
    {
        // Caso real: barra de 30 px, botão Iniciar de 36 px com ícone de 16 px (começa em x=10), margem 8 → folga 2;
        // recuo de 2 px em cima → o ícone fica a 5 px da borda recortada.
        int r = Layerfold.Core.Geometria.GeometriaBarra.RaioSemCortarIcone(12, 2, 5);
        Assert.InRange(r, 1, 11);
        Assert.True(Layerfold.Core.Geometria.GeometriaBarra.Invasao(r, 5) <= 1);
        Assert.True(Layerfold.Core.Geometria.GeometriaBarra.Invasao(12, 5) > 1); // o raio original cortaria
    }

    [Fact]
    public void Com_folga_grande_mantem_o_raio()
    {
        Assert.Equal(12, Layerfold.Core.Geometria.GeometriaBarra.RaioSemCortarIcone(12, 30, 6));
        Assert.Equal(0, Layerfold.Core.Geometria.GeometriaBarra.Invasao(8, 9));
    }
}

public class IdiomasTests
{
    private static string Recursos()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Layerfold.sln"))) d = d.Parent;
        return Path.Combine(d!.FullName, "src", "Layerfold.App", "Recursos");
    }

    private static SortedSet<string> Chaves(string arquivo) =>
        new(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(Recursos(), arquivo)), "x:Key=\"([^\"]+)\"").Select(m => m.Groups[1].Value));

    [Fact]
    public void Ingles_tem_as_mesmas_chaves_do_portugues()
    {
        var pt = Chaves("Textos.pt-BR.xaml");
        var en = Chaves("Textos.en-US.xaml");
        Assert.Empty(pt.Except(en));
        Assert.Empty(en.Except(pt));
    }
}
