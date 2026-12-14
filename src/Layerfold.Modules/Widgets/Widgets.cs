using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Layerfold.Modules.Widgets.VisualWidget;

namespace Layerfold.Modules.Widgets;

/// <summary>Mídia tocando agora (fornecida pelo app, que conversa com o Windows).</summary>
public sealed record InfoMidia(string Titulo, string Artista, bool Tocando, byte[]? Capa, string Origem);

public enum ComandoMidia { Anterior, TocarPausar, Proxima }

/// <summary>Quem lê a mídia do sistema (o app define na abertura; null = widget mostra "nada tocando").</summary>
public interface IFonteMidia
{
    Task<InfoMidia?> Ler();
    Task Comando(ComandoMidia c);
}

public static class FonteMidia
{
    public static IFonteMidia? Atual { get; set; }
}

/// <summary>O que os widgets recebem a cada atualização.</summary>
public sealed class ContextoWidget
{
    public DateTime Agora { get; init; } = DateTime.Now;
    public Leitura? Sistema { get; init; }
    public Clima? Clima { get; init; }
    public string? EstadoClima { get; init; }
    public InfoMidia? Midia { get; init; }
}

/// <summary>Base dos widgets: o cartão com fundo, borda e cantos arredondados.</summary>
public abstract class Widget : Border
{
    protected Widget(OpcoesWidgets o, double largura)
    {
        Opcoes = o;
        Width = largura;
        CornerRadius = new CornerRadius(18);
        Background = Fundo(o);
        BorderBrush = Borda(o);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(18, 14, 18, 16);
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        LayoutTransform = new ScaleTransform(o.Escala, o.Escala);
    }

    public OpcoesWidgets Opcoes { get; }
    public abstract string Id { get; }

    /// <summary>Chamado a cada segundo; cada widget decide se precisa redesenhar.</summary>
    public abstract void Atualizar(ContextoWidget c);

    /// <summary>Chamado quando a pessoa usa um controle do widget (ex.: mídia) e o motor deve reler logo.</summary>
    public Action? PedirAtualizacao { get; set; }

    /// <summary>Todos os widgets, na ordem da página.</summary>
    public static readonly string[] Ids = ["relogio", "calendario", "clima", "desempenho", "midia", "notas"];

    public static Widget Criar(string id, OpcoesWidgets o) => id switch
    {
        "relogio" => new WidgetRelogio(o),
        "calendario" => new WidgetCalendario(o),
        "clima" => new WidgetClima(o),
        "desempenho" => new WidgetDesempenho(o),
        "midia" => new WidgetMidia(o),
        _ => new WidgetNotas(o),
    };
}

// ===================================================================== relógio

public sealed class WidgetRelogio : Widget
{
    private readonly TextBlock _hora, _seg, _data;
    private string _ultimo = "";

    public WidgetRelogio(OpcoesWidgets o) : base(o, 300)
    {
        var linha = new StackPanel { Orientation = Orientation.Horizontal };
        _hora = Txt("", 64, Texto(o), FontWeights.Light, FonteLeve);
        _seg = Txt("", 22, Destaque(o), FontWeights.SemiBold);
        _seg.Margin = new Thickness(6, 0, 0, 14); _seg.VerticalAlignment = VerticalAlignment.Bottom;
        linha.Children.Add(_hora); linha.Children.Add(_seg);
        _data = Txt("", 15, Suave(o));
        _data.Margin = new Thickness(2, -4, 0, 0);
        Child = new StackPanel { Children = { linha, _data } };
    }

    public override string Id => "relogio";

    public override void Atualizar(ContextoWidget c)
    {
        var cult = TextosWidget.Cultura;
        var hora = Opcoes.H24 ? c.Agora.ToString("HH:mm", cult) : c.Agora.ToString("h:mm", cult);
        var seg = Opcoes.Segundos ? c.Agora.ToString("ss", cult) : (Opcoes.H24 ? "" : c.Agora.ToString("tt", cult));
        var chave = hora + seg;
        if (chave == _ultimo) return; // sem segundos: redesenha uma vez por minuto
        _ultimo = chave;
        _hora.Text = hora; _seg.Text = seg;
        var data = c.Agora.ToString(TextosWidget.Ingles ? "dddd, MMMM d" : "dddd, d 'de' MMMM", cult);
        _data.Text = char.ToUpper(data[0], cult) + data[1..];
    }
}

