using Layerfold.Core.Geometria;
using Layerfold.Interop;

/// <summary>Compara a cor do fundo fora da janela com a cor dos pixels recortados no canto.</summary>
static class Sonda
{
    public static void Rodar(IntPtr h, string nome, Action<string> L)
    {
        var m = Janelas.MolduraVisivel(h); var j = Janelas.Retangulo(h);
        string Amostra() =>
            $"fora(-3,+30)={Tela.Pixel(m.Esquerda - 3, m.Topo + 30):X6} canto(+1,+1)={Tela.Pixel(m.Esquerda + 1, m.Topo + 1):X6} " +
            $"canto(+2,+6)={Tela.Pixel(m.Esquerda + 2, m.Topo + 6):X6} inf(+2,-3)={Tela.Pixel(m.Esquerda + 2, m.Base - 3):X6} borda-esq(0,+60)={Tela.Pixel(m.Esquerda, m.Topo + 60):X6} topo(+40,0)={Tela.Pixel(m.Esquerda + 40, m.Topo):X6}";
        Thread.Sleep(300);
        L($"{nome} sem região: {Amostra()}");
        Regioes.Aplicar(h, Regioes.Criar(m.Esquerda - j.Esquerda, m.Topo - j.Topo, m.Largura, m.Altura, new MascaraCanto(14), 0.5));
        Thread.Sleep(400);
        L($"{nome} com região: {Amostra()}");
        // Região cobrindo só a moldura visível, sem cantos: isola o efeito de cortar as bordas invisíveis.
        Regioes.Aplicar(h, Regioes.Criar(m.Esquerda - j.Esquerda, m.Topo - j.Topo, m.Largura, m.Altura, new MascaraCanto(0), 0.5));
        Thread.Sleep(400);
        L($"{nome} região retangular: {Amostra()}");
        Regioes.Remover(h);
    }
}
