using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Controles;
using Layerfold.App.Servicos;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Core.Perfis;
using Layerfold.Interop;
using Layerfold.Modules;
using Layerfold.Modules.Cursor;
using Microsoft.Win32;

namespace Layerfold.App.ViewModels;

public enum Pagina { Inicio, Temas, Papeis, Widgets, Modulos, Perfis, Apps, Configuracoes, Sobre }

public enum TipoAviso { Sucesso, Info, Erro }

/// <summary>
/// Estado central da interface. Regra de ouro: os módulos guardam um RASCUNHO que só vai para o
/// sistema quando o usuário clica em "Aplicar" (ou aplica um perfil).
/// </summary>
public sealed partial class PrincipalViewModel : ObservableObject
{
    private readonly GerenciadorModulos _gerenciador;
    private readonly RepositorioPerfis _repositorio;
    private readonly DispatcherTimer _timerAviso = new() { Interval = TimeSpan.FromSeconds(2.6) };
    private bool _carregando;

    public PrincipalViewModel(GerenciadorModulos gerenciador, RepositorioPerfis repositorio, ConfiguracoesViewModel config)
    {
        _gerenciador = gerenciador;
        _repositorio = repositorio;
        Configuracoes = config;

        Modulos = new ObservableCollection<ModuloViewModel>(gerenciador.Modulos.Select(m => new ModuloViewModel(m)));
        foreach (var m in Modulos) m.Alterado += Recalcular;
        ModulosFiltrados = CollectionViewSource.GetDefaultView(Modulos);
        ModulosFiltrados.Filter = o => o is ModuloViewModel m && m.Corresponde(Busca);

        CarregarPerfis();
        CarregarRascunho(gerenciador.EstadoAplicado);

        _timerAviso.Tick += (_, _) => { _timerAviso.Stop(); AvisoVisivel = false; };
    }

    public ConfiguracoesViewModel Configuracoes { get; }
    public SobreViewModel Sobre { get; } = new();
    private AppsViewModel? _apps;
    /// <summary>Criada na primeira visita (lê os programas instalados).</summary>
    public AppsViewModel Apps => _apps ??= new();

    public ObservableCollection<ModuloViewModel> Modulos { get; }
    public ICollectionView ModulosFiltrados { get; }
    public ObservableCollection<PerfilViewModel> Perfis { get; } = new();
    public IEnumerable<PerfilViewModel> PerfisDestaque => Perfis.Where(p => p.Perfil.Destaque);
    /// <summary>Perfis comuns (a página Perfis); os temas completos ficam na página Temas.</summary>
    public System.ComponentModel.ICollectionView PerfisComuns => _perfisComuns ??= new System.Windows.Data.ListCollectionView(Perfis) { Filter = o => o is PerfilViewModel p && p.Perfil.Tema is null };
    private System.ComponentModel.ICollectionView? _perfisComuns;
    public IReadOnlyList<TemaViewModel> Temas => PrepararTemas()
        ? _temas ??= Perfis.Where(p => p.Perfil.Tema is not null).Select(p => new TemaViewModel(p, Layerfold.Modules.Temas.CatalogoTemas.Obter(p.Perfil.Tema!))).ToList()
        : [];
    private IReadOnlyList<TemaViewModel>? _temas;
    private static bool PrepararTemas() { _ = Layerfold.Modules.Temas.PreparoTemas.Preparar(); return true; }

    // ---------------- Navegação ----------------

    [ObservableProperty]
    private Pagina _paginaAtual = Pagina.Inicio;

    [RelayCommand]
    private void IrPara(Pagina p) => PaginaAtual = p;

    // ---------------- Busca ----------------

    [ObservableProperty]
    private string _busca = "";

    [ObservableProperty]
    private bool _nenhumResultado;

    partial void OnBuscaChanged(string value)
    {
        ModulosFiltrados.Refresh();
        NenhumResultado = !Modulos.Any(m => m.Corresponde(value));
    }

    // ---------------- Rascunho x sistema ----------------

