using ImageMagick;

namespace Evals.Routines;

[Collection(Serial.Name)]
public sealed class RoutineTests
{
    private static Routine Use(RoutineKind kind, string[] extensions, params string[] steps)
    {
        var routine = new Routine { Kind = kind, Extensions = [.. extensions], Steps = [.. steps] };
        TestSettings.Use(settings => settings.Routines.Add(routine));
        return routine;
    }

    private static Task<RecordingProgress> RunAsync(Routine routine, params string[] paths) =>
        Rig.RunAsync($"routine.run?id={routine.Id}", paths);

    private static string[] Entries(string folder) =>
        Directory.EnumerateFileSystemEntries(folder).Select(entry => Path.GetFileName(entry)).Order(StringComparer.Ordinal).ToArray();

    private static List<RoutineStep> Steps(params string[] verbs) => verbs.Select(RoutineStep.Parse).ToList();

    [Fact]
    public async Task ConvertThenCompressLeavesOnlyTheFinalIcon()
    {
        var folder = Paths.NewFolder("routine-ico");
        var input = await Fixtures.CopyAsync("noise.jpg", folder);
        var routine = Use(RoutineKind.Image, ["jpg", "jpeg"], "image.convert?to=ICO", "image.compress?bytes=51200");

        (await RunAsync(routine, input)).AssertClean();

        Assert.Equal(["noise.jpg", "noise_compressed.ico"], Entries(folder));
        var output = Path.Combine(folder, "noise_compressed.ico");
        Assert.True(new FileInfo(output).Length <= 51200, "The icon should fit the 50 KB target.");
        using var icon = new MagickImage(output);
        Assert.Equal(MagickFormat.Ico, icon.Format);
    }

    [Fact]
    public async Task SkippedCompressionPassesTheFileOn()
    {
        var folder = Paths.NewFolder("routine-skip");
        var input = await Fixtures.CopyAsync("photo.jpg", folder);
        var routine = Use(RoutineKind.Image, ["jpg", "jpeg"], "image.compress?bytes=10485760", "image.convert?to=PNG");

        (await RunAsync(routine, input)).AssertClean();

        Assert.Equal(["photo.jpg", "photo.png"], Entries(folder));
    }

    [Fact]
    public async Task SkippedLastStepStillDeliversTheEarlierResult()
    {
        var folder = Paths.NewFolder("routine-skip-last");
        var input = await Fixtures.CopyAsync("photo.jpg", folder);
        var routine = Use(RoutineKind.Image, ["jpg", "jpeg"], "image.convert?to=PNG", "image.compress?bytes=10485760");

        var task = (RoutineRun)Rig.Create($"routine.run?id={routine.Id}", input);
        (await Rig.RunAsync(task, token: TestContext.Current.CancellationToken)).AssertClean();

        Assert.Equal(["photo.jpg", "photo.png"], Entries(folder));
        Assert.Equal([Path.Combine(folder, "photo.png")], task.Results);
    }

    [Fact]
    public async Task VideoChainCarriesOnAsAudio()
    {
        var folder = Paths.NewFolder("routine-audio");
        var input = await Fixtures.CopyAsync("clip.mp4", folder);
        var routine = Use(RoutineKind.Video, ["mp4"], "video.rotate?deg=90", "video.extractAudio?to=MP3", "audio.convert?to=WAV");

        (await RunAsync(routine, input)).AssertClean();

        Assert.Equal(["clip.mp4", "clip_rotated.wav"], Entries(folder));
        Assert.Equal("pcm_s16le", await Tool.AudioCodecAsync(Path.Combine(folder, "clip_rotated.wav")));
    }

    [Fact]
    public async Task EachSelectedFileRunsThroughTheWholeChain()
    {
        var folder = Paths.NewFolder("routine-batch");
        var first = await Fixtures.CopyAsync("photo.jpg", folder);
        var second = await Fixtures.CopyAsync("alpha.png", folder);
        var routine = Use(RoutineKind.Image, ["jpg", "jpeg", "png"], "image.rotate?deg=90", "image.convert?to=WEBP");

        (await RunAsync(routine, first, second)).AssertClean();

        Assert.Equal(["alpha.png", "alpha_rotated.webp", "photo.jpg", "photo_rotated.webp"], Entries(folder));
        using var rotated = new MagickImage(Path.Combine(folder, "alpha_rotated.webp"));
        Assert.Equal((200u, 300u), (rotated.Width, rotated.Height));
    }

    [Fact]
    public async Task AStepWithoutOutputStopsAndKeepsTheResultSoFar()
    {
        var folder = Paths.NewFolder("routine-stop");
        var input = await Fixtures.CopyAsync("photo.jpg", folder);
        var routine = Use(RoutineKind.Image, ["jpg", "jpeg"], "image.convert?to=PNG", "image.ocr", "text.encode?to=UTF8");

        var progress = await RunAsync(routine, input);

        Assert.NotEmpty(progress.Errors);
        Assert.Equal(["photo.jpg", "photo.png"], Entries(folder));
    }

