using Layerfold.Core;

namespace Layerfold.Interop;

/// <summary>
/// Desfaz o que uma sessão anterior deixou aplicado no sistema (usado pelo Guard quando o app cai e
/// na abertura do app). Num encerramento limpo não há nada a desfazer e nada acontece.
/// </summary>
public static class Restos
{
    /// <summary>Existe enquanto algum módulo da barra está ativo.</summary>
    public static string MarcaBarra => Path.Combine(Caminhos.Raiz, "barra-ativa");

    public static List<string> Desfazer()
    {
        var feito = new List<string>();
        void Tentar(string nome, Func<bool> acao)
        {
            try { if (acao()) feito.Add(nome); }
            catch (Exception ex) { feito.Add($"{nome}: erro {ex.Message}"); }
        }
        Tentar("regiões de janelas", () => RegistroRegioes.Restaurar(Caminhos.Regioes) > 0);
        Tentar("regiões da barra", () => RegistroRegioes.Restaurar(Caminhos.RegioesBarra) > 0);
        Tentar("cursores", () => Cursores.Restaurar(Caminhos.BackupCursores));
        Tentar("papel de parede animado", () =>
        {
            bool havia = File.Exists(Caminhos.MarcaAnimado);
            if (!AparenciaSistema.RestaurarPapel(Caminhos.BackupPapelAnimado) && havia) AparenciaSistema.RepintarPapel();
            if (havia) File.Delete(Caminhos.MarcaAnimado);
            return havia;
        });
        Tentar("papel de parede", () =>
        {
            bool registro = ValoresRegistro.Restaurar(Caminhos.BackupPapel) is not null;
            bool telas = PapelPorTela.Restaurar(Caminhos.BackupPapelTelas);
            if (registro && !telas) AparenciaSistema.RepintarPapel();
            return registro || telas;
        });
        Tentar("ícones da área de trabalho", () => AparenciaSistema.RestaurarIcones(Caminhos.BackupIcones));
        Tentar("sons do sistema", () => AparenciaSistema.RestaurarSons(Caminhos.BackupSons));
        Tentar("itens da barra", () => ValoresRegistro.Restaurar(Caminhos.BackupItensBarra) is not null);
        Tentar("cores do sistema", () => ValoresRegistro.Restaurar(Caminhos.BackupCores) is not null);
        Tentar("alinhamento da barra (Windows 11)", () => Alinhamento11.Restaurar(Caminhos.BackupAlinhamento));
        Tentar("efeito e ícones da barra", () =>
        {
            if (!File.Exists(MarcaBarra)) return false;
            foreach (var b in BarraTarefas.Encontrar())
            {
                BarraTarefas.RestaurarEfeito(b.Janela);
                if (b.ListaTarefas != IntPtr.Zero)
                    BarraTarefas.MoverFilha(b.ListaTarefas, 0, BarraTarefas.PosicaoNoPai(b.ListaTarefas, b.PaiLista).Y);
            }
            File.Delete(MarcaBarra);
            return true;
        });
        return feito;
    }
}
