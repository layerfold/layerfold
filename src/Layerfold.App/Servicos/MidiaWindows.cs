using Layerfold.Modules.Widgets;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Layerfold.App.Servicos;

/// <summary>
/// Mídia tocando agora (Spotify, navegador, Groove, VLC…) pelos controles de mídia do próprio Windows — a mesma
/// fonte do painel de volume. Só leitura e play/pausa/faixa; nada é alterado no sistema.
/// </summary>
public sealed class MidiaWindows : IFonteMidia
{
    private GlobalSystemMediaTransportControlsSessionManager? _gerente;
    private string _chaveCapa = "";
    private byte[]? _capa;

    private async Task<GlobalSystemMediaTransportControlsSession?> Sessao()
    {
        _gerente ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return _gerente.GetCurrentSession();
    }

    public async Task<InfoMidia?> Ler()
    {
        var s = await Sessao();
        if (s is null) return null;
        var p = await s.TryGetMediaPropertiesAsync();
        if (p is null || string.IsNullOrWhiteSpace(p.Title)) return null;
        bool tocando = s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        // A capa só é lida quando a faixa muda.
        var chave = p.Title + "|" + p.Artist;
        if (chave != _chaveCapa)
        {
            _chaveCapa = chave;
            _capa = p.Thumbnail is { } t ? await LerCapa(t) : null;
        }
        var origem = s.SourceAppUserModelId ?? "";
        origem = origem.Split('!')[0].Split('.').LastOrDefault(x => x.Length > 2 && !x.Equals("exe", StringComparison.OrdinalIgnoreCase)) ?? origem;
        return new InfoMidia(p.Title, p.Artist ?? "", tocando, _capa, origem);
    }

    private static async Task<byte[]?> LerCapa(IRandomAccessStreamReference r)
    {
        try
        {
            using var fluxo = await r.OpenReadAsync();
            if (fluxo.Size is 0 or > 4_000_000) return null;
            var buf = new Windows.Storage.Streams.Buffer((uint)fluxo.Size);
            var lido = await fluxo.ReadAsync(buf, (uint)fluxo.Size, InputStreamOptions.None);
            var bytes = new byte[lido.Length];
            using (var leitor = DataReader.FromBuffer(lido)) leitor.ReadBytes(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return null; }
    }

    public async Task Comando(ComandoMidia c)
    {
        if (await Sessao() is not { } s) return;
        _ = c switch
        {
            ComandoMidia.Anterior => await s.TrySkipPreviousAsync(),
            ComandoMidia.Proxima => await s.TrySkipNextAsync(),
            _ => await s.TryTogglePlayPauseAsync(),
        };
    }
}
