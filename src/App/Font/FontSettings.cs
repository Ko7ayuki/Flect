namespace Flect.Font;

internal sealed class FontSettings
{
    public Woff2Compression Woff2Compression { get; set; } = Woff2Compression.Fast;
    public FontSplitFormat SplitFormat { get; set; } = FontSplitFormat.Original;
    public FontFaceNaming SplitNaming { get; set; } = FontFaceNaming.PostScriptName;
    public FontFaceOrder CombineOrder { get; set; } = FontFaceOrder.Weight;
    public bool ConfirmCombineOrder { get; set; } = true;
}
