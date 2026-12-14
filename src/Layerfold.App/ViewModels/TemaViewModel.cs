using System.Windows.Media;
using Layerfold.App.Servicos;
using Layerfold.Modules.Temas;

namespace Layerfold.App.ViewModels;

/// <summary>Cartão de um tema completo: miniatura do papel de parede, ícones e o perfil por trás.</summary>
public sealed class TemaViewModel
{

    public TemaViewModel(PerfilViewModel perfil, Tema tema)
    {
        Perfil = perfil;
        Tema = tema;
    }

    public PerfilViewModel Perfil { get; }
    public Tema Tema { get; }
    public string Nome => Loc.T(Tema.ChaveNome);
    public string Descricao => Loc.T(Tema.ChaveDesc);
    public string Estilo => Loc.T(Tema.Escuro ? "Temas.Escuro" : "Temas.Claro");

    public ImageSource Miniatura
    {
        get
        {
            return MiniaturaTema.Obter(Tema);
        }
    }

    /// <summary>Os cinco ícones da área de trabalho do tema, para mostrar no cartão.</summary>
    public IReadOnlyList<ImageSource> Icones => MiniaturaTema.IconesDoTema(Tema);

    public Brush Destaque
    {
        get
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(Tema.Destaque >> 16), (byte)(Tema.Destaque >> 8), (byte)Tema.Destaque));
            b.Freeze();
            return b;
        }
    }
}
