using CommunityToolkit.Mvvm.ComponentModel;
using Layerfold.App.Controles;
using Layerfold.App.Servicos;
using Layerfold.Core.Perfis;

namespace Layerfold.App.ViewModels;

public sealed partial class PerfilViewModel : ObservableObject
{
    public PerfilViewModel(Perfil perfil)
    {
        Perfil = perfil;
        _nome = perfil.Embutido ? Loc.T(perfil.Nome) : perfil.Nome;
    }

    public event Action<PerfilViewModel>? Renomeado;

    public Perfil Perfil { get; }
    public bool Embutido => Perfil.Embutido;
    public bool Editavel => !Perfil.Embutido;
    public string Descricao => Perfil.Embutido ? Loc.T(Perfil.Descricao) : Perfil.Descricao;
    public PreviewEstado Preview => PreviewEstado.De(Perfil.Estado);
    public int QuantidadeAtivos => Perfil.Estado.QuantidadeAtivos;
    public string Resumo => QuantidadeAtivos == 0 ? Loc.T("Perfis.Nenhum") : Loc.F("Perfis.Modulos", QuantidadeAtivos);

    [ObservableProperty]
    private string _nome;

    /// <summary>Este perfil é exatamente o que está aplicado no sistema.</summary>
    [ObservableProperty]
    private bool _aplicado;

    /// <summary>Este perfil é exatamente o que está na pré-visualização.</summary>
    [ObservableProperty]
    private bool _noRascunho;

    partial void OnNomeChanged(string value)
    {
        if (Perfil.Embutido || string.IsNullOrWhiteSpace(value)) return;
        Perfil.Nome = value.Trim();
        Renomeado?.Invoke(this);
    }
}
