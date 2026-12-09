using System.IO;
using System.Runtime.InteropServices;

namespace Layerfold.Video;

/// <summary>
/// Junta um áudio a um MP4 já pronto SEM recodificar a imagem: os quadros H.264 são copiados como estão
/// (Media Foundation, leitor + escritor) e o áudio PCM é codificado em AAC.
/// </summary>
public static unsafe class Mixador
{
    private static readonly Guid MF_MT_MAJOR_TYPE = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid MF_MT_SUBTYPE = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid MF_MT_AUDIO_NUM_CHANNELS = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
    private static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    private static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
    private static readonly Guid MF_MT_AUDIO_AVG_BYTES_PER_SECOND = new("1aab75c8-cfef-451c-ab95-ac034b8e1731");
    private static readonly Guid MF_MT_AUDIO_BLOCK_ALIGNMENT = new("322de230-9eeb-43bd-ab7a-ff412251541d");
    private static readonly Guid MF_MT_AAC_PAYLOAD_TYPE = new("bfbabe79-7434-4d1c-94f0-72a3b9e17188");
    private static readonly Guid MFMediaType_Audio = new("73647561-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFAudioFormat_AAC = new("00001610-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFAudioFormat_PCM = new("00000001-0000-0010-8000-00AA00389B71");
    private const uint PrimeiroVideo = 0xFFFFFFFC, TodosFluxos = 0xFFFFFFFE, FimDoFluxo = 0x2;

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint versao, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr tipo);
    [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr amostra);
    [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint tamanho, out IntPtr buffer);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSourceReaderFromURL(string url, IntPtr attr, out IntPtr leitor);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSinkWriterFromURL(string url, IntPtr fluxo, IntPtr attr, out IntPtr escritor);

    /// <summary>Lê a duração do vídeo (segundos).</summary>
    public static double Duracao(string video)
    {
        Ok(MFStartup(0x00020070, 0));
        try
        {
            var amostras = LerVideo(video, out var tipo, out double dur);
            foreach (var a in amostras) Release(a);
            Release(tipo);
            return dur;
        }
        finally { MFShutdown(); }
    }