    [ObservableProperty]
    private PreviewEstado _preview = PreviewEstado.Original;

    [ObservableProperty]
    private bool _temAlteracoes;

    [ObservableProperty]
    private int _quantidadeAlteracoes;

    [ObservableProperty]
    private string _statusTexto = "";

    [ObservableProperty]
    private bool _sistemaOriginal = true;

    [ObservableProperty]
    private bool _ocupado;

    public string SistemaTexto
    {
        get
        {
            var nome = SistemaOperacional.EhWindows11 ? "Windows 11" : "Windows 10";
            var v = string.IsNullOrEmpty(SistemaOperacional.VersaoExibicao) ? "" : $" {SistemaOperacional.VersaoExibicao}";
            return $"{nome}{v} · build {SistemaOperacional.Build}.{SistemaOperacional.Revisao}";
        }
    }

    public bool SistemaCompativel => !SistemaOperacional.EhWindows11;

    public EstadoModulos Rascunho()
    {
        var e = new EstadoModulos();
        foreach (var m in Modulos) e.Modulos[m.Id] = m.Exportar();
        return e;
    }

    /// <summary>Coloca um estado na pré-visualização sem aplicar.</summary>
    public void Experimentar(EstadoModulos estado) => CarregarRascunho(estado);

    /// <summary>Depois de trocar o idioma: refaz os textos que foram montados em código.</summary>
    public void AtualizarTextos()
    {
        foreach (var m in Modulos) m.RecriarItens();
        _apps = null;
        OnPropertyChanged(nameof(Apps));
        RecarregarPerfis();
        Recalcular();
    }

    private void CarregarRascunho(EstadoModulos estado)
    {
        _carregando = true;
        try
        {
            foreach (var m in Modulos) m.Carregar(estado.Obter(m.Id));
        }
        finally { _carregando = false; }
        Recalcular();
    }

    private void Recalcular()
    {
        if (_carregando) return;
        var rascunho = Rascunho();
        var aplicado = _gerenciador.EstadoAplicado;
        Preview = PreviewEstado.De(rascunho);

        int diferentes = 0;
        foreach (var m in Modulos)
        {
            var a = new EstadoModulos { Modulos = { [m.Id] = aplicado.Obter(m.Id) } };
            var r = new EstadoModulos { Modulos = { [m.Id] = rascunho.Obter(m.Id) } };
            m.AplicadoNoSistema = aplicado.Obter(m.Id).Ativo;
            m.DiferenteDoSistema = !a.Equivalente(r);
            if (m.DiferenteDoSistema) diferentes++;
        }
        QuantidadeAlteracoes = diferentes;
        TemAlteracoes = diferentes > 0;

        foreach (var p in Perfis)
        {
            p.Aplicado = p.Perfil.Estado.Equivalente(aplicado);
            p.NoRascunho = p.Perfil.Estado.Equivalente(rascunho);
        }

        int ativos = aplicado.QuantidadeAtivos;
        SistemaOriginal = ativos == 0;
        var perfilAplicado = Perfis.FirstOrDefault(p => p.Aplicado && p.QuantidadeAtivos > 0);
        StatusTexto = ativos == 0 ? Loc.T("Inicio.Original")
            : perfilAplicado is not null ? Loc.F("Inicio.Perfil", perfilAplicado.Nome, ativos)
            : Loc.F("Inicio.Personalizado", ativos);
    }

    [RelayCommand]
    private async Task Aplicar()
    {
        Atividade.Registrar($"Aplicar clicado (ocupado={Ocupado}, alterações={QuantidadeAlteracoes})");
        if (Ocupado) return;
        Ocupado = true;
        try
        {
            var alvo = Rascunho();
            var erros = await _gerenciador.Aplicar(alvo);
            Atividade.Registrar($"Aplicar: ligados=[{string.Join(",", alvo.Modulos.Where(m => m.Value.Ativo).Select(m => m.Key))}] erros=[{string.Join("; ", erros.Select(e => e.Modulo.Descritor.Id + ": " + e.Erro.Message))}]");
            if (erros.Count > 0)
            {
                Avisar(Loc.F("Toast.Erro", string.Join("; ", erros.Select(e => e.Modulo.Descritor.Id + ": " + e.Erro.Message))), TipoAviso.Erro);
                CarregarRascunho(_gerenciador.EstadoAplicado);
            }
            else Avisar(Loc.T("Toast.Aplicado"));
        }
        finally { Ocupado = false; Recalcular(); RecarregarPaineis(); }
    }

