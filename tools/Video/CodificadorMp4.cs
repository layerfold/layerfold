using System.Runtime.InteropServices;

namespace Layerfold.Video;

/// <summary>
/// MP4 H.264 pelo Media Foundation do Windows (sem ffmpeg). Recebe quadros BGRA de cima para baixo.
/// As interfaces COM são chamadas pela tabela de métodos (vtable) para não declarar centenas de membros.
/// </summary>
public sealed unsafe class CodificadorMp4 : IDisposable
{
    private static readonly Guid MF_MT_MAJOR_TYPE = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid MF_MT_SUBTYPE = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid MF_MT_AVG_BITRATE = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    private static readonly Guid MF_MT_INTERLACE_MODE = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    private static readonly Guid MF_MT_FRAME_SIZE = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid MF_MT_FRAME_RATE = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    private static readonly Guid MF_MT_DEFAULT_STRIDE = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    private static readonly Guid MF_MT_MPEG2_PROFILE = new("ad76a80b-2d5c-4e0b-b375-64e520137036");
    private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new("a634a91c-822b-41b9-a494-4de4643612b0");
    private static readonly Guid MFMediaType_Video = new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_H264 = new("34363248-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_RGB32 = new("00000016-0000-0010-8000-00AA00389B71");

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint versao, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr tipo);
    [DllImport("mfplat.dll")] private static extern int MFCreateAttributes(out IntPtr attr, uint n);
    [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr amostra);
    [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint tamanho, out IntPtr buffer);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSinkWriterFromURL(string url, IntPtr fluxo, IntPtr attr, out IntPtr escritor);

    private readonly IntPtr _escritor;
    private readonly uint _fluxo;
    private readonly int _w, _h;
    private bool _finalizado;

    public CodificadorMp4(string arquivo, int largura, int altura, int fps, int bitrate = 12_000_000)
    {
        _w = largura; _h = altura;
        Ok(MFStartup(0x00020070, 0));
        Ok(MFCreateAttributes(out var attr, 1));
        Ok(SetUINT32(attr, MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 1));
        Ok(MFCreateSinkWriterFromURL(arquivo, IntPtr.Zero, attr, out _escritor));
        Release(attr);

        Ok(MFCreateMediaType(out var saida));
        Ok(SetGUID(saida, MF_MT_MAJOR_TYPE, MFMediaType_Video));
        Ok(SetGUID(saida, MF_MT_SUBTYPE, MFVideoFormat_H264));
        Ok(SetUINT32(saida, MF_MT_AVG_BITRATE, (uint)bitrate));
        Ok(SetUINT32(saida, MF_MT_INTERLACE_MODE, 2));
        Ok(SetUINT32(saida, MF_MT_MPEG2_PROFILE, 100)); // High
        Ok(SetUINT64(saida, MF_MT_FRAME_SIZE, Par((uint)largura, (uint)altura)));
        Ok(SetUINT64(saida, MF_MT_FRAME_RATE, Par((uint)fps, 1)));
        Ok(SetUINT64(saida, MF_MT_PIXEL_ASPECT_RATIO, Par(1, 1)));
        uint fluxo;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, int>)Metodo(_escritor, 3))(_escritor, saida, &fluxo)); // AddStream
        _fluxo = fluxo;
        Release(saida);

        Ok(MFCreateMediaType(out var entrada));
        Ok(SetGUID(entrada, MF_MT_MAJOR_TYPE, MFMediaType_Video));
        Ok(SetGUID(entrada, MF_MT_SUBTYPE, MFVideoFormat_RGB32));
        Ok(SetUINT32(entrada, MF_MT_INTERLACE_MODE, 2));
        Ok(SetUINT32(entrada, MF_MT_DEFAULT_STRIDE, (uint)(largura * 4))); // positivo = linha 0 no topo
        Ok(SetUINT64(entrada, MF_MT_FRAME_SIZE, Par((uint)largura, (uint)altura)));
        Ok(SetUINT64(entrada, MF_MT_FRAME_RATE, Par((uint)fps, 1)));
        Ok(SetUINT64(entrada, MF_MT_PIXEL_ASPECT_RATIO, Par(1, 1)));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)Metodo(_escritor, 4))(_escritor, _fluxo, entrada, IntPtr.Zero)); // SetInputMediaType
        Release(entrada);

        Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Metodo(_escritor, 5))(_escritor)); // BeginWriting
    }

    /// <summary>Escreve um quadro BGRA (largura*altura*4 bytes) no tempo e duração dados (unidades de 100 ns).</summary>
    public void Quadro(ReadOnlySpan<byte> bgra, long tempo, long duracao)
    {
        uint tam = (uint)(_w * _h * 4);
        Ok(MFCreateMemoryBuffer(tam, out var buffer));
        byte* dados; uint max, atual;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, byte**, uint*, uint*, int>)Metodo(buffer, 3))(buffer, &dados, &max, &atual)); // Lock
        bgra.CopyTo(new Span<byte>(dados, (int)tam));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Metodo(buffer, 4))(buffer)); // Unlock
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)Metodo(buffer, 6))(buffer, tam)); // SetCurrentLength

        Ok(MFCreateSample(out var amostra));
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Metodo(amostra, 42))(amostra, buffer)); // AddBuffer
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Metodo(amostra, 36))(amostra, tempo)); // SetSampleTime
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Metodo(amostra, 38))(amostra, duracao)); // SetSampleDuration
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int>)Metodo(_escritor, 6))(_escritor, _fluxo, amostra)); // WriteSample
        Release(amostra);
        Release(buffer);
    }

    public void Finalizar()
    {
        if (_finalizado) return;
        _finalizado = true;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Metodo(_escritor, 11))(_escritor)); // Finalize
    }

    public void Dispose()
    {
        try { Finalizar(); } catch { }
        Release(_escritor);
        MFShutdown();
    }

    // ---- utilitários de COM pela vtable (IMFAttributes: SetUINT32=21, SetUINT64=22, SetGUID=24)
    private static IntPtr Metodo(IntPtr obj, int indice) => (*(IntPtr**)obj)[indice];
    private static int SetUINT32(IntPtr obj, Guid chave, uint v) => ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, int>)Metodo(obj, 21))(obj, &chave, v);
    private static int SetUINT64(IntPtr obj, Guid chave, ulong v) => ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, ulong, int>)Metodo(obj, 22))(obj, &chave, v);
    private static int SetGUID(IntPtr obj, Guid chave, Guid v) => ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, int>)Metodo(obj, 24))(obj, &chave, &v);
    private static void Release(IntPtr obj) { if (obj != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Metodo(obj, 2))(obj); }
    private static ulong Par(uint alto, uint baixo) => (ulong)alto << 32 | baixo;
    private static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
}
