using System.Windows.Controls;

namespace Flect.Font;

public partial class FontPage : UserControl, ISettings
{
    public FontPage()
    {
        InitializeComponent();

        Flect.Settings.Binding.Fill(CompressionBox,
            (Woff2Compression.Fast, "settings.font.woff2.fast"),
            (Woff2Compression.Best, "settings.font.woff2.best"));

        Flect.Settings.Binding.Fill(SplitFormatBox,
            (FontSplitFormat.Original, "settings.font.split.format.original"),
            (FontSplitFormat.Ttf, "settings.font.split.format.ttf"),
            (FontSplitFormat.Otf, "settings.font.split.format.otf"),
            (FontSplitFormat.Woff, "settings.font.split.format.woff"),
            (FontSplitFormat.Woff2, "settings.font.split.format.woff2"));

        Flect.Settings.Binding.Fill(NamingBox,
            (FontFaceNaming.PostScriptName, "settings.font.split.naming.postScript"),
            (FontFaceNaming.FullName, "settings.font.split.naming.fullName"),
            (FontFaceNaming.Numbered, "settings.font.split.naming.numbered"));

        Flect.Settings.Binding.Fill(OrderBox,
            (FontFaceOrder.Weight, "settings.font.combine.order.weight"),
            (FontFaceOrder.FileName, "settings.font.combine.order.fileName"));
    }

    void ISettings.Load(Preferences settings)
    {
        var font = settings.Font;
        Flect.Settings.Binding.Select(CompressionBox, font.Woff2Compression);
        Flect.Settings.Binding.Select(SplitFormatBox, font.SplitFormat);
        Flect.Settings.Binding.Select(NamingBox, font.SplitNaming);
        Flect.Settings.Binding.Select(OrderBox, font.CombineOrder);
        ConfirmOrderBox.IsChecked = font.ConfirmCombineOrder;
    }

    void ISettings.Store(Preferences settings)
    {
        var font = settings.Font;
        font.Woff2Compression = Flect.Settings.Binding.Selected(CompressionBox, font.Woff2Compression);
        font.SplitFormat = Flect.Settings.Binding.Selected(SplitFormatBox, font.SplitFormat);
        font.SplitNaming = Flect.Settings.Binding.Selected(NamingBox, font.SplitNaming);
        font.CombineOrder = Flect.Settings.Binding.Selected(OrderBox, font.CombineOrder);
        font.ConfirmCombineOrder = ConfirmOrderBox.IsChecked == true;
    }
}
