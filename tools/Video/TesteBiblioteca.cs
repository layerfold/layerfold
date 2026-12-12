using Layerfold.App.Servicos;

namespace Layerfold.Video;

/// <summary>Consulta cada gênero da biblioteca online (só metadados, sem baixar imagens).</summary>
public static class TesteBiblioteca
{
    public static int Rodar()
    {
        foreach (var g in BibliotecaOnline.Generos)
        {
            try
            {
                var (itens, prox) = BibliotecaOnline.Buscar(g, null).GetAwaiter().GetResult();
                var ex = itens.FirstOrDefault();
                Console.WriteLine($"{g.Id,-12} {itens.Count,2} itens 4K/ok | mais: {(prox is null ? "não" : "sim")} | ex.: {ex?.Titulo[..Math.Min(40, ex.Titulo.Length)]} — {ex?.Autor[..Math.Min(30, ex.Autor.Length)]} · {ex?.Licenca} {(ex is { Largura: > 0 } ? ex.Largura + "x" + ex.Altura : "")}");
            }
            catch (Exception e) { Console.WriteLine($"{g.Id,-12} ERRO {e.GetType().Name}: {e.Message}"); }
        }
        return 0;
    }
}
