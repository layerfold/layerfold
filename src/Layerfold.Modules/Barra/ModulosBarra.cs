using System.Text.Json;
using Layerfold.Core;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Interop;

namespace Layerfold.Modules.Barra;

/// <summary>Base dos módulos da barra: guardam a configuração e repassam ao <see cref="ServicoBarra"/>.</summary>
public abstract class ModuloBarraBase(DescritorModulo descritor, bool suportado) : IModulo
{
    protected EstadoModulo Valores { get; private set; } = new();
    public DescritorModulo Descritor { get; } = descritor;
    public bool SuportadoNesteSistema { get; } = suportado;
    public bool Ativo { get; private set; }

    protected string Telas => Valores.Texto("telas", "todas");
    protected abstract Task Enviar(bool ligado);

    public Task Configurar(IReadOnlyDictionary<string, JsonElement> valores)
    {
        Valores = new EstadoModulo { Valores = valores.ToDictionary(k => k.Key, k => k.Value.Clone()) };
        return Ativo ? Enviar(true) : Task.CompletedTask;
    }

    public async Task Ativar() { if (!SuportadoNesteSistema) return; await Enviar(true); Ativo = true; }
    public Task Desativar() => Reverter();
    public async Task Reverter() { Ativo = false; await Enviar(false); }
}

public sealed class ModuloBarraFlutuante(bool suportado) : ModuloBarraBase(CatalogoModulos.BarraFlutuante, suportado)
{
    protected override Task Enviar(bool ligado) => ServicoBarra.Instancia.DefinirFlutuante(ligado
        ? new ConfigFlutuante((int)Valores.Numero("margem", 8), (int)Valores.Numero("raio", 12),
            // A barra do Windows 11 não tem as peças do modo dividido (Iniciar, lista de tarefas, relógio).
            SistemaOperacional.EhWindows11 ? "inteira" : Valores.Texto("estilo", "inteira"), "principal")
        : null);
}

public sealed class ModuloBarraTransparente(bool suportado) : ModuloBarraBase(CatalogoModulos.BarraTransparente, suportado)
{
    protected override Task Enviar(bool ligado) => ServicoBarra.Instancia.DefinirTransparencia(ligado
        ? new ConfigTransparencia(Valores.Texto("efeito", "acrilico"), (int)Valores.Numero("opacidade", 40), Valores.Logico("opacaMaximizada", true), Telas)
        : null);
}

public sealed class ModuloIconesCentralizados(bool suportado) : ModuloBarraBase(CatalogoModulos.IconesCentralizados, suportado)
{
    protected override Task Enviar(bool ligado)
    {
        // Windows 11: ajuste nativo (o mesmo do app Configurações), com o valor original guardado.
        if (SistemaOperacional.EhWindows11)
            return Task.Run(() =>
            {
                if (ligado) Alinhamento11.Definir(true, Caminhos.BackupAlinhamento);
                else Alinhamento11.Restaurar(Caminhos.BackupAlinhamento);
            });
        return ServicoBarra.Instancia.DefinirCentro(ligado ? new ConfigCentro(Valores.Logico("animar", true), Telas) : null);
    }
}
