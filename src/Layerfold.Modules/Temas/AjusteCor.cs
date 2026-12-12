using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Layerfold.Modules.Temas;

/// <summary>Ajuste de cor: brilho (-1..1), contraste (×), saturação (×) e matiz (graus).</summary>
public sealed record AjusteCor(double Brilho = 0, double Contraste = 1, double Saturacao = 1, double Matiz = 0)
{
    public static readonly AjusteCor Neutro = new();
    public bool EhNeutro => Math.Abs(Brilho) < 0.005 && Math.Abs(Contraste - 1) < 0.005 && Math.Abs(Saturacao - 1) < 0.005 && Math.Abs(Matiz) < 0.5;

    /// <summary>Aplica na CPU (papel de parede estático). Mesma conta do shader.</summary>
    public BitmapSource Aplicar(BitmapSource origem)
    {
        if (EhNeutro) return origem;
        var b = origem.Format == PixelFormats.Bgra32 ? origem : new FormatConvertedBitmap(origem, PixelFormats.Bgra32, null, 0);
        int w = b.PixelWidth, h = b.PixelHeight;
        var px = new byte[w * h * 4];
        b.CopyPixels(px, w * 4, 0);
        double cs = Math.Cos(Matiz * Math.PI / 180), sn = Math.Sin(Matiz * Math.PI / 180);
        Parallel.For(0, h, y =>
        {
            for (int x = 0, i = y * w * 4; x < w; x++, i += 4)
            {
                double r = px[i + 2] / 255.0, g = px[i + 1] / 255.0, bl = px[i] / 255.0;
                var (nr, ng, nb) = Converter(r, g, bl, cs, sn);
                px[i + 2] = (byte)(nr * 255); px[i + 1] = (byte)(ng * 255); px[i] = (byte)(nb * 255);
            }
        });
        var res = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        res.Freeze();
        return res;
    }

    private (double, double, double) Converter(double r, double g, double b, double cs, double sn)
    {
        // Matiz e saturação no espaço YIQ; depois contraste e brilho.
        double Y = 0.299 * r + 0.587 * g + 0.114 * b;
        double I = 0.596 * r - 0.274 * g - 0.322 * b;
        double Q = 0.211 * r - 0.523 * g + 0.312 * b;
        double I2 = (I * cs - Q * sn) * Saturacao, Q2 = (I * sn + Q * cs) * Saturacao;
        double nr = Y + 0.956 * I2 + 0.621 * Q2, ng = Y - 0.272 * I2 - 0.647 * Q2, nb = Y - 1.106 * I2 + 1.703 * Q2;
        double F(double v) => Math.Clamp((v - 0.5) * Contraste + 0.5 + Brilho, 0, 1);
        return (F(nr), F(ng), F(nb));
    }
}

/// <summary>
/// O mesmo ajuste como efeito de GPU (ShaderEffect) para os papéis de parede animados, GIFs e vídeos.
/// O shader HLSL é compilado na primeira vez pelo D3DCompiler que acompanha o Windows (d3dcompiler_47.dll).
/// Se o compilador não existir, o efeito simplesmente não é aplicado.
/// </summary>
public sealed class EfeitoCor : ShaderEffect
{
    private const string Hlsl = @"
sampler2D input : register(s0);
float brilho : register(c0);
float contraste : register(c1);
float saturacao : register(c2);
float matiz : register(c3);
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 c = tex2D(input, uv);
    float3 rgb = c.a > 0 ? c.rgb / c.a : float3(0, 0, 0);
    float Y = dot(rgb, float3(0.299, 0.587, 0.114));
    float I = dot(rgb, float3(0.596, -0.274, -0.322));
    float Q = dot(rgb, float3(0.211, -0.523, 0.312));
    float cs = cos(matiz), sn = sin(matiz);
    float I2 = (I * cs - Q * sn) * saturacao;
    float Q2 = (I * sn + Q * cs) * saturacao;
    rgb = float3(Y + 0.956 * I2 + 0.621 * Q2, Y - 0.272 * I2 - 0.647 * Q2, Y - 1.106 * I2 + 1.703 * Q2);
    rgb = saturate((rgb - 0.5) * contraste + 0.5 + brilho);
    return float4(rgb * c.a, c.a);
}";

    private static PixelShader? _shader;
    private static bool _tentou;

    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(byte[] src, IntPtr tam, string? nome, IntPtr defs, IntPtr incl, string entrada, string alvo, uint f1, uint f2, out IntPtr codigo, out IntPtr erros);

    /// <summary>Shader compilado (null se não for possível compilar neste PC).</summary>
    public static PixelShader? Shader
    {
        get
        {
            if (_tentou) return _shader;
            _tentou = true;
            try
            {
                var src = Encoding.ASCII.GetBytes(Hlsl);
                foreach (var alvo in new[] { "ps_2_0", "ps_3_0" })
                {
                    if (D3DCompile(src, (IntPtr)src.Length, null, IntPtr.Zero, IntPtr.Zero, "main", alvo, 1 << 15 /*OPTIMIZATION_LEVEL3*/, 0, out var blob, out var err) != 0 || blob == IntPtr.Zero)
                    { Liberar(err); continue; }
                    var bytes = Bytes(blob);
                    Liberar(blob); Liberar(err);
                    var ps = new PixelShader();
                    ps.SetStreamSource(new System.IO.MemoryStream(bytes));
                    ps.Freeze();
                    return _shader = ps;
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ArgumentException) { }
            return null;
        }
    }

    private static unsafe byte[] Bytes(IntPtr blob)
    {
        var vt = *(IntPtr**)blob;
        var ptr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)vt[3])(blob);
        var tam = ((delegate* unmanaged[Stdcall]<IntPtr, nuint>)vt[4])(blob);
        var r = new byte[(int)tam];
        Marshal.Copy(ptr, r, 0, r.Length);
        return r;
    }

    private static unsafe void Liberar(IntPtr obj)
    {
        if (obj != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)(*(IntPtr**)obj)[2])(obj);
    }

    public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(EfeitoCor), 0);
    public static readonly DependencyProperty BrilhoProperty = DependencyProperty.Register("Brilho", typeof(double), typeof(EfeitoCor), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(0)));
    public static readonly DependencyProperty ContrasteProperty = DependencyProperty.Register("Contraste", typeof(double), typeof(EfeitoCor), new UIPropertyMetadata(1.0, PixelShaderConstantCallback(1)));
    public static readonly DependencyProperty SaturacaoProperty = DependencyProperty.Register("Saturacao", typeof(double), typeof(EfeitoCor), new UIPropertyMetadata(1.0, PixelShaderConstantCallback(2)));
    public static readonly DependencyProperty MatizProperty = DependencyProperty.Register("Matiz", typeof(double), typeof(EfeitoCor), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(3)));

    public EfeitoCor()
    {
        PixelShader = Shader;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(BrilhoProperty); UpdateShaderValue(ContrasteProperty);
        UpdateShaderValue(SaturacaoProperty); UpdateShaderValue(MatizProperty);
    }

    public Brush Input { get => (Brush)GetValue(InputProperty); set => SetValue(InputProperty, value); }

    public void Definir(AjusteCor a)
    {
        SetValue(BrilhoProperty, a.Brilho);
        SetValue(ContrasteProperty, a.Contraste);
        SetValue(SaturacaoProperty, a.Saturacao);
        SetValue(MatizProperty, a.Matiz * Math.PI / 180);
    }
}
