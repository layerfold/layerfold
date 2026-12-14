namespace Layerfold.Core;

/// <summary>Todos os dados do app ficam em %APPDATA%\Layerfold. Nunca gravamos em pastas do sistema.</summary>
public static class Caminhos
{
    private static string? _raiz;

    /// <summary>Permite redirecionar a raiz (versão portátil e testes).</summary>
    public static string Raiz
    {
        get => _raiz ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Layerfold");
        set => _raiz = value;
    }

    public static string Config => Path.Combine(Raiz, "config.json");
    public static string Journal => Path.Combine(Raiz, "estado.json");
    public static string Perfis => Path.Combine(Raiz, "perfis");
    public static string Logs => Path.Combine(Raiz, "logs");

    /// <summary>Janelas de outros programas em que aplicamos região (para o Guard desfazer se o app cair).</summary>
    public static string Regioes => Path.Combine(Raiz, "regioes.txt");

    /// <summary>Barras de tarefas em que aplicamos região (módulo barra flutuante).</summary>
    public static string RegioesBarra => Path.Combine(Raiz, "regioes-barra.txt");

    /// <summary>Cópia dos cursores originais do usuário (registro), para restaurar mesmo após queda.</summary>
    public static string BackupCursores => Path.Combine(Raiz, "cursores-originais.json");

    /// <summary>Windows 11: valor original do alinhamento da barra.</summary>
    public static string BackupAlinhamento => Path.Combine(Raiz, "alinhamento-original.txt");

    /// <summary>Valores originais do registro alterados pelo módulo "Itens da barra".</summary>
    public static string BackupItensBarra => Path.Combine(Raiz, "itens-barra-originais.json");

    /// <summary>Valores originais do registro alterados pelo módulo "Cores do sistema".</summary>
    public static string BackupCores => Path.Combine(Raiz, "cores-originais.json");

    /// <summary>Arquivos gerados pelos temas (papéis de parede, ícones, sons).</summary>
    public static string Temas => Path.Combine(Raiz, "temas");
    public static string BackupPapel => Path.Combine(Raiz, "papel-original.json");
    public static string BackupIcones => Path.Combine(Raiz, "icones-originais.json");
    public static string BackupSons => Path.Combine(Raiz, "sons-originais.json");

    /// <summary>Posição de cada widget na tela (não faz parte dos perfis).</summary>
    public static string Widgets => Path.Combine(Raiz, "widgets.json");
    public static string NotasWidget => Path.Combine(Raiz, "widget-notas.txt");
    public static string BackupPapelTelas => Path.Combine(Raiz, "papel-telas-original.json");
    public static string BackupPapelAnimado => Path.Combine(Raiz, "papel-animado-original.json");
    /// <summary>Existe enquanto o papel de parede animado está ativo (para repintar o fundo após queda).</summary>
    public static string MarcaAnimado => Path.Combine(Raiz, "papel-animado-ativo");

    /// <summary>Cursores gerados pelo app.</summary>
    public static string Cursores => Path.Combine(Raiz, "cursores");
}
