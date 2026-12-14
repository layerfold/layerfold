using System.IO;
using System.Windows;
using System.Windows.Threading;
using Layerfold.App.Servicos;
using Layerfold.App.ViewModels;
using Layerfold.Core;
using Layerfold.Core.Config;
using Layerfold.Core.Estado;
using Layerfold.Core.Modulos;
using Layerfold.Core.Perfis;
using Layerfold.Interop;
using Layerfold.Modules;

namespace Layerfold.App;

public partial class App : Application
{
    private InstanciaUnica? _instancia;
    private GerenciadorModulos? _gerenciador;
    private Bandeja? _bandeja;
    private MainWindow? _janela;
    private PrincipalViewModel? _vm;
    private ConfigApp _config = new();
    private bool _saindo;
    private AtalhosGlobais? _atalhos;

    protected override async void OnStartup(StartupEventArgs e)
    {
        Marca("inicio");
        base.OnStartup(e);
        // Ferramenta de build: gera o .ico do executável (cor de destaque padrão) e sai.
        int iIco = Array.IndexOf(e.Args, "--gerar-icone");
        if (iIco >= 0 && iIco + 1 < e.Args.Length)
        {
            ServicoTema.Aplicar(new ConfigApp().Tema, new ConfigApp().CorDestaque);
            IconeApp.SalvarIco(e.Args[iIco + 1]);
            Shutdown();
            return;
        }
        int iRaiz = Array.IndexOf(e.Args, "--raiz");
        string sufixo = "";
        if (iRaiz >= 0 && iRaiz + 1 < e.Args.Length)
        {
            Caminhos.Raiz = Path.GetFullPath(e.Args[iRaiz + 1]);
            sufixo = "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Caminhos.Raiz.ToLowerInvariant())))[..12];
        }
        _instancia = new InstanciaUnica(sufixo);
        if (!_instancia.EhPrimeira)
        {
            _instancia.SinalizarPrimeira();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += AoErroNaoTratado;
        Directory.CreateDirectory(Caminhos.Raiz);
        _config = ConfigApp.Carregar(Caminhos.Config);
        Loc.Aplicar(_config.Idioma); // antes de criar o catálogo de módulos (ele usa textos traduzidos)
        ServicoTema.Aplicar(_config.Tema, _config.CorDestaque);
        // "Cores do sistema" pode usar a mesma cor de destaque do Layerfold.
        ModuloCores.CorDoApp = ModuloCores.LerHex(_config.CorDestaque) ?? ModuloCores.CorDoApp;
        ServicoTema.Mudou += () => ModuloCores.CorDoApp = ModuloCores.LerHex(_config.CorDestaque) ?? ModuloCores.CorDoApp;

        // O que uma sessão que caiu deixou aplicado (e que o Guard não conseguiu desfazer).
        Marca("config");
        try { Restos.Desfazer(); } catch (Exception ex) { Log(ex); }
        Marca("restos");
        IniciarGuard();

        Marca("vigia");
        _gerenciador = new GerenciadorModulos(CatalogoModulos.Criar(), Caminhos.Journal);
        Marca("modulos");
        // Erros dentro das threads dos módulos (nunca derrubam o app) vão para o log.
        Layerfold.Modules.Barra.ServicoBarra.Instancia.Erro += Log;
        foreach (var c in _gerenciador.Modulos.OfType<ModuloCantos>()) c.Erro += Log;
        Atividade.Registrar($"Início: dados={Caminhos.Raiz} recuperar={_gerenciador.PrecisaRecuperar} ligados={_gerenciador.EstadoAplicado.QuantidadeAtivos}");

        // Segurança: se a última sessão não restaurou o sistema, restaura agora antes de tudo.
        EstadoModulos? recuperado = null;
        if (_gerenciador.PrecisaRecuperar)
        {
            recuperado = _gerenciador.EstadoAplicado.Clonar();
            await _gerenciador.ReverterTudo();
        }
        else if (_gerenciador.EstadoAplicado.QuantidadeAtivos > 0)
        {
            await _gerenciador.Aplicar(_gerenciador.EstadoAplicado);
        }

        var config = new ConfiguracoesViewModel(_config);
        var vm = new PrincipalViewModel(_gerenciador, new RepositorioPerfis(Caminhos.Perfis), config);
        config.Principal = vm;
        config.BackupRestaurado += vm.RecarregarPerfis;

        Layerfold.Modules.Widgets.FonteMidia.Atual = new MidiaWindows();
        _vm = vm;
        Marca("painel-vm");
        // O ícone da bandeja carrega o Windows Forms (~0,25 s): fica para logo depois de a janela aparecer.
        // Iniciando só na bandeja, ele é criado na hora.
        bool soBandeja = e.Args.Contains("--bandeja") && _config.IniciarNaBandeja;
        if (soBandeja) _bandeja = new Bandeja(vm, Mostrar, Sair);
        else _ = Dispatcher.BeginInvoke(() => _bandeja ??= new Bandeja(vm, Mostrar, Sair), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Marca("bandeja");
        _atalhos = new AtalhosGlobais(
            () => Dispatcher.BeginInvoke(async () => { await vm.ReverterTudo(); if (_janela is null) _bandeja?.Avisar(Loc.T("Toast.Revertido")); }),
            () => Dispatcher.BeginInvoke(async () => await vm.AplicarProximoPerfil()));
        if (!_atalhos.Definir(_config.AtalhosGlobais)) Atividade.Registrar("Atalhos globais: combinação já usada por outro programa");
        config.AtalhosMudaram += ligado => _atalhos?.Definir(ligado);
        config.RemoverSolicitado += () => _ = RemoverDoPc(confirmar: true);
        // Versão nova: avisa pela bandeja (clicar no balão abre a página de download) e dentro do painel.
        config.VersaoNovaEncontrada += l =>
        {
            var texto = Loc.F("Atualizacao.Aviso", l.Tag.TrimStart('v'));
            _bandeja?.Avisar(texto, () => config.AbrirLancamentoCommand.Execute(null));
            vm.Avisar(texto);
        };
        _ = config.VerificarAoIniciar();
        if (e.Args.Contains("--desinstalar")) { _ = RemoverDoPc(confirmar: true); return; }
        config.IdiomaMudou += () =>
        {
            // Textos montados em código (opções, perfis, página Apps) são refeitos; a janela é recriada no mesmo lugar.
            vm.AtualizarTextos();
            if (_janela is { } j)
            {
                var (x, y, w, h, estado) = (j.Left, j.Top, j.Width, j.Height, j.WindowState);
                j.FecharDeVerdade();
                _janela = null;
                Mostrar();
                if (_janela is { } nova && estado == WindowState.Normal) { nova.Left = x; nova.Top = y; nova.Width = w; nova.Height = h; }
            }
            vm.Avisar(Loc.T("Toast.Idioma"));
        };
        _instancia.OuvirPedidos(() => Dispatcher.BeginInvoke(Mostrar));

        bool silencioso = e.Args.Contains("--bandeja") && _config.IniciarNaBandeja;
        if (!silencioso) Mostrar();
        else _ = Dispatcher.BeginInvoke(LiberarMemoria, DispatcherPriority.ApplicationIdle); // só na bandeja: devolve a memória da inicialização

        if (recuperado is not null)
        {
            vm.Experimentar(recuperado);
            vm.Avisar(Loc.T("Toast.Recuperado"), TipoAviso.Info, 8);
        }

        if (e.Args.Contains("--diag-midia"))
        {
            // Diagnóstico: lê a mídia pelo mesmo caminho do widget e anota no registro de atividade.
            try
            {
                var m = await new MidiaWindows().Ler();
                Atividade.Registrar(m is null ? "Mídia: nada tocando" : $"Mídia: {m.Origem} · {m.Titulo} · {m.Artista} · tocando={m.Tocando} · capa={m.Capa?.Length ?? 0} bytes");
            }
            catch (Exception ex) { Atividade.Registrar("Mídia: erro " + ex.GetType().Name + " " + ex.Message); }
            await Sair();
            return;
        }

        int iCap = Array.IndexOf(e.Args, "--capturas");
        if (iCap >= 0 && iCap + 1 < e.Args.Length)
        {
            Mostrar();
            await Task.Delay(1200);
            await Capturas.Executar(_janela!, vm, _config, e.Args[iCap + 1]);
            await Sair();
        }
    }

    /// <summary>Processo vigia: se este processo morrer sem restaurar o sistema, ele desfaz as regiões.</summary>
    // Tempos da abertura (ms desde o início do processo), para achar o que deixa a janela lenta.
    private static readonly List<string> _marcas = new();
    private static void Marca(string nome)
    {
        if (_marcas.Count > 20) return;
        var ms = (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        _marcas.Add($"{nome} {ms:0}");
    }

    private static void IniciarGuard()
    {
        // O vigia é o próprio Layerfold.exe em modo --vigia (sem interface): um único executável.
        var exe = Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, $"--vigia --pai {Environment.ProcessId} --raiz \"{Caminhos.Raiz}\"") { UseShellExecute = false, CreateNoWindow = true });
        }
        catch (Exception ex) { Log(ex); }
    }

