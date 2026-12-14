using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Layerfold.Modules.Widgets;

/// <summary>Uma leitura do sistema para o widget de desempenho.</summary>
public sealed record Leitura(double Cpu, double Ram, double RamUsadaGb, double RamTotalGb, double Disco, string Unidade,
    double DiscoLivreGb, double DescidaKbs, double SubidaKbs);

/// <summary>
/// CPU, memória, disco do sistema e rede, lidos direto do Windows (sem contadores de desempenho, que são lentos
/// para iniciar). Cada leitura custa menos de um milissegundo, exceto a rede (alguns ms), lida a cada 2 s.
/// </summary>
public sealed class LeituraSistema
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Tempo { public uint Baixo, Alto; public readonly ulong Valor => ((ulong)Alto << 32) | Baixo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct EstadoMemoria
    {
        public uint Tamanho, Carga;
        public ulong FisicaTotal, FisicaLivre, PaginacaoTotal, PaginacaoLivre, VirtualTotal, VirtualLivre, Estendida;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out Tempo ocioso, out Tempo kernel, out Tempo usuario);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref EstadoMemoria m);

    private ulong _ocioso, _total;
    private long _recebidos, _enviados;
    private DateTime _quando;

    public Leitura Ler()
    {
        // CPU: fração do tempo não ocioso desde a última leitura (kernel inclui o ocioso).
        double cpu = 0;
        if (GetSystemTimes(out var o, out var k, out var u))
        {
            ulong ocioso = o.Valor, total = k.Valor + u.Valor;
            if (_total > 0 && total > _total) cpu = 100.0 * (1 - (double)(ocioso - _ocioso) / (total - _total));
            _ocioso = ocioso; _total = total;
        }

        var m = new EstadoMemoria { Tamanho = (uint)Marshal.SizeOf<EstadoMemoria>() };
        GlobalMemoryStatusEx(ref m);
        double totalGb = m.FisicaTotal / 1073741824.0, usadaGb = (m.FisicaTotal - m.FisicaLivre) / 1073741824.0;

        var raiz = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        double disco = 0, livreGb = 0;
        try
        {
            var d = new DriveInfo(raiz);
            disco = 100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize;
            livreGb = d.TotalFreeSpace / 1073741824.0;
        }
        catch (IOException) { }

        double desce = 0, sobe = 0;
        try
        {
            long rec = 0, env = 0;
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var s = n.GetIPStatistics();
                rec += s.BytesReceived; env += s.BytesSent;
            }
            var agora = DateTime.UtcNow;
            double seg = (agora - _quando).TotalSeconds;
            if (_quando != default && seg > 0.2)
            {
                desce = Math.Max(0, (rec - _recebidos) / 1024.0 / seg);
                sobe = Math.Max(0, (env - _enviados) / 1024.0 / seg);
            }
            _recebidos = rec; _enviados = env; _quando = agora;
        }
        catch (NetworkInformationException) { }

        return new Leitura(Math.Clamp(cpu, 0, 100), m.Carga, usadaGb, totalGb, disco, raiz.TrimEnd('\\'), livreGb, desce, sobe);
    }

    /// <summary>"820 KB/s", "3,4 MB/s".</summary>
    public static string Velocidade(double kbs) =>
        kbs >= 1024 ? (kbs / 1024).ToString("0.0", TextosWidget.Cultura) + " MB/s" : kbs.ToString("0", TextosWidget.Cultura) + " KB/s";
}