    [Fact]
    public async Task ResizeAcceptsAFixedPixelSize()
    {
        TestSettings.Use();
        var folder = Paths.NewFolder("routine-pixels");
        var input = await Fixtures.CopyAsync("alpha.png", folder);

        await Rig.RunCleanAsync("image.resize?w=120&h=0&keep=1", input);

        using var output = new MagickImage(Path.Combine(folder, "alpha_resized.png"));
        Assert.Equal((120u, 80u), (output.Width, output.Height));
    }

    [Fact]
    public void PlanFollowsTheKindEachStepProduces()
    {
        var audio = RoutinePlan.Walk(RoutineKind.Video, ["mp4"], Steps("video.extractAudio?to=MP3", "audio.convert?to=WAV"));
        Assert.True(audio.AllValid);
        Assert.Equal(RoutineKind.Audio, audio.Final.Kind);

        var text = RoutinePlan.Walk(RoutineKind.Image, ["png"], Steps("image.ocr", "text.lineEndings?to=LF"));
        Assert.True(text.AllValid);
        Assert.Equal(RoutineKind.Text, text.Final.Kind);

        var json = RoutinePlan.Walk(RoutineKind.Text, ["csv"], Steps("text.convert?to=JSON", "json.pretty"));
        Assert.True(json.AllValid);
    }

    [Fact]
    public void PlanRejectsStepsThatDoNotFit()
    {
        Assert.False(RoutinePlan.Walk(RoutineKind.Text, ["csv"], Steps("json.pretty")).AllValid);
        Assert.False(RoutinePlan.Walk(RoutineKind.Image, ["png"], Steps("video.trim")).AllValid);
        Assert.False(RoutinePlan.Walk(RoutineKind.Image, ["png"], Steps("image.convert?to=PNG")).AllValid);
        Assert.False(RoutinePlan.Walk(RoutineKind.Font, ["ttf", "ttc"], Steps("font.convert?to=WOFF")).AllValid);

        var pages = RoutinePlan.Walk(RoutineKind.Pdf, ["pdf"], Steps("pdf.convert?to=PNG", "image.resize?scale=50"));
        Assert.Equal([true, false], pages.Valid);
        Assert.True(pages.Final.Ended);

        Assert.True(RoutinePlan.Walk(RoutineKind.Font, ["ttc"], Steps("font.split")).Final.Ended);
        Assert.True(RoutinePlan.Walk(RoutineKind.Pdf, ["pdf"], Steps("pdf.convert?to=TXT", "text.encode?to=UTF8")).AllValid);
    }

    [Fact]
    public void ManualStepsAreRecognised()
    {
        Assert.True(RoutinePlan.IsManual(Steps("video.compress?preset=discord", "video.trim")));
        Assert.True(RoutinePlan.IsManual(Steps("image.compress?bytes=custom")));
        Assert.True(RoutinePlan.IsManual(Steps("image.resize?scale=custom")));
        Assert.False(RoutinePlan.IsManual(Steps("image.convert?to=ICO", "image.compress?bytes=51200")));
    }

    [Fact]
    public void RunnableNeedsTypesStepsAndAValidChain()
    {
        Assert.False(RoutinePlan.IsRunnable(new Routine { Kind = RoutineKind.Image, Steps = ["image.strip"] }));
        Assert.False(RoutinePlan.IsRunnable(new Routine { Kind = RoutineKind.Image, Extensions = ["png"] }));
        Assert.True(RoutinePlan.IsRunnable(new Routine { Kind = RoutineKind.Image, Extensions = ["png"], Steps = ["image.strip"] }));
    }

    [Fact]
    public void StepsRoundTripThroughTheirVerb()
    {
        var step = RoutineStep.Parse("image.resize?w=256&h=0&keep=1");
        Assert.Equal("image.resize", step.Action);
        Assert.Equal("256", step["w"]);

        step["w"] = null;
        step["scale"] = "50";
        Assert.Equal("image.resize?h=0&keep=1&scale=50", step.Verb);
    }

    [Fact]
    public void SizesDropTrailingZeros()
    {
        Assert.Equal("50 KB", RoutinePlan.Size(51200));
        Assert.Equal("1.5 MB", RoutinePlan.Size(1572864));
        Assert.Equal("20 MB", RoutinePlan.Size(20L * 1024 * 1024));
        Assert.Equal("512 B", RoutinePlan.Size(512));
    }

    [Fact]
    public void FormatsFoldAliasesTogether()
    {
        Assert.Equal(["jpg", "jpeg"], RoutineFormats.Normalize(RoutineKind.Image, [".JPEG"]));
        Assert.Equal(["JPG"], RoutineFormats.Labels(RoutineKind.Image, ["jpg", "jpeg"]));
    }
}
