using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Layerfold.App.Servicos;
using Layerfold.Core;
using Layerfold.Core.Config;
using Layerfold.Interop;
using Microsoft.Win32;

namespace Layerfold.App.ViewModels;

public sealed partial class AmostraCor : ObservableObject
{
    private readonly ConfiguracoesViewModel _dono;
    public AmostraCor(ConfiguracoesViewModel dono, string hex) { _dono = dono; Hex = hex; }
    public string Hex { get; }

    [ObservableProperty]
    private bool _selecionada;

    partial void OnSelecionadaChanged(bool value)
    {
        if (value) _dono.CorDestaque = Hex;
    }
}

public sealed partial class ConfiguracoesViewModel : ObservableObject
{
    private readonly ConfigApp _config;

    public ConfiguracoesViewModel(ConfigApp config)
    {
        _config = config;
        _tema = config.Tema;
        _fundo = config.Fundo;
        _corDestaque = config.CorDestaque;
        _corTexto = config.CorDestaque;
        _iniciarComSistema = InicioAutomatico.Ativo;
        _iniciarNaBandeja = config.IniciarNaBandeja;
        _atalhosGlobais = config.AtalhosGlobais;
        Amostras = ServicoTema.CoresSugeridas.Select(h => new AmostraCor(this, h)).ToList();
        MarcarAmostra();
    }

    /// <summary>Disparado quando muda algo que a janela precisa reaplicar (fundo/tema).</summary>
    public event Action? AparenciaMudou;
    public event Action? BackupRestaurado;
    public PrincipalViewModel? Principal { get; set; }

    public IReadOnlyList<AmostraCor> Amostras { get; }
    public IReadOnlyList<string> Idiomas { get; } = Loc.Idiomas.Select(i => i.Nome).ToList();

    /// <summary>Disparado depois de trocar o idioma (o app recria a janela para todos os textos mudarem).</summary>
    public event Action? IdiomaMudou;

    public string IdiomaSelecionado
    {
        get => Loc.Idiomas.FirstOrDefault(i => i.Codigo == Loc.Atual).Nome ?? Idiomas[0];
        set
        {
            var codigo = Loc.Idiomas.FirstOrDefault(i => i.Nome == value).Codigo;
            if (codigo is null || codigo == Loc.Atual) return;
            _config.Idioma = codigo;
            Salvar();
            Loc.Aplicar(codigo);
            IdiomaMudou?.Invoke();
        }
    }
    public bool TransparenciaDoSistemaDesligada => !SistemaOperacional.TransparenciaHabilitada;

    [ObservableProperty]
    private TemaApp _tema;

    [ObservableProperty]
    private FundoJanela _fundo;

    [ObservableProperty]
    private string _corDestaque;

    /// <summary>Campo de texto da cor personalizada (aceita valores inválidos enquanto o usuário digita).</summary>
    [ObservableProperty]
    private string _corTexto;

    [ObservableProperty]
    private bool _iniciarComSistema;

    [ObservableProperty]
    private bool _iniciarNaBandeja;

    /// <summary>Ctrl+Alt+Shift+R / Ctrl+Alt+Shift+P em qualquer lugar.</summary>
    [ObservableProperty]
    private bool _atalhosGlobais;

    public event Action<bool>? AtalhosMudaram;

    /// <summary>Pedido de remover o Layerfold do PC (o app confirma, restaura tudo e apaga os dados).</summary>
    public event Action? RemoverSolicitado;
    [CommunityToolkit.Mvvm.Input.RelayCommand] private void RemoverDoPc() => RemoverSolicitado?.Invoke();
    partial void OnAtalhosGlobaisChanged(bool value) { _config.AtalhosGlobais = value; Salvar(); AtalhosMudaram?.Invoke(value); }

    partial void OnTemaChanged(TemaApp value) { _config.Tema = value; Salvar(); AplicarTema(); }
    partial void OnFundoChanged(FundoJanela value) { _config.Fundo = value; Salvar(); AparenciaMudou?.Invoke(); }

    partial void OnCorDestaqueChanged(string value)
    {
        _config.CorDestaque = value;
        Salvar();
        AplicarTema();
        MarcarAmostra();
        if (!string.Equals(CorTexto, value, StringComparison.OrdinalIgnoreCase)) CorTexto = value;
    }

    partial void OnCorTextoChanged(string value)
    {
        var t = value.Trim();
        if (!t.StartsWith('#')) t = "#" + t;
        if (t.Length == 7 && ServicoTema.Converter(t) is not null && !string.Equals(t, CorDestaque, StringComparison.OrdinalIgnoreCase))
            CorDestaque = t.ToUpperInvariant();
    }

    partial void OnIniciarComSistemaChanged(bool value)
    {
        InicioAutomatico.Definir(value);
        _config.IniciarComSistema = value;
        Salvar();
    }

    partial void OnIniciarNaBandejaChanged(bool value) { _config.IniciarNaBandeja = value; Salvar(); }

    private void MarcarAmostra()
    {
        foreach (var a in Amostras)
        {
            bool sel = string.Equals(a.Hex, CorDestaque, StringComparison.OrdinalIgnoreCase);
            if (a.Selecionada != sel) a.Selecionada = sel;
        }
    }

    private void AplicarTema()
    {
        ServicoTema.Aplicar(Tema, CorDestaque);
        AparenciaMudou?.Invoke();
    }

    private void Salvar() => _config.Salvar(Caminhos.Config);

    [RelayCommand]
    private void CriarBackup()
    {
        var dlg = new SaveFileDialog { Filter = Loc.T("Filtro.Zip"), FileName = $"layerfold-backup-{DateTime.Now:yyyy-MM-dd}.zip" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            Backup.Criar(dlg.FileName);
            Principal?.Avisar(Loc.T("Toast.BackupCriado"));
        }
        catch (Exception ex) { Principal?.Avisar(Loc.F("Toast.Erro", ex.Message), TipoAviso.Erro); }
    }

    [RelayCommand]
    private void RestaurarBackup()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Filtro.Zip") };
        if (dlg.ShowDialog() != true) return;
        try
        {
            Backup.Restaurar(dlg.FileName);
            var c = ConfigApp.Carregar(Caminhos.Config);
            Tema = c.Tema;
            Fundo = c.Fundo;
            CorDestaque = c.CorDestaque;
            BackupRestaurado?.Invoke();
            Principal?.Avisar(Loc.T("Toast.BackupRestaurado"));
        }
        catch (Exception ex) { Principal?.Avisar(Loc.F("Toast.Erro", ex.Message), TipoAviso.Erro); }
    }

    [RelayCommand]
    private void AbrirPasta()
    {
        System.IO.Directory.CreateDirectory(Caminhos.Raiz);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Caminhos.Raiz}\"") { UseShellExecute = true });
    }
}
