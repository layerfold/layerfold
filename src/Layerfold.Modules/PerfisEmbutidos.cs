using System.Text.Json;
using Layerfold.Core.Estado;
using Layerfold.Core.Perfis;

namespace Layerfold.Modules;

/// <summary>Perfis que acompanham o app. Os nomes evitam marcas registradas.</summary>
public static class PerfisEmbutidos
{
    public static IReadOnlyList<Perfil> Criar() =>
    [
        Novo("embutido-moderno", "Perfil.Moderno", "Perfil.Moderno.Desc", destaque: true, e => e
            .Liga(IdsModulo.BarraFlutuante, ("margem", 8), ("raio", 12))
            .Liga(IdsModulo.BarraTransparente, ("efeito", "acrilico"), ("opacidade", 45))
            .Liga(IdsModulo.IconesCentralizados)),
        Novo("embutido-minimalista", "Perfil.Minimalista", "Perfil.Minimalista.Desc", destaque: true, e => e
            .Liga(IdsModulo.BarraTransparente, ("efeito", "transparente"), ("opacidade", 0))
            .Liga(IdsModulo.IconesCentralizados)),
        Novo("embutido-noturno", "Perfil.Noturno", "Perfil.Noturno.Desc", destaque: true, e => e
            .Liga(IdsModulo.BarraFlutuante, ("margem", 14), ("raio", 20))
            .Liga(IdsModulo.BarraTransparente, ("efeito", "desfoque"), ("opacidade", 30))
            .Liga(IdsModulo.IconesCentralizados)
            .Liga(IdsModulo.Cursor, ("tema", "neon"))),
        Novo("embutido-original", "Perfil.Original", "Perfil.Original.Desc", destaque: true, _ => { }),
    ];

    /// <summary>
    /// Temas completos: papel de parede, ícones, sons, cursor e cores do tema, mais o visual das janelas e da barra.
    /// Módulos que não se aplicam ao Windows em uso (ex.: cantos no 11) simplesmente ficam desligados.
    /// </summary>
    public static IReadOnlyList<Perfil> CriarTemas() => Temas.CatalogoTemas.Todos.Select(t =>
    {
        var p = Novo("tema-" + t.Id, t.ChaveNome, t.ChaveDesc, destaque: false, e => e
            .Liga(IdsModulo.Papel, ("tema", t.Id))
            .Liga(IdsModulo.IconesSistema, ("tema", t.Id))
            .Liga(IdsModulo.Sons, ("tema", t.Id))
            .Liga(IdsModulo.Cores, ("modoApps", t.Escuro ? "escuro" : "claro"), ("modoSistema", t.Escuro ? "escuro" : "claro"),
                ("destaque", "tema-" + t.Id), ("transparencia", true))
            .Liga(IdsModulo.Cursor, ("tema", t.Cursor))
            .Liga(IdsModulo.BarraFlutuante, ("margem", 10), ("raio", 14), ("estilo", "dividida"))
            .Liga(IdsModulo.BarraTransparente, ("efeito", "acrilico"), ("opacidade", t.Escuro ? 35 : 15))
            .Liga(IdsModulo.IconesCentralizados));
        p.Tema = t.Id;
        return p;
    }).ToList();

    private static Perfil Novo(string id, string nome, string desc, bool destaque, Action<EstadoModulos> montar)
    {
        var e = new EstadoModulos();
        foreach (var d in CatalogoModulos.Todos)
            e.Modulos[d.Id] = new EstadoModulo { Valores = d.Configuracoes.ToDictionary(c => c.Chave, c => c.ValorPadrao) };
        montar(e);
        // Nome e descrição guardam chaves de tradução; a interface resolve o texto.
        return new Perfil { Id = id, Nome = nome, Descricao = desc, Destaque = destaque, Estado = e, Embutido = true };
    }

    private static EstadoModulos Liga(this EstadoModulos e, string id, params (string Chave, object Valor)[] valores)
    {
        var m = e.Modulos[id];
        m.Ativo = true;
        foreach (var (k, v) in valores) m.Valores[k] = JsonSerializer.SerializeToElement(v);
        return e;
    }
}