    /// <summary>Cria <paramref name="saida"/> = imagem de <paramref name="video"/> + áudio PCM 16 bits estéreo 48 kHz.</summary>
    public static void Juntar(string video, short[] pcm, string saida)
    {
        Ok(MFStartup(0x00020070, 0));
        IntPtr escritor = IntPtr.Zero, tipoVideo = IntPtr.Zero;
        var amostras = new List<IntPtr>();
        try
        {
            amostras = LerVideo(video, out tipoVideo, out _);
            if (File.Exists(saida)) File.Delete(saida);
            Ok(MFCreateSinkWriterFromURL(saida, IntPtr.Zero, IntPtr.Zero, out escritor));

            // Vídeo: mesmo tipo na entrada e na saída = cópia direta (sem recodificar).
            uint fv, fa;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, int>)M(escritor, 3))(escritor, tipoVideo, &fv));
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)M(escritor, 4))(escritor, fv, tipoVideo, IntPtr.Zero));

            // Áudio: AAC 192 kbps na saída, PCM na entrada.
            Ok(MFCreateMediaType(out var aac));
            Ok(SetGUID(aac, MF_MT_MAJOR_TYPE, MFMediaType_Audio));
            Ok(SetGUID(aac, MF_MT_SUBTYPE, MFAudioFormat_AAC));
            Ok(SetU32(aac, MF_MT_AUDIO_BITS_PER_SAMPLE, 16));
            Ok(SetU32(aac, MF_MT_AUDIO_SAMPLES_PER_SECOND, Musica.Taxa));
            Ok(SetU32(aac, MF_MT_AUDIO_NUM_CHANNELS, 2));
            Ok(SetU32(aac, MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 24000));
            Ok(SetU32(aac, MF_MT_AAC_PAYLOAD_TYPE, 0));
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, int>)M(escritor, 3))(escritor, aac, &fa));
            Release(aac);
            Ok(MFCreateMediaType(out var tpcm));
            Ok(SetGUID(tpcm, MF_MT_MAJOR_TYPE, MFMediaType_Audio));
            Ok(SetGUID(tpcm, MF_MT_SUBTYPE, MFAudioFormat_PCM));
            Ok(SetU32(tpcm, MF_MT_AUDIO_BITS_PER_SAMPLE, 16));
            Ok(SetU32(tpcm, MF_MT_AUDIO_SAMPLES_PER_SECOND, Musica.Taxa));
            Ok(SetU32(tpcm, MF_MT_AUDIO_NUM_CHANNELS, 2));
            Ok(SetU32(tpcm, MF_MT_AUDIO_BLOCK_ALIGNMENT, 4));
            Ok(SetU32(tpcm, MF_MT_AUDIO_AVG_BYTES_PER_SECOND, Musica.Taxa * 4));
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)M(escritor, 4))(escritor, fa, tpcm, IntPtr.Zero));
            Release(tpcm);

            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)M(escritor, 5))(escritor)); // BeginWriting

            uint fluxoAudio = fa; // cópia: "fa" teve o endereço tomado acima
            const int bloco = 4800; // 0,1 s por amostra de áudio
            int quadrosAudio = pcm.Length / 2, proximo = 0;
            void EscreverAudioAte(long tempo)
            {
                while (proximo < quadrosAudio && (long)proximo * 10_000_000L / Musica.Taxa <= tempo)
                {
                    int q = Math.Min(bloco, quadrosAudio - proximo);
                    var a = Amostra(MemoryMarshal.AsBytes(pcm.AsSpan(proximo * 2, q * 2)),
                        (long)proximo * 10_000_000L / Musica.Taxa, (long)q * 10_000_000L / Musica.Taxa);
                    Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int>)M(escritor, 6))(escritor, fluxoAudio, a));
                    Release(a);
                    proximo += q;
                }
            }
            foreach (var s in amostras)
            {
                long t;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, long*, int>)M(s, 35))(s, &t)); // GetSampleTime
                EscreverAudioAte(t + 5_000_000L);
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int>)M(escritor, 6))(escritor, fv, s));
            }
            EscreverAudioAte(long.MaxValue);
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)M(escritor, 11))(escritor)); // Finalize
        }
        finally
        {
            foreach (var a in amostras) Release(a);
            Release(tipoVideo);
            Release(escritor);
            MFShutdown();
        }
    }

    /// <summary>Lê todas as amostras H.264 (comprimidas) do vídeo e o tipo de mídia nativo.</summary>
    private static List<IntPtr> LerVideo(string video, out IntPtr tipo, out double duracao)
    {
        Ok(MFCreateSourceReaderFromURL(video, IntPtr.Zero, out var leitor));
        try
        {
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, int, int>)M(leitor, 4))(leitor, TodosFluxos, 0));
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, int, int>)M(leitor, 4))(leitor, PrimeiroVideo, 1));
            IntPtr t;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)M(leitor, 6))(leitor, PrimeiroVideo, &t)); // GetCurrentMediaType
            tipo = t;
            var lista = new List<IntPtr>();
            long fim = 0;
            while (true)
            {
                uint idx, flags; long ts; IntPtr s;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, uint*, uint*, long*, IntPtr*, int>)M(leitor, 9))(leitor, PrimeiroVideo, 0, &idx, &flags, &ts, &s));
                if (s != IntPtr.Zero)
                {
                    long d;
                    ((delegate* unmanaged[Stdcall]<IntPtr, long*, int>)M(s, 37))(s, &d); // GetSampleDuration
                    fim = Math.Max(fim, ts + d);
                    lista.Add(s);
                }
                if ((flags & FimDoFluxo) != 0) break;
            }
            duracao = fim / 10_000_000.0;
            return lista;
        }
        finally { Release(leitor); }
    }

    private static IntPtr Amostra(ReadOnlySpan<byte> dados, long tempo, long duracao)
    {
        Ok(MFCreateMemoryBuffer((uint)dados.Length, out var buffer));
        byte* p; uint max, atual;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, byte**, uint*, uint*, int>)M(buffer, 3))(buffer, &p, &max, &atual));
        dados.CopyTo(new Span<byte>(p, dados.Length));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)M(buffer, 4))(buffer));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)M(buffer, 6))(buffer, (uint)dados.Length));
        Ok(MFCreateSample(out var s));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)M(s, 42))(s, buffer));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)M(s, 36))(s, tempo));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)M(s, 38))(s, duracao));
        Release(buffer);
        return s;
    }

    private static IntPtr M(IntPtr obj, int i) => (*(IntPtr**)obj)[i];
    private static int SetU32(IntPtr o, Guid k, uint v) => ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, int>)M(o, 21))(o, &k, v);
    private static int SetGUID(IntPtr o, Guid k, Guid v) => ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, int>)M(o, 24))(o, &k, &v);
    private static void Release(IntPtr o) { if (o != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)M(o, 2))(o); }
    private static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
}
