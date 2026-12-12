namespace Layerfold.Video;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "teste-codificador") return TesteCodificador(args[1]);
        if (args.Length > 0 && args[0] == "teste-biblioteca") return TesteBiblioteca.Rodar();
        if (args.Length > 0 && args[0] == "amostras-cursores") { AmostrasCursores.Gerar(args[1]); return 0; }
        if (args.Length > 0 && args[0] == "amostras-temas") { AmostrasTemas.Gerar(args[1]); return 0; }
        if (args.Length > 0 && args[0] == "capa") { Capa.Gerar(args[1], args[2], args[3]); return 0; }
        if (args.Length > 0 && args[0] == "musica") return ComMusica(args[1], args[2], args.Length > 3 ? args[3] : null);
        return Diretor.Rodar(args);
    }

    /// <summary>musica &lt;video.mp4&gt; &lt;saida.mp4&gt; [trilha.wav]: compõe a trilha na duração do vídeo e junta sem regravar a imagem.</summary>
    private static int ComMusica(string video, string saida, string? wav)
    {
        double dur = Mixador.Duracao(video);
        var pcm = Musica.Pcm16(Musica.Gerar(dur));
        if (wav is not null) Musica.SalvarWav(wav, pcm);
        Mixador.Juntar(video, pcm, saida);
        Console.WriteLine($"ok: {dur:N1} s de música em {saida}");
        return 0;
    }

    private static int TesteCodificador(string arquivo)
    {
        const int w = 1920, h = 1080, fps = 30;
        var px = new byte[w * h * 4];
        using var c = new CodificadorMp4(arquivo, w, h, fps);
        for (int f = 0; f < fps * 2; f++)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                px[i] = (byte)(x * 255 / w); px[i + 1] = (byte)(y * 255 / h); px[i + 2] = (byte)(f * 4); px[i + 3] = 255;
            }
            c.Quadro(px, f * 10_000_000L / fps, 10_000_000L / fps);
        }
        c.Finalizar();
        return 0;
    }
}
