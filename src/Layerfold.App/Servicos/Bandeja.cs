using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Layerfold.App.Controles;
using Layerfold.App.ViewModels;
using Forms = System.Windows.Forms;

namespace Layerfold.App.Servicos;

/// <summary>Ícone na bandeja do sistema com menu próprio (estilizado em WPF).</summary>
public sealed class Bandeja : IDisposable
{
    private readonly Forms.NotifyIcon _icone;
    private readonly PrincipalViewModel _vm;
    private readonly Action _mostrar;
    private readonly Func<Task> _sair;
    private Window? _ancora;
    private Views.PainelRapido? _rapido;

    /// <summary>Clique no ícone: painel rápido com animação e ajustes do papel de parede.</summary>
    public void AbrirPainelRapido()
    {
        _rapido ??= new Views.PainelRapido(_vm, _mostrar);
        if (_rapido.IsVisible) { _rapido.Hide(); return; }
        _rapido.Mostrar();
    }
    private System.Drawing.Icon? _iconeAtual;

    public Bandeja(PrincipalViewModel vm, Action mostrar, Func<Task> sair)
    {
        _vm = vm;
        _mostrar = mostrar;
        _sair = sair;
        _icone = new Forms.NotifyIcon { Text = "Layerfold", Visible = true };
        AtualizarIcone();
        ServicoTema.Mudou += AtualizarIcone;
        _icone.BalloonTipClicked += (_, _) => { var a = _aoClicarAviso; _aoClicarAviso = null; a?.Invoke(); };
        _icone.BalloonTipClosed += (_, _) => _aoClicarAviso = null;
        _icone.MouseDoubleClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) { _rapido?.Hide(); _mostrar(); } };
        _icone.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) AbrirPainelRapido();
            else if (e.Button == Forms.MouseButtons.Right) AbrirMenu();
        };
    }

    private Action? _aoClicarAviso;

    /// <summary>Balão da bandeja; <paramref name="aoClicar"/> roda se a pessoa clicar nele.</summary>
    public void Avisar(string texto, Action? aoClicar = null)
    {
        _aoClicarAviso = aoClicar;
        _icone.ShowBalloonTip(6000, "Layerfold", texto, Forms.ToolTipIcon.None);
    }

    private void AtualizarIcone()
    {
        int tam = Forms.SystemInformation.SmallIconSize.Width * 2; // nítido em DPI alto
        var bmp = Logo.Renderizar(tam);
        using var ms = new MemoryStream();
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        enc.Save(ms);
        ms.Position = 0;
        using var bitmap = new System.Drawing.Bitmap(ms);
        var novo = System.Drawing.Icon.FromHandle(bitmap.GetHicon());
        _icone.Icon = novo;
        _iconeAtual?.Dispose();
        _iconeAtual = novo;
    }

    private void AbrirMenu()
    {
        // Janela invisível como âncora: sem ela o menu não fecha ao clicar fora.
        _ancora ??= new Window
        {
            WindowStyle = WindowStyle.None, ShowInTaskbar = false, Width = 0, Height = 0,
            Left = -10000, Top = -10000, AllowsTransparency = true, Background = null, Topmost = true,
        };
        _ancora.Show();
        _ancora.Activate();

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        menu.Items.Add(Item(Loc.T("Acao.Abrir"), "", () => _mostrar()));
        menu.Items.Add(Item(Loc.T("Rapido.Titulo"), "\uE790", AbrirPainelRapido));
        var perfis = Item(Loc.T("Bandeja.Perfis"), "", null);
        foreach (var p in _vm.Perfis.Where(x => x.Perfil.Tema is null))
        {
            var pp = p;
            var mi = Item(p.Nome, p.Aplicado ? "" : "", async () => await _vm.AplicarPerfil(pp));
            perfis.Items.Add(mi);
        }
        menu.Items.Add(perfis);
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(Loc.T("Acao.ReverterTudo"), "", async () => await _vm.ReverterTudo()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(Loc.T("Acao.Sair"), "", async () => await _sair()));
        menu.Closed += (_, _) => _ancora?.Hide();
        menu.PlacementTarget = _ancora;
        menu.IsOpen = true;
    }

    private static MenuItem Item(string texto, string glifo, Action? acao)
    {
        var mi = new MenuItem { Header = texto };
        Ui.SetIcone(mi, glifo);
        if (acao is not null) mi.Click += (_, _) => acao();
        return mi;
    }

    public void Dispose()
    {
        ServicoTema.Mudou -= AtualizarIcone;
        _icone.Visible = false;
        _icone.Dispose();
        _iconeAtual?.Dispose();
        _ancora?.Close();
        _rapido?.Close();
    }
}