// ===================================================================== calendário

public sealed class WidgetCalendario : Widget
{
    private readonly TextBlock _mes;
    private readonly UniformGrid _dias;
    private DateTime _dia;

    public WidgetCalendario(OpcoesWidgets o) : base(o, 300)
    {
        _mes = Txt("", 16, Texto(o), FontWeights.SemiBold);
        _mes.Margin = new Thickness(2, 0, 0, 10);
        _dias = new UniformGrid { Columns = 7 };
        Child = new StackPanel { Children = { _mes, _dias } };
    }

    public override string Id => "calendario";

    public override void Atualizar(ContextoWidget c)
    {
        if (c.Agora.Date == _dia) return; // muda só à meia-noite
        _dia = c.Agora.Date;
        var cult = TextosWidget.Cultura;
        var mes = c.Agora.ToString("MMMM yyyy", cult);
        _mes.Text = char.ToUpper(mes[0], cult) + mes[1..];
        _dias.Children.Clear();
        var primeiroDiaSemana = cult.DateTimeFormat.FirstDayOfWeek;
        for (int i = 0; i < 7; i++)
        {
            var nome = cult.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)primeiroDiaSemana + i) % 7));
            var t = Txt(nome[..1].ToUpper(cult), 11.5, Suave(Opcoes), FontWeights.SemiBold);
            t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 4);
            _dias.Children.Add(t);
        }
        var inicio = new DateTime(c.Agora.Year, c.Agora.Month, 1);
        int vazio = ((int)inicio.DayOfWeek - (int)primeiroDiaSemana + 7) % 7;
        for (int i = 0; i < vazio; i++) _dias.Children.Add(new Border());
        for (int d = 1; d <= DateTime.DaysInMonth(c.Agora.Year, c.Agora.Month); d++)
        {
            bool hoje = d == c.Agora.Day;
            var num = Txt(d.ToString(cult), 12.5, hoje ? (Opcoes.Estilo == "destaque" ? Congelar(new SolidColorBrush(Opcoes.Cor)) : Brushes.White) : Texto(Opcoes),
                hoje ? FontWeights.Bold : FontWeights.Normal);
            num.HorizontalAlignment = HorizontalAlignment.Center; num.VerticalAlignment = VerticalAlignment.Center;
            _dias.Children.Add(new Border
            {
                Width = 28, Height = 26, CornerRadius = new CornerRadius(13), Child = num,
                Background = hoje ? Destaque(Opcoes) : null,
            });
        }
    }
}

// ===================================================================== clima

public sealed class WidgetClima : Widget
{
    private readonly StackPanel _raiz = new();
    private Clima? _desenhado;
    private string? _estado;

    // Altura fixa: carregando ou com a previsão, o cartão tem o mesmo tamanho (não invade o widget de baixo).
    public WidgetClima(OpcoesWidgets o) : base(o, 300) { Child = _raiz; Height = 196; }

    public override string Id => "clima";