    private static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Logs);
            File.AppendAllText(Path.Combine(Caminhos.Logs, "erros.log"), $"[{DateTimeOffset.Now:O}] {ex}\n\n");
        }
        catch { /* sem disco, sem log */ }
    }

    private void Mostrar()
    {
        if (_vm is null) return;
        if (_janela is null)
        {
            _janela = new MainWindow(_vm, _config);
            _janela.FecharParaBandeja += AoFecharParaBandeja;
        }
        Marca("janela-criada");
        _janela.Show();
        Marca("janela-mostrada");
        _janela.Dispatcher.BeginInvoke(() => { Marca("primeiro-quadro"); Atividade.Registrar("Abertura: " + string.Join(", ", _marcas)); }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        if (_janela.WindowState == WindowState.Minimized) _janela.WindowState = WindowState.Normal;
        _janela.Activate();
    }

    private void AoFecharParaBandeja()
    {
        _janela = null;
        LiberarMemoria();
        if (_config.AvisoBandejaMostrado) return;
        _bandeja?.Avisar(Loc.T("Bandeja.Dica"));
        _config.AvisoBandejaMostrado = true;
        _config.Salvar(Caminhos.Config);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr processo, nint min, nint max);

    /// <summary>Na bandeja o app só precisa do ícone e dos módulos: devolve ao sistema a memória da interface.</summary>
    private static void LiberarMemoria()
    {
        _ = Task.Delay(1500).ContinueWith(_ => Current.Dispatcher.BeginInvoke(() =>
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
            GC.Collect();
            SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1);
        }));
    }

    /// <summary>
    /// Remoção limpa (o Layerfold é um único .exe, sem desinstalador): restaura o visual original, tira o início
    /// automático, apaga a pasta de dados e abre a pasta do .exe para o usuário apagá-lo.
    /// </summary>
    private async Task RemoverDoPc(bool confirmar)
    {
        if (confirmar && MessageBox.Show(Loc.T("Config.Remover.Confirmar"), "Layerfold", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            if (_janela is null && Environment.GetCommandLineArgs().Contains("--desinstalar")) Mostrar();
            return;
        }
        if (_gerenciador is not null) await _gerenciador.ReverterTudo();
        try { InicioAutomatico.Definir(false); } catch (Exception ex) { Log(ex); }
        _saindo = true;
        _atalhos?.Dispose();
        _bandeja?.Dispose();
        _janela?.FecharDeVerdade();
        _instancia?.Dispose();
        try { Directory.Delete(Caminhos.Raiz, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        if (Environment.ProcessPath is { } exe)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{exe}\"") { UseShellExecute = true });
        Shutdown();
    }

    /// <summary>Sai de verdade: restaura o visual original e encerra.</summary>
    public async Task Sair()
    {
        if (_saindo) return;
        _saindo = true;
        if (_gerenciador is not null)
        {
            var tarefa = Task.Run(_gerenciador.Encerrar);
            await Task.WhenAny(tarefa, Task.Delay(TimeSpan.FromSeconds(5)));
        }
        _bandeja?.Dispose();
        _atalhos?.Dispose();
        _janela?.FecharDeVerdade();
        _instancia?.Dispose();
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Logoff/desligamento: restaura sem esperar a interface.
        _gerenciador?.Encerrar().Wait(TimeSpan.FromSeconds(3));
        base.OnSessionEnding(e);
    }

    private void AoErroNaoTratado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Logs);
            File.AppendAllText(Path.Combine(Caminhos.Logs, "erros.log"), $"[{DateTimeOffset.Now:O}] {e.Exception}\n\n");
        }
        catch { /* sem disco, sem log */ }
        // O journal continua "sujo": a próxima abertura restaura o sistema se o app cair.
        e.Handled = true;
    }
}
