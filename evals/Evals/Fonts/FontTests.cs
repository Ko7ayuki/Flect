using System.Buffers.Binary;
using System.Windows.Media;
using Flect.Font;
using Flect.Font.Cff;
using Flect.Font.Glyphs;
using Flect.Font.Sfnt;

namespace Evals.Fonts;

[Collection(Serial.Name)]
public sealed class FontTests
{
    private const string Sample = "AaBbGgQqRr&@%0189ÄéÅÑßøfi";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Asset(string folder, string asset, string? name = null)
    {
        var source = Path.Combine(Paths.Repository, "src", "Assets", "Fonts", asset);
        var target = Path.Combine(folder, name ?? asset);
        File.Copy(source, target, overwrite: true);
        return target;
    }

    private static string Regular(string folder, string name = "Mona.ttf") => Asset(folder, "MonaSans-Regular.ttf", name);

    private static string SemiBold(string folder, string name = "MonaSemi.ttf") => Asset(folder, "MonaSans-SemiBold.ttf", name);

    private static string RealOtf(string folder, string name = "Real.otf")
    {
        var source = Path.Combine(Paths.Repository, "src", "Assets", "Fonts", "MonaSans-Regular.otf");
        var target = Path.Combine(folder, name);
        File.Copy(source, target, overwrite: true);
        return target;
    }

    private static SfntFont Load(string path) => FontFile.Load(File.ReadAllBytes(path));

    private static List<SfntFont> Faces(string path) => FontFile.LoadFaces(File.ReadAllBytes(path));

    [Theory]
    [InlineData("WOFF", "Mona.woff", 0x774F4646u)]
    [InlineData("WOFF2", "Mona.woff2", 0x774F4632u)]
    [InlineData("OTF", "Mona.otf", 0x4F54544Fu)]
    public async Task ConvertWritesTheRequestedFormat(string target, string output, uint signature)
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-" + target.ToLowerInvariant());
        var input = Regular(folder);

        await Rig.RunCleanAsync($"font.convert?to={target}", input);