    public override void Atualizar(ContextoWidget c)
    {
        if (ReferenceEquals(c.Clima, _desenhado) && c.EstadoClima == _estado && _raiz.Children.Count > 0) return;
        _desenhado = c.Clima; _estado = c.EstadoClima;
        _raiz.Children.Clear();
        var o = Opcoes;
        if (c.Clima is not { } cl)
        {
            _raiz.Children.Add(Txt("☁", 34, Suave(o)));
            var aviso = Txt(c.EstadoClima ?? TextosWidget.T(o.Cidade.Length == 0 ? "clima.semcidade" : "clima.carregando"), 13.5, Suave(o));
            aviso.TextWrapping = TextWrapping.Wrap;
            _raiz.Children.Add(aviso);
            return;
        }
        var cult = TextosWidget.Cultura;
        var topo = new DockPanel();
        var icone = IconeTempo(cl.Codigo, cl.Dia, 58, o);
        icone.Margin = new Thickness(0, 2, 12, 0);
        DockPanel.SetDock(icone, Dock.Left);
        topo.Children.Add(icone);
        var temp = Txt($"{cl.Temperatura:0}°", 44, Texto(o), FontWeights.Light, FonteLeve);
        temp.Margin = new Thickness(0, -6, 0, 0);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(Txt(TextosWidget.Tempo(cl.Codigo), 14, Texto(o), FontWeights.SemiBold));
        info.Children.Add(Txt(cl.Lugar, 12, Suave(o)));
        info.Children.Add(Txt($"↑ {cl.Max:0}°   ↓ {cl.Min:0}°", 12, Suave(o)));
        var meio = new StackPanel { Orientation = Orientation.Horizontal };
        meio.Children.Add(temp);
        info.Margin = new Thickness(10, 0, 0, 0);
        meio.Children.Add(info);
        topo.Children.Add(meio);
        _raiz.Children.Add(topo);

        // Próximos dias
        var dias = new UniformGrid { Columns = cl.Proximos.Count, Margin = new Thickness(0, 12, 0, 0) };
        foreach (var d in cl.Proximos)
        {
            var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var nome = Txt(d.Data.ToString("ddd", cult).TrimEnd('.'), 12, Suave(o), FontWeights.SemiBold);
            nome.HorizontalAlignment = HorizontalAlignment.Center;
            var ic = IconeTempo(d.Codigo, true, 26, o);
            ic.Margin = new Thickness(0, 4, 0, 4); ic.HorizontalAlignment = HorizontalAlignment.Center;
            var mm = Txt($"{d.Max:0}° {d.Min:0}°", 12, Texto(o));
            mm.HorizontalAlignment = HorizontalAlignment.Center;
            col.Children.Add(nome); col.Children.Add(ic); col.Children.Add(mm);
            dias.Children.Add(col);
        }
        _raiz.Children.Add(new Border { Height = 1, Background = Trilha(o), Margin = new Thickness(0, 12, 0, 0) });
        _raiz.Children.Add(dias);
        var fonte = Txt("Open-Meteo.com", 9.5, Suave(o));
        fonte.Opacity = .6; fonte.HorizontalAlignment = HorizontalAlignment.Right; fonte.Margin = new Thickness(0, 6, 0, -6);
        _raiz.Children.Add(fonte);
    }
}

// ===================================================================== desempenho

public sealed class WidgetDesempenho : Widget
{
    private readonly (TextBlock Valor, Rectangle Cheio, Grid Barra)[] _linhas = new (TextBlock, Rectangle, Grid)[3];
    private readonly TextBlock _rede;
    private readonly Polyline _grafico;
    private readonly Queue<double> _historico = new();
    private Leitura? _ultima;

    public WidgetDesempenho(OpcoesWidgets o) : base(o, 300)
    {
        var raiz = new StackPanel();
        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        _grafico = new Polyline { Stroke = Destaque(o), StrokeThickness = 1.6, Width = 90, Height = 24, Stretch = Stretch.None, StrokeLineJoin = PenLineJoin.Round };
        DockPanel.SetDock(_grafico, Dock.Right);
        cab.Children.Add(_grafico);
        cab.Children.Add(Txt(TextosWidget.T("desempenho"), 15, Texto(o), FontWeights.SemiBold));
        raiz.Children.Add(cab);
        string[] nomes = ["cpu", "ram", "disco"];
        for (int i = 0; i < 3; i++)
        {
            var linha = new DockPanel { Margin = new Thickness(0, 6, 0, 3) };
            var valor = Txt("–", 12.5, Texto(o), FontWeights.SemiBold);
            DockPanel.SetDock(valor, Dock.Right);
            linha.Children.Add(valor);
            linha.Children.Add(Txt(TextosWidget.T(nomes[i]), 12.5, Suave(o)));
            var (barra, cheio) = VisualWidget.Barra(o, i == 0 ? Destaque(o) : Texto(o));
            if (i > 0) cheio.Opacity = .75;
            raiz.Children.Add(linha);
            raiz.Children.Add(barra);
            _linhas[i] = (valor, cheio, barra);
        }
        _rede = Txt("", 12.5, Suave(o));
        _rede.Margin = new Thickness(0, 10, 0, 0);
        raiz.Children.Add(_rede);
        Child = raiz;
    }

