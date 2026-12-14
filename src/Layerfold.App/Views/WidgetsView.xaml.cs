using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Layerfold.App.ViewModels;

namespace Layerfold.App.Views;

public partial class WidgetsView : UserControl
{
    public WidgetsView()
    {
        InitializeComponent();
        // Prévias ao vivo só enquanto a página está na tela.
        Loaded += (_, _) => (DataContext as PrincipalViewModel)?.Widgets.PaginaVisivel(true);
        Unloaded += (_, _) => (DataContext as PrincipalViewModel)?.Widgets.PaginaVisivel(false);
    }

    private void Cidade_Confirmar(object sender, KeyboardFocusChangedEventArgs e) =>
        (DataContext as PrincipalViewModel)?.Widgets.ConfirmarCidadeCommand.Execute(null);

    private void Cidade_Tecla(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) (DataContext as PrincipalViewModel)?.Widgets.ConfirmarCidadeCommand.Execute(null);
    }
}