    // ---------------- Cursores importados ----------------

    private ModuloViewModel? ModuloCursor => Modulos.FirstOrDefault(m => m.EhCursor);

    [RelayCommand]
    private async Task ImportarCursor()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Cursor.Filtro"), Multiselect = true, Title = Loc.T("Cursor.Importar") };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var tema = await Task.Run(() => ImportadorCursores.Importar(dlg.FileNames));
            CatalogoModulos.AtualizarTemasCursor();
            if (ModuloCursor is { } m)
            {
                m.RecriarItens();
                // Já deixa o tema novo escolhido no rascunho (pré-visualização); aplicar continua com o usuário.
                if (m.Itens.OfType<SelecaoViewModel>().FirstOrDefault(i => i.Chave == "tema") is { } sel)
                    sel.Selecionada = sel.Opcoes.FirstOrDefault(o => o.Valor == tema.Valor) ?? sel.Selecionada;
                m.Ativo = true;
            }
            Atividade.Registrar($"Cursor importado: {tema.Nome} ({tema.Arquivos.Count} cursores)");
            Avisar(Loc.F("Toast.CursorImportado", tema.Nome, tema.Arquivos.Count));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Avisar(Loc.F("Toast.CursorErro", ex.Message), TipoAviso.Erro);
        }
    }

    [RelayCommand]
    private void RemoverTemaCursor()
    {
        if (ModuloCursor is not { } m || m.Itens.OfType<SelecaoViewModel>().FirstOrDefault(i => i.Chave == "tema") is not { } sel) return;
        if (ImportadorCursores.Obter(sel.Selecionada.Valor) is not { } tema) return;
        // Não apaga arquivos que o sistema está usando agora.
        if (_gerenciador.EstadoAplicado.Obter(m.Id) is { Ativo: true } ap && ap.Texto("tema", "") == tema.Valor)
        {
            Avisar(Loc.F("Toast.CursorErro", "esse tema está aplicado; troque de tema e aplique antes de remover."), TipoAviso.Erro);
            return;
        }
        ImportadorCursores.Remover(tema);
        CatalogoModulos.AtualizarTemasCursor();
        m.RecriarItens();
        Recalcular();
        Avisar(Loc.F("Toast.CursorRemovido", tema.Nome), TipoAviso.Info);
    }

    [RelayCommand]
    private static void AbrirBibliotecaCursores() =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.rw-designer.com/cursor-library") { UseShellExecute = true });

    [RelayCommand]
    private void Descartar()
    {
        CarregarRascunho(_gerenciador.EstadoAplicado);
        Avisar(Loc.T("Toast.Descartado"), TipoAviso.Info);
    }

    [RelayCommand]
    public async Task ReverterTudo()
    {
        Ocupado = true;
        try
        {
            await _gerenciador.ReverterTudo();
            Atividade.Registrar("Reverter tudo");
            CarregarRascunho(new EstadoModulos());
            Avisar(Loc.T("Toast.Revertido"));
        }
        finally { Ocupado = false; RecarregarPaineis(); }
    }

    // ---------------- Perfis ----------------

    private void CarregarPerfis()
    {
        Perfis.Clear();
        foreach (var p in PerfisEmbutidos.Criar().Concat(PerfisEmbutidos.CriarTemas()).Concat(_repositorio.CarregarDoUsuario()))
            Adicionar(new PerfilViewModel(p));
        OnPropertyChanged(nameof(PerfisDestaque));
        _temas = null;
        OnPropertyChanged(nameof(Temas));
    }

    private void Adicionar(PerfilViewModel vm, int? indice = null)
    {
        vm.Renomeado += p => _repositorio.Salvar(p.Perfil);
        if (indice is int i) Perfis.Insert(i, vm); else Perfis.Add(vm);
    }

    [RelayCommand]
    private void PreVisualizarPerfil(PerfilViewModel p)
    {
        CarregarRascunho(p.Perfil.Estado);
        Avisar(Loc.F("Toast.Experimentando", p.Nome), TipoAviso.Info);
    }

    /// <summary>Atalho global: aplica o perfil em destaque seguinte ao que está aplicado agora.</summary>
    public async Task AplicarProximoPerfil()
    {
        var lista = PerfisDestaque.ToList();
        if (lista.Count == 0) return;
        int atual = lista.FindIndex(p => p.Aplicado);
        var proximo = lista[(atual + 1) % lista.Count];
        await AplicarPerfil(proximo);
    }

    /// <summary>
    /// Aplica na hora um ajuste de módulos (ex.: usar uma foto, animar um tema), mantendo o resto do que já está
    /// aplicado. Antes, relê as listas de papéis de parede (fotos e animados novos entram nas opções).
    /// </summary>
    public Task AplicarAjuste(params (string Modulo, bool Ativo, (string Chave, object Valor)[] Valores)[] ajustes) => Ajustar(false, ajustes);

    /// <summary>Igual a <see cref="AplicarAjuste"/>, sem aviso de "aplicado" (sliders ao vivo).</summary>
    public Task AjustarSilencioso(params (string Modulo, bool Ativo, (string Chave, object Valor)[] Valores)[] ajustes) => Ajustar(true, ajustes);

    /// <summary>Páginas que mostram o estado aplicado (ajustes do papel de parede, widgets) releem depois de aplicar.</summary>
    private void RecarregarPaineis() { _ajustesPapel?.Recarregar(); _widgets?.Recarregar(); }

    /// <summary>Página Widgets (criada na primeira visita).</summary>
    public WidgetsViewModel Widgets => _widgets ??= new WidgetsViewModel(this);
    private WidgetsViewModel? _widgets;

    /// <summary>Ajustes de exibição do papel de parede (página e painel da bandeja).</summary>
    public AjustesPapelViewModel AjustesPapel => _ajustesPapel ??= new AjustesPapelViewModel(this);
    private AjustesPapelViewModel? _ajustesPapel;

    private async Task Ajustar(bool silencioso, (string Modulo, bool Ativo, (string Chave, object Valor)[] Valores)[] ajustes)
    {
        if (Ocupado) return;
        Layerfold.Modules.CatalogoModulos.AtualizarPapeis();
        foreach (var m in Modulos.Where(m => m.Id is Layerfold.Modules.IdsModulo.Papel or Layerfold.Modules.IdsModulo.PapelAnimado)) m.RecriarItens();
        var alvo = _gerenciador.EstadoAplicado.Clonar();
        foreach (var (id, ativo, valores) in ajustes)
        {
            var m = alvo.Obter(id);
            m.Ativo = ativo;
            foreach (var (k, v) in valores) m.Valores[k] = System.Text.Json.JsonSerializer.SerializeToElement(v);
            alvo.Modulos[id] = m;
        }
        CarregarRascunho(alvo);
        Ocupado = true;
        try
        {
            var erros = await _gerenciador.Aplicar(Rascunho());
            if (erros.Count == 0) { if (!silencioso) Avisar(Loc.T("Toast.Aplicado")); }
            else Avisar(Loc.F("Toast.Erro", erros[0].Erro.Message), TipoAviso.Erro);
        }
        finally { Ocupado = false; Recalcular(); RecarregarPaineis(); }
    }

    /// <summary>Como um módulo está aplicado no sistema agora.</summary>
    public Layerfold.Core.Estado.EstadoModulo EstadoAplicadoModulo(string id) => _gerenciador.EstadoAplicado.Obter(id);

    /// <summary>Página Papéis de parede (criada na primeira visita).</summary>
    public PapeisViewModel Papeis => _papeis ??= new PapeisViewModel(this);
    private PapeisViewModel? _papeis;

    [RelayCommand]
    public async Task AplicarPerfil(PerfilViewModel p)
    {
        Atividade.Registrar($"Aplicar perfil {p.Perfil.Id}");
        if (Ocupado) return; // um clique repetido não dispara outra aplicação
        CarregarRascunho(p.Perfil.Estado);
        Ocupado = true;
        try
        {
            var erros = await _gerenciador.Aplicar(Rascunho());
            if (erros.Count == 0) Avisar(Loc.F("Toast.PerfilAplicado", p.Nome));
            else Avisar(Loc.F("Toast.Erro", erros[0].Erro.Message), TipoAviso.Erro);
        }
        finally { Ocupado = false; Recalcular(); RecarregarPaineis(); }
    }

    [RelayCommand]
    private void DuplicarPerfil(PerfilViewModel p)
    {
        var novo = p.Perfil.Duplicar(Loc.F("Perfis.Copia", p.Nome));
        novo.Descricao = p.Descricao;
        _repositorio.Salvar(novo);
        Adicionar(new PerfilViewModel(novo), Perfis.IndexOf(p) + 1);
        Recalcular();
        Avisar(Loc.T("Toast.PerfilDuplicado"));
    }

    [RelayCommand]
    private void ExcluirPerfil(PerfilViewModel p)
    {
        if (p.Embutido) return;
        _repositorio.Excluir(p.Perfil);
        Perfis.Remove(p);
        Avisar(Loc.T("Toast.PerfilExcluido"), TipoAviso.Info);
    }

    [RelayCommand]
    private void CriarPerfilDoAtual()
    {
        int n = Perfis.Count(p => !p.Embutido) + 1;
        var perfil = new Perfil { Nome = Loc.F("Perfis.NovoNome", n), Descricao = Loc.T("Perfis.NovoDesc"), Estado = Rascunho() };
        _repositorio.Salvar(perfil);
        Adicionar(new PerfilViewModel(perfil));
        Recalcular();
        Avisar(Loc.F("Toast.PerfilCriado", perfil.Nome));
    }

    [RelayCommand]
    private void ExportarPerfil(PerfilViewModel p)
    {
        var dlg = new SaveFileDialog { Filter = Loc.T("Filtro.Json"), FileName = NomeArquivo(p.Nome) + ".json" };
        if (dlg.ShowDialog() != true) return;
        var copia = p.Perfil.Duplicar(p.Nome);
        copia.Descricao = p.Descricao;
        File.WriteAllText(dlg.FileName, RepositorioPerfis.Exportar(copia));
        Avisar(Loc.T("Toast.PerfilExportado"));
    }

    [RelayCommand]
    private void ImportarPerfil()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Filtro.Json") };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var perfil = RepositorioPerfis.Importar(File.ReadAllText(dlg.FileName));
            _repositorio.Salvar(perfil);
            Adicionar(new PerfilViewModel(perfil));
            Recalcular();
            Avisar(Loc.F("Toast.PerfilImportado", perfil.Nome));
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or IOException)
        {
            Avisar(Loc.F("Toast.Erro", ex.Message), TipoAviso.Erro);
        }
    }

    public void RecarregarPerfis()
    {
        CarregarPerfis();
        Recalcular();
    }

    private static string NomeArquivo(string nome) =>
        string.Concat(nome.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));

    // ---------------- Avisos (toast) ----------------

    [ObservableProperty]
    private string _avisoTexto = "";

    [ObservableProperty]
    private bool _avisoVisivel;

    [ObservableProperty]
    private TipoAviso _avisoTipo;

    public void Avisar(string texto, TipoAviso tipo = TipoAviso.Sucesso, double segundos = 2.6)
    {
        AvisoTexto = texto;
        AvisoTipo = tipo;
        AvisoVisivel = false;
        AvisoVisivel = true;
        _timerAviso.Stop();
        _timerAviso.Interval = TimeSpan.FromSeconds(segundos);
        _timerAviso.Start();
    }
}