    public override string Id => "desempenho";

    public override void Atualizar(ContextoWidget c)
    {
        if (c.Sistema is not { } l || ReferenceEquals(l, _ultima)) return;
        _ultima = l;
        var cult = TextosWidget.Cultura;
        double largura = Math.Max(0, Width - Padding.Left - Padding.Right - 2);
        Definir(0, l.Cpu, $"{l.Cpu:0}%");
        Definir(1, l.Ram, $"{l.RamUsadaGb.ToString("0.0", cult)} / {l.RamTotalGb.ToString("0", cult)} GB");
        Definir(2, l.Disco, $"{l.Unidade} {l.DiscoLivreGb.ToString("0", cult)} GB {(TextosWidget.Ingles ? "free" : "livres")}");
        _rede.Text = $"{TextosWidget.T("rede")}  ↓ {LeituraSistema.Velocidade(l.DescidaKbs)}   ↑ {LeituraSistema.Velocidade(l.SubidaKbs)}";

        _historico.Enqueue(l.Cpu);
        while (_historico.Count > 30) _historico.Dequeue();
        var pts = new PointCollection();
        int i = 0, n = _historico.Count;
        foreach (var v in _historico) pts.Add(new Point(90 - (n - 1 - i++) * 3, 22 - v / 100 * 20));
        pts.Freeze();
        _grafico.Points = pts;

        void Definir(int k, double pct, string texto)
        {
            _linhas[k].Valor.Text = texto;
            _linhas[k].Cheio.Width = largura * Math.Clamp(pct, 0, 100) / 100;
        }
    }
}

// ===================================================================== mídia

public sealed class WidgetMidia : Widget
{
    private readonly Border _capa;
    private readonly TextBlock _titulo, _artista, _glifoCapa;
    private readonly Button _tocar;
    private string _chave = "?";