        var bytes = await File.ReadAllBytesAsync(Path.Combine(folder, output), Token);
        Assert.Equal(signature, BinaryPrimitives.ReadUInt32BigEndian(bytes));
        Assert.Equal(0, bytes.Length % 4);
        if (target != "OTF") Assert.Equal((uint)bytes.Length, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(8)));
        Assert.Empty(Directory.GetFiles(folder, ".Flect-*"));
    }

    [Fact]
    public async Task WoffRoundTripKeepsEveryTable()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-woff-trip");
        var input = Regular(folder);

        await Rig.RunCleanAsync("font.convert?to=WOFF", input);
        await Rig.RunCleanAsync("font.convert?to=TTF", Path.Combine(folder, "Mona.woff"));

        var original = Load(input);
        var restored = Load(Path.Combine(folder, "Mona (2).ttf"));
        Assert.Equal(original.Tables.Keys, restored.Tables.Keys);
        foreach (var (tag, data) in original.Tables)
        {
            if (tag == "head") Assert.Equal(WithoutChecksum(data), WithoutChecksum(restored.Tables[tag]));
            else Assert.Equal(data, restored.Tables[tag]);
        }
    }

    [Theory]
    [InlineData("Fast")]
    [InlineData("Best")]
    public async Task Woff2RoundTripKeepsEveryGlyph(string compression)
    {
        TestSettings.Use(settings => settings.Font.Woff2Compression = Enum.Parse<Woff2Compression>(compression));
        var folder = Paths.NewFolder("font-woff2-trip");
        var input = Regular(folder);

        await Rig.RunCleanAsync("font.convert?to=WOFF2", input);
        await Rig.RunCleanAsync("font.convert?to=TTF", Path.Combine(folder, "Mona.woff2"));

        var original = Load(input);
        var restored = Load(Path.Combine(folder, "Mona (2).ttf"));
        Assert.Equal(original.Tables.Keys.Where(tag => tag != "DSIG"), restored.Tables.Keys);
        foreach (var (tag, data) in original.Tables)
        {
            if (tag is "glyf" or "loca" or "head" or "DSIG") continue;
            Assert.Equal(data, restored.Tables[tag]);
        }

        var before = GlyfTable.Split(original);
        var after = GlyfTable.Split(restored);
        Assert.Equal(before.Length, after.Length);
        for (int index = 0; index < before.Length; index++) AssertSameGlyph(before[index], after[index]);
        AssertSameShapes(input, Path.Combine(folder, "Mona (2).ttf"), 0.01, 0.0001);
    }

    [Fact]
    public void BestWoff2CompressionIsNotLargerThanFast()
    {
        TestSettings.Use();
        var font = Load(Regular(Paths.NewFolder("font-woff2-levels")));

        var fast = Flect.Font.Woff.Woff2.Encode(font, Woff2Compression.Fast);
        var best = Flect.Font.Woff.Woff2.Encode(font, Woff2Compression.Best);

        Assert.True(best.Length <= fast.Length, $"Best {best.Length} bytes, fast {fast.Length} bytes.");
        Assert.Equal(FontFile.Load(fast).Tables["glyf"], FontFile.Load(best).Tables["glyf"]);
    }

    [Fact]
    public async Task TtfToOtfKeepsTheShapes()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-ttf-otf");
        var input = Regular(folder);

        var progress = await Rig.RunCleanAsync("font.convert?to=OTF", input);

        var output = Path.Combine(folder, "Mona.otf");
        var font = Load(output);
        Assert.Equal(SfntFont.CffVersion, font.Version);
        Assert.True(font.Has("CFF "));
        Assert.False(font.Has("glyf"));
        Assert.Single(progress.Infos);
        AssertSameShapes(input, output, 1.01, 0.002);
    }

    [Fact]
    public async Task OtfToTtfKeepsTheShapes()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-otf-ttf");
        var input = Regular(folder);

        await Rig.RunCleanAsync("font.convert?to=OTF", input);
        await Rig.RunCleanAsync("font.convert?to=TTF", Path.Combine(folder, "Mona.otf"));

        var output = Path.Combine(folder, "Mona (2).ttf");
        var font = Load(output);
        Assert.Equal(SfntFont.TrueTypeVersion, font.Version);
        Assert.False(font.Has("CFF "));
        Assert.Equal(Load(input).GlyphCount, font.GlyphCount);
        AssertSameShapes(input, output, 3, 0.004);
    }

    [Fact]
    public async Task RealCffFontsBecomeTrueType()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-real-otf");
        var input = RealOtf(folder);

        await Rig.RunCleanAsync("font.convert?to=TTF", input);

        var output = Path.Combine(folder, "Real.ttf");
        var font = Load(output);
        Assert.True(font.HasTrueTypeOutlines);
        Assert.Equal(Load(input).GlyphCount, font.GlyphCount);
        AssertSameShapes(input, output, 3, 0.004);
    }

    [Fact]
    public async Task RealCffFontsSurviveWoff2()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-real-woff2");
        var input = RealOtf(folder);

        await Rig.RunCleanAsync("font.convert?to=WOFF2", input);
        await Rig.RunCleanAsync("font.convert?to=OTF", Path.Combine(folder, "Real.woff2"));

        var original = Load(input);
        var restored = Load(Path.Combine(folder, "Real (2).otf"));
        Assert.Equal(SfntFont.CffVersion, restored.Version);
        Assert.Equal(original.Tables["CFF "], restored.Tables["CFF "]);
        AssertSameShapes(input, Path.Combine(folder, "Real (2).otf"), 0.01, 0.0001);
    }

    [Fact]
    public async Task FontsWithoutGlyphNamesBecomeCidKeyed()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-cid");
        var font = Load(Regular(folder));
        var post = (byte[])font.Tables["post"][..32].Clone();
        BinaryPrimitives.WriteUInt32BigEndian(post, 0x00030000);
        font.Set("post", post);
        var input = Path.Combine(folder, "Nameless.ttf");
        await File.WriteAllBytesAsync(input, font.Write(), Token);

        await Rig.RunCleanAsync("font.convert?to=OTF", input);

        var output = Path.Combine(folder, "Nameless.otf");
        var cff = CffReader.Read(Load(output).Tables["CFF "]);
        Assert.Null(cff.Names);
        AssertSameShapes(input, output, 1.01, 0.002);
    }

    [Fact]
    public async Task VariableFontsOnlyChangeTheirContainer()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-variable");
        var font = Load(Regular(folder));
        font.Set("fvar", new byte[16]);
        var input = Path.Combine(folder, "Variable.ttf");
        await File.WriteAllBytesAsync(input, font.Write(), Token);

        var refused = await Rig.RunAsync("font.convert?to=OTF", input);
        Assert.Single(refused.Errors);
        Assert.False(File.Exists(Path.Combine(folder, "Variable.otf")));

        await Rig.RunCleanAsync("font.convert?to=WOFF2", input);
        Assert.True(File.Exists(Path.Combine(folder, "Variable.woff2")));
    }

    [Fact]
    public async Task DamagedFontsReportAnErrorAndLeaveNothingBehind()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-damaged");
        var input = Path.Combine(folder, "Broken.woff2");
        await File.WriteAllBytesAsync(input, [0x77, 0x4F, 0x46, 0x32, 0, 1, 0, 0, 0, 0, 0, 0, 0, 9], Token);

        var progress = await Rig.RunAsync("font.convert?to=TTF", input);

        Assert.Single(progress.Errors);
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public async Task CombineStoresEveryFontAndSharesIdenticalTables()
    {
        TestSettings.Use(settings => settings.Font.ConfirmCombineOrder = false);
        var folder = Paths.NewFolder("font-combine");
        var semiBold = SemiBold(folder);
        var regular = Regular(folder);
        var copy = Regular(folder, "MonaCopy.ttf");

        var progress = await Rig.RunCleanAsync("font.combine?to=TTC", semiBold, regular, copy);

        var output = Path.Combine(folder, "Mona Sans.ttc");
        var bytes = await File.ReadAllBytesAsync(output, Token);
        var faces = FontCollection.Read(bytes);
        Assert.Equal(3, faces.Count);
        Assert.Equal([400, 400, 600], faces.Select(Weight));
        Assert.All(faces, face => Assert.True(face.HasTrueTypeOutlines));
        Assert.Contains(progress.Infos, info => info.Any(char.IsDigit));
        Assert.True(bytes.Length < new FileInfo(regular).Length * 2 + new FileInfo(semiBold).Length);

        foreach (var index in new[] { 0, 2 })
        {
            var face = new GlyphTypeface(new Uri(new Uri(output).AbsoluteUri + "#" + index));
            Assert.Equal(Weight(faces[index]), face.Weight.ToOpenTypeWeight());
        }
    }

    [Fact]
    public async Task CombineIntoOtcConvertsEveryFontToCff()
    {
        TestSettings.Use(settings => settings.Font.ConfirmCombineOrder = false);
        var folder = Paths.NewFolder("font-combine-otc");
        var regular = Regular(folder);
        var real = RealOtf(folder);

        var progress = await Rig.RunCleanAsync("font.combine?to=OTC", regular, real);

        var faces = Faces(Path.Combine(folder, "Mona Sans.otc"));
        Assert.Equal(2, faces.Count);
        Assert.All(faces, face => Assert.True(face.HasCffOutlines && !face.HasTrueTypeOutlines));
        Assert.Contains(progress.Infos, info => info == Loc.T("msg.fontOutlinesConverted"));
    }

    [Fact]
    public async Task SplitWritesEveryFontOfACollection()
    {
        TestSettings.Use(settings => settings.Font.ConfirmCombineOrder = false);
        var folder = Paths.NewFolder("font-split");
        var regular = Regular(folder);
        var semiBold = SemiBold(folder);
        await Rig.RunCleanAsync("font.combine?to=TTC", regular, semiBold);
        var collection = Path.Combine(folder, "Mona Sans.ttc");

        await Rig.RunCleanAsync("font.split", collection);

        var extracted = Path.Combine(folder, "Mona Sans");
        Assert.True(File.Exists(Path.Combine(extracted, "MonaSans-Regular.ttf")));
        Assert.True(File.Exists(Path.Combine(extracted, "MonaSans-SemiBold.ttf")));
        var original = Load(regular);
        var restored = Load(Path.Combine(extracted, "MonaSans-Regular.ttf"));
        foreach (var (tag, data) in original.Tables)
        {
            if (tag is "head" or "DSIG") continue;
            Assert.Equal(data, restored.Tables[tag]);
        }
    }

    [Fact]
    public async Task SplitCanConvertAndNumberTheFonts()
    {
        TestSettings.Use(settings =>
        {
            settings.Font.ConfirmCombineOrder = false;
            settings.Font.SplitFormat = FontSplitFormat.Woff2;
            settings.Font.SplitNaming = FontFaceNaming.Numbered;
        });
        var folder = Paths.NewFolder("font-split-woff2");
        await Rig.RunCleanAsync("font.combine?to=OTC", Regular(folder), SemiBold(folder));
        var collection = Path.Combine(folder, "Mona Sans.otc");

        await Rig.RunCleanAsync("font.split", collection);

        var extracted = Path.Combine(folder, "Mona Sans");
        var files = Directory.GetFiles(extracted).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(["Mona Sans-1.woff2", "Mona Sans-2.woff2"], files);
        Assert.All(files, name => Assert.True(Load(Path.Combine(extracted, name!)).HasCffOutlines));
    }

    [Fact]
    public async Task CollectionsConvertBetweenTtcAndOtc()
    {
        TestSettings.Use(settings => settings.Font.ConfirmCombineOrder = false);
        var folder = Paths.NewFolder("font-ttc-otc");
        await Rig.RunCleanAsync("font.combine?to=TTC", Regular(folder), SemiBold(folder));

        await Rig.RunCleanAsync("font.convert?to=OTC", Path.Combine(folder, "Mona Sans.ttc"));

        var faces = Faces(Path.Combine(folder, "Mona Sans.otc"));
        Assert.Equal(2, faces.Count);
        Assert.All(faces, face => Assert.True(face.HasCffOutlines));
    }

    [Fact]
    public async Task CollectionsCannotBeConvertedAsOneFont()
    {
        TestSettings.Use(settings => settings.Font.ConfirmCombineOrder = false);
        var folder = Paths.NewFolder("font-ttc-single");
        await Rig.RunCleanAsync("font.combine?to=TTC", Regular(folder), SemiBold(folder));

        var progress = await Rig.RunAsync("font.convert?to=WOFF2", Path.Combine(folder, "Mona Sans.ttc"));

        Assert.Equal([Loc.T("msg.fontIsCollection")], progress.Errors.Select(error => error[(error.IndexOf(" - ", StringComparison.Ordinal) + 3)..]));
    }

    [Fact]
    public void WeightOrderPutsLighterFontsFirst()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("font-order");
        var faces = FontFace.Load(SemiBold(folder)).Concat(FontFace.Load(Regular(folder))).ToList();

        var ordered = Combine.Order(faces, FontFaceOrder.Weight);
        Assert.Equal([400, 600], ordered.Select(face => face.Weight));

        var byName = Combine.Order(faces, FontFaceOrder.FileName);
        Assert.Equal(["Mona.ttf", "MonaSemi.ttf"], byName.Select(face => Path.GetFileName(face.Path)));
    }

    private static int Weight(SfntFont font) => BinaryPrimitives.ReadUInt16BigEndian(font.Tables["OS/2"].AsSpan(4));

    private static byte[] WithoutChecksum(byte[] head)
    {
        var copy = (byte[])head.Clone();
        copy.AsSpan(8, 4).Clear();
        return copy;
    }

    private static void AssertSameGlyph(byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length == 0, actual.Length == 0);
        if (expected.Length == 0) return;

        var contours = GlyfTable.Contours(expected);
        Assert.Equal(contours, GlyfTable.Contours(actual));
        Assert.Equal(GlyfTable.StoredBounds(expected), GlyfTable.StoredBounds(actual));
        if (contours < 0)
        {
            Assert.Equal(expected.AsSpan(10).TrimEnd((byte)0).ToArray(), actual.AsSpan(10).TrimEnd((byte)0).ToArray());
            return;
        }

        var a = SimpleGlyph.Parse(expected);
        var b = SimpleGlyph.Parse(actual);
        Assert.Equal(a.EndPoints, b.EndPoints);
        Assert.Equal(a.X, b.X);
        Assert.Equal(a.Y, b.Y);
        Assert.Equal(a.OnCurve, b.OnCurve);
        Assert.Equal(a.Instructions, b.Instructions);
        Assert.Equal(a.Overlap, b.Overlap);
    }

    private static void AssertSameShapes(string expectedPath, string actualPath, double boundsTolerance, double areaTolerance)
    {
        var expected = new GlyphTypeface(new Uri(expectedPath));
        var actual = new GlyphTypeface(new Uri(actualPath));
        var size = Load(expectedPath).UnitsPerEm;

        foreach (var character in Sample)
        {
            Assert.True(expected.CharacterToGlyphMap.TryGetValue(character, out var glyph), $"'{character}' is missing from the source.");
            Assert.True(actual.CharacterToGlyphMap.TryGetValue(character, out var converted), $"'{character}' is missing from the output.");
            Assert.Equal(glyph, converted);

            var before = expected.GetGlyphOutline(glyph, size, size);
            var after = actual.GetGlyphOutline(glyph, size, size);
            Assert.False(after.IsEmpty(), $"'{character}' lost its outline.");

            var a = before.Bounds;
            var b = after.Bounds;
            Assert.True(Math.Abs(a.Left - b.Left) <= boundsTolerance && Math.Abs(a.Top - b.Top) <= boundsTolerance &&
                        Math.Abs(a.Right - b.Right) <= boundsTolerance && Math.Abs(a.Bottom - b.Bottom) <= boundsTolerance,
                        $"'{character}' bounds moved from {a} to {b}.");

            var areaBefore = before.GetArea(0.01, ToleranceType.Absolute);
            var areaAfter = after.GetArea(0.01, ToleranceType.Absolute);
            Assert.True(Math.Abs(areaBefore - areaAfter) <= areaBefore * areaTolerance + 1, $"'{character}' area changed from {areaBefore} to {areaAfter}.");

            Assert.Equal(expected.AdvanceWidths[glyph], actual.AdvanceWidths[glyph], 6);
        }
    }
}