    public WidgetMidia(OpcoesWidgets o) : base(o, 300)
    {
        var g = new DockPanel();
        _glifoCapa = Txt("", 28, Suave(o), fonte: Glifos);
        _glifoCapa.HorizontalAlignment = HorizontalAlignment.Center; _glifoCapa.VerticalAlignment = VerticalAlignment.Center;
        _capa = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(12), Background = Trilha(o), Child = _glifoCapa, Margin = new Thickness(0, 0, 14, 0) };
        DockPanel.SetDock(_capa, Dock.Left);
        g.Children.Add(_capa);
        var dir = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _titulo = Txt("", 15, Texto(o), FontWeights.SemiBold);
        _artista = Txt("", 12.5, Suave(o));
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-6, 6, 0, 0) };
        botoes.Children.Add(Botao("", ComandoMidia.Anterior));
        _tocar = Botao("", ComandoMidia.TocarPausar, 36);
        botoes.Children.Add(_tocar);
        botoes.Children.Add(Botao("", ComandoMidia.Proxima));
        dir.Children.Add(_titulo); dir.Children.Add(_artista); dir.Children.Add(botoes);
        g.Children.Add(dir);
        Child = g;
    }

    public override string Id => "midia";

    private Button Botao(string glifo, ComandoMidia cmd, double tam = 32)
    {
        var b = new Button { Width = tam, Height = tam, Cursor = Cursors.Hand, Focusable = false, Template = ModeloBotao(), Content = Txt(glifo, tam * .42, Texto(Opcoes), fonte: Glifos) };
        b.Click += async (_, _) =>
        {
            if (FonteMidia.Atual is { } f)
            {
                try { await f.Comando(cmd); } catch (Exception ex) when (ex is not OutOfMemoryException) { }
                PedirAtualizacao?.Invoke();
            }
        };
        return b;
    }

    private ControlTemplate ModeloBotao()
    {
        var t = new ControlTemplate(typeof(Button));
        var fundo = new FrameworkElementFactory(typeof(Border), "f");
        fundo.SetValue(Border.CornerRadiusProperty, new CornerRadius(99));
        fundo.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        fundo.AppendChild(cp);
        t.VisualTree = fundo;
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, Trilha(Opcoes), "f"));
        t.Triggers.Add(hover);
        return t;
    }

    public override void Atualizar(ContextoWidget c)
    {
        var m = c.Midia;
        var chave = m is null ? "" : $"{m.Titulo}|{m.Artista}|{m.Tocando}|{m.Capa?.Length}";
        if (chave == _chave) return;
        _chave = chave;
        _titulo.Text = m?.Titulo is { Length: > 0 } t ? t : TextosWidget.T("midia.nada");
        _artista.Text = m is null ? TextosWidget.T("midia.dica") : m.Artista.Length > 0 ? m.Artista : m.Origem;
        ((TextBlock)_tocar.Content).Text = m?.Tocando == true ? "" : "";
        if (m?.Capa is { Length: > 0 } capa)
        {
            try
            {
                var img = new BitmapImage();
                img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = 152; img.StreamSource = new MemoryStream(capa); img.EndInit(); img.Freeze();
                _capa.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
                _glifoCapa.Visibility = Visibility.Collapsed;
                return;
            }
            catch (Exception ex) when (ex is NotSupportedException or IOException or ArgumentException) { }
        }
        _capa.Background = Trilha(Opcoes);
        _glifoCapa.Visibility = Visibility.Visible;
    }
}

// ===================================================================== notas

public sealed class WidgetNotas : Widget
{
    private readonly TextBox _texto;
    private readonly DispatcherTimer _salvar;

    public WidgetNotas(OpcoesWidgets o) : base(o, 300)
    {
        var raiz = new DockPanel();
        var cab = Txt(TextosWidget.T("notas"), 15, Texto(o), FontWeights.SemiBold);
        cab.Margin = new Thickness(2, 0, 0, 6);
        DockPanel.SetDock(cab, Dock.Top);
        raiz.Children.Add(cab);
        _texto = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 150, MaxHeight = 320, Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), Foreground = Texto(o), CaretBrush = Destaque(o), FontFamily = Fonte, FontSize = 14,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0),
            SelectionBrush = Destaque(o),
        };
        try { _texto.Text = File.Exists(Core.Caminhos.NotasWidget) ? File.ReadAllText(Core.Caminhos.NotasWidget) : ""; }
        catch (IOException) { }
        var dica = Txt(TextosWidget.T("notas.dica"), 14, Suave(o));
        dica.IsHitTestVisible = false; dica.Opacity = .7;
        var area = new Grid();
        area.Children.Add(dica); area.Children.Add(_texto);
        dica.Visibility = _texto.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        raiz.Children.Add(area);
        Child = raiz;
        // Grava 0,8 s depois da última tecla.
        _salvar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _salvar.Tick += (_, _) => { _salvar.Stop(); Salvar(); };
        _texto.TextChanged += (_, _) =>
        {
            dica.Visibility = _texto.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _salvar.Stop(); _salvar.Start();
        };
        _texto.LostKeyboardFocus += (_, _) => { if (_salvar.IsEnabled) { _salvar.Stop(); Salvar(); } };
    }

    public override string Id => "notas";
    public override void Atualizar(ContextoWidget c) { }

    /// <summary>Só a cópia da página (prévia) não grava, para não brigar com o widget de verdade.</summary>
    public bool SomenteLeitura { get => _texto.IsReadOnly; set => _texto.IsReadOnly = value; }

    private void Salvar()
    {
        if (SomenteLeitura) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Core.Caminhos.NotasWidget)!);
            File.WriteAllText(Core.Caminhos.NotasWidget, _texto.Text);
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
