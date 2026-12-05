<div align="center">

# Flect

**[日本語](/README.Ja.md) / English / [简体中文](/README.Zh.md)**

**Right-click any files or folders on the Windows Explorer to convert, compress, resize and more!**

You don't have to search for converter on the browser or compress using Video Editor.

<p align="center">
  <img src="src/Assets/Introduction/Hero-En.png" alt="Flect - Right-click to do it all." width="860">
</p>

Transferred from Konayukiw/Flect because of Konayukiw suspension and this is the only official Flect repository.

</div>

---

## Installation

### Installer

1. Download the latest `Flect-Setup.exe` from [Releases](https://github.com/Ko7ayuki/Flect/releases/latest).
2. Run Setup and complete installation.

### PowerShell

```powershell
irm https://flect.konayuki.xyz/install.ps1 | iex
```

<details><summary>Caution</summary>
PowerShell scripts provided in the format `irm <URL> | iex` are commands that directly execute files hosted on the web. Although Flect does not engage in privacy-violating activities such as data interception, make sure the script is actually safe when executing any PowerShell scripts, as this same method could potentially be used to download malware.
</details>
　

The script downloads the latest Setup from [Releases](https://github.com/Ko7ayuki/Flect/releases/latest), checks its SHA256 against the one GitHub publishes, and installs Flect. If the .NET 10 Desktop Runtime is missing, it asks before installing it, and Windows then asks for administrator permission.

After installing, right-click any file or folder and choose **Show more options** to find Flect.

> **Why "Show more options"?**  - Windows 11 gives its short right-click menu. You can bring it up to the top level. See [FAQ](#faq) below.

To change detailed settings, open **Flect** from the Start menu.

---

## Features

**Your original files are never touched.** 

Every process writes a new file next to the original - nothing is overwritten or replaced. If a name is already taken, the new file gets a `(2)` suffix, exactly like Explorer does. 
Deletions go to the Recycle Bin by default and they can be undone. A task that fails or is cancelled cleans up whatever it had written.

Select as many files as you like - these run over the whole selection at once, not one file at a time.

### Any file

| | |
| --- | --- |
| **Analyze** | Inspect one file. The report follows the contents, so a renamed or spoofed name still shows what the file really is, in more detail than Explorer's properties |

### Images

| | |
| --- | --- |
| **Resize** | Scale down by percentage, or to custom pixels |
| **Compress** | Squeeze down to a target file size |
| **Rotate** | Any angle - corners stay transparent, or turn white if the format has no alpha |
| **Convert** | Between PNG, JPG, WEBP, AVIF, HEIC, ICO, GIF, BMP and SVG |
| **OCR** | Read the text out of an image, to a file, the clipboard, or just on screen |
| **Remove Metadata** | Strip EXIF, GPS coordinates, comments and camera information |
| **Remove Background** | Make one colour transparent |
| **Color Picker** | Pick the colour of any pixel, copy it as HEX, RGB or RGBA |

> OCR requires Windows language pack with OCR enabled. If you haven't downloaded the language you need, read [FAQ](#faq) for language pack setup.

### Videos & audios

| | |
| --- | --- |
| **Resize** | Scale down by percentage or to custom pixels |
| **Trim** | Scrub to the part you want of one video or audio file and keep just that - instantly, no re-encoding |
| **Thumbnail** | Export any single frame as a PNG or JPG image |
| **Subtitles** | Transcribe the spoken words into an SRT, VTT or TXT file |
| **Compress** | Hit a target size - including a one-click Discord preset |
| **Rotate** | Any angle, with a chosen fill colour |
| **Convert** | Between MP4, MOV, MKV, M4A, AVI, WEBM, FLV,  animated GIF |
| **Extract Audio** | Extract soundtrack out to MP3, M4A, WAV, AAC, OGG and more |

### Folders

| | |
| --- | --- |
| **Remove Duplicate** | Find identical files and remove them |
| **Remove Empty** | Clear out empty folders |
| **Tree** | Print the folder structure |
| **Rename** | Batch rename with a custom prefix, suffix or numbering |
| **Analyze** | Show total size, largest files, breakdown by file type, duplicates and empty folders |
| **Compress** | Pack a folder into a ZIP, 7z, TAR or tar.gz |

Duplicates are matched on size, hash and per-byte comparison.

### Archives

| | |
| --- | --- |
| **Extract** | Unpack ZIP, 7z, TAR, tar.gz and RAR archives into a new folder |

RAR is read-only: Flect can extract `.rar` files but cannot create them. This is technical capacity and not caused by my laziness.

### Text files

| | |
| --- | --- |
| **PDF** | Preview, merge several into one, or export to PNG, JPG or TXT |
| **TEXT** | Convert between data formats, change the encoding, or switch line endings |
| **JSON** | Pretty print, sort keys with rules |
| **JAR** | Decompile into a folder of readable Java source |

### Fonts

| | |
| --- | --- |
| **Convert** | Between TTF, OTF, WOFF and WOFF2, and between TTC and OTC |
| **Split** | Take every font out of a TTC or OTC collection into a new folder |
| **Combine** | Pack several fonts into one TTC or OTC, storing identical tables only once |

Converting between TTF and OTF also converts the outlines between TrueType and CFF, so hinting does not carry over. Variable fonts can be converted to WOFF and WOFF2 only. A TTC holds TrueType outlines and an OTC holds CFF outlines, so combining converts the fonts that do not match.

### Routines

Chain the actions you repeat into a single menu entry. Set a routine up once under **Routines** in the settings, then right-click a matching file and choose **Flect → Routine** to run every step in order.

| Example | Steps |
| --- | --- |
| **Generate a compact icon** | Convert to ICO → Compress to 50 KB |
| **Generate a Thumbnail** | Thumbnail → Compress to 2 MB → Remove background |

- Choose which file types the routine applies to, such as PNG only or several image formats at once. Routines work with images, videos, audio, text files, PDFs and fonts.
- Each step keeps its own values, like `50 KB` or `to ICO`, or asks for them every time it runs.
- Steps that need a window, such as Trim, open in the middle of the run, and the routine carries on as soon as you save.
- When a step changes the file type, the next steps follow it. A video becomes audio after Extract Audio, and an image becomes text after OCR.
- Only the final file is saved next to the original, and intermediate files are removed. If any process fails, the result up to that point is kept.
- When several routines match the same file, the menu lists them by name.

## Conversion style

| From | To |
| --- | --- |
| **PNG, JPG, WEBP, AVIF, HEIC, ICO, GIF, BMP, SVG** | Any other format in this row |
| **MP4, MOV, MKV, M4A, AVI, WEBM, FLV** | Any other format in this row + GIF |
| **MP3, WAV, AIF, AIFF, AAC, OGG, WMA** | Any other format in this row + M4A |
| Video → **Extract Audio** | MP3, M4A, WAV, AIF, AIFF, AAC, OGG, WMA |
| **PDF** | PNG, JPG, TXT |
| **Any text file** | TXT |
| **CSV** | JSON, XML, HTML, MD |
| **JSON** | CSV, XML |
| **XML** | JSON |
| **INI, CFG, CONF** | JSON, XML |
| **JAR** | A folder of decompiled `.java` sources |
| **TTF, OTF, WOFF, WOFF2** | Any other format in this row |
| **TTC, OTC** | The other collection format, or the individual fonts with **Split** |
| Several fonts → **Combine** | TTC, OTC |
| **Folder** | ZIP, 7z, TAR, tar.gz archive of the folder |
| Text encodings | UTF-8, UTF-8 (BOM), UTF-16, Shift_JIS |
| Line endings | CRLF (Windows), LF (Unix) |

## Preview

Turn on the preview pane in File Explorer and select a file to see it without opening it.

| | |
| --- | --- |
| **Source code and text** | Syntax highlighting in a read-only editor |
| **HTML** | Switch between the source and the rendered page |
| **Markdown** | Rendered output or the source |
| **SVG** | Shown as an image, so its scripts never run |
| **PDF** | Every page, with selectable text |
| **Fonts** | TTF, OTF, TTC, OTC, WOFF and WOFF2, shown with your own sample text |
| **Video and audio** | Played in the pane. Formats the browser cannot play can be converted with one click |

Flect replaces original Windows preview. You choose what it controles under **Preview** in the settings.

If the contents do not match the extension, the pane will warn. A `.txt` that is really an executable is flagged and not displayed.

<details>
<summary>Security policy for Preview</summary>

**Flect never runs scripts in HTML files that came from the Internet.** 

Selecting a file should not be enough to run a stranger's code, and an HTML page can also leak your Windows sign-in hash just by referencing a remote file. Those files open in a restricted mode: no scripts, no external content, no other files from the same folder. You can read the source and view the page as static HTML, and that is all.

Explorer decides whether a file from the Internet can be previewed at all. Recent Windows 11 updates let a preview handler take on files from the Internet, and Flect does so for every type except HTML, because those files open in the restricted mode above. HTML files from the Internet still go through the Windows check, the same as the built-in HTML preview. When Windows blocks a file, you see the Windows message and Flect does not try to get around it.

This needs a change Microsoft is rolling out gradually on Windows 11. If files from the Internet still show the Windows warning, turn on **Get the latest updates as soon as they're available** in Settings > Windows Update. It may take a while to arrive.

For files on your own PC, HTML shows its source first. Rendering, running scripts and allowing network access each take a click.

Everything is parsed inside the Chromium sandbox of the WebView2 Runtime in a low-integrity process, with network access disabled. FFmpeg is the one exception: it runs only when you ask for a conversion, with reduced rights, and only for files whose contents match a known format. Files from the Internet are never converted.

</details>

## Settings

Open **Flect** from the Start menu.

- **General** - Theme, language (English / 日本語 / 简体中文), when the progress window closes by itself, and a checkbox for every context-menu entry so you can hide the ones you never use.
- **Folder** - Duplicate matching rules, whether deletions use the Recycle Bin, folders to skip while scanning, rename defaults, what counts as an "empty" folder, and the archive format used by folder compression (ZIP / 7z / TAR / tar.gz).
- **Video** - Codec, hardware acceleration (NVENC / Quick Sync / AMF), whether to favour speed or quality, GIF export settings, thumbnail format (PNG / JPG), JPG quality and maximum width, the rotation fill colour, and the subtitle model, device, language and output format.
- **Image** - WebP fallback for compression, WebP and AVIF quality, the colour Remove Background keys out, and exactly which metadata gets stripped.
- **Text** - What to do with characters Shift_JIS cannot represent, and JSON key-sorting rules.
- **Font** - WOFF2 compression level (Fast by default), the format and file names used by Split, and the font order used by Combine.
- **OCR** - Recognition language, where the text goes, and the output encoding.
- **Output** - Define where the processed files should go. For each features with new file generation, you can determine the path that output files directory. Both relative and absolute path are supported.
- **Preview** - Which file types Flect previews, previewers from other apps to replace, the code font, the sample text for font files, and trusted folders.
- **Routines** - Chain operations into routines, choose the file types each one applies to, and name them when there are several.

The menu presets (like `50%`, `10 MB`, `45°` entries) are editable here too.

---

## Requirements

| | |
| --- | --- |
| **Windows** | 64-bit Windows 11 or Windows 10 |
| **.NET 10 Desktop Runtime** | Required. Setup checks for it and offers the download if it is missing. |
| **Microsoft Edge WebView2 Runtime** | Only for the Preview. Included with Windows 11, and the pane tells you if it is missing. |
| **HEVC Video Extensions** | Only to *write* `.heic` files. Reading HEIC works without it. From the Microsoft Store. |
| **Java (JDK or JRE)** | Only to decompile `.jar` files. |
| **Windows language pack** | Only for OCR, and only for the language you want to read. Flect's settings can open the installer for you. |
| **Python 3.10+** | Only for the AI features (Remove Background, Subtitles). Flect creates a private environment on first use. Install from python.org or the Microsoft Store. |

Everything else - the image, video, PDF and decompiler engines - ships inside the installer. The AI features fetch their engine and model over the internet the first time you use them, and nothing is ever uploaded anywhere; every operation runs on your PC.

---

## FAQ

<details>
<summary><b>Can I get Flect into the first right-click menu?</b></summary>

Yes, developers can install the [Windows 11 Extension](#better-windows-11-context-menu) to add Flect to the modern menu. It is separate from the standard installer.

As an easier way, by switching Windows 11 back to the classic context menu. It affects every app - though most people find the classic menu more useful anyway.

Open Terminal or Command Prompt and run:

```powershell
reg add "HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32" /f /ve
taskkill /f /im explorer.exe
start explorer.exe
```

To getthe Windows 11 menu back:

```powershell
reg delete "HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" /f
taskkill /f /im explorer.exe
start explorer.exe
```

Both restart Explorer, so your open Explorer windows will close. Nothing else is affected, and the change is per-user - no administrator rights needed.
</details>
　
<details>
<summary><b>Subtitles need Python and download a model?</b></summary>

Yes - subtitles run on an AI model (Whisper by OpenAI) that Flect cannot ship inside the installer. Both are one-off:

- **Python 3.10+**: the first time you add subtitles, Flect creates a private Python environment under `%LOCALAPPDATA%\Flect\env` and installs faster-whisper into it. The **Remove Background** AI feature shares that environment.
- **The model** is downloaded once from Hugging Face into `%LOCALAPPDATA%\Flect\models`. The default *Small* model is about 480 MB; *Base* ~145 MB, *Medium* ~1.5 GB and *Large v3* ~3 GB. Pick the size in **Video → Subtitles**.
- Nothing is uploaded. The audio never leaves your PC - transcription happens locally, and an NVIDIA GPU is used automatically when one is available (CUDA libraries are installed into the same environment).
</details>
　
<details>
<summary><b>Where will the converted files go?</b></summary>

Right next to the original, in the same folder. Originals are never modified or deleted. If the name is taken, Flect adds suffixes like `(2)`, `(3)`.
</details>
　
<details>
<summary><b>Can I undo a deletion?</b></summary>

Yes - Remove Duplicate and Remove Empty move files to the Recycle Bin by default, so you can restore them. How ever if you switch deletion mode to permanent in the settings, you cannot.
</details>
　
<details>
<summary><b>Why did "to HEIC" fail?</b></summary>

Writing HEIC needs the **HEVC Video Extensions** from the Microsoft Store, which Flect cannot bundle.

There is no free-to-use HEIC *encoder* to ship. Windows does have an encoder inside the HEVC Video Extensions, so Flect routes `to HEIC` there through WIC and leaves everything else to ImageMagick.

Reading HEIC works on any machine.
</details>
　
<details>
<summary><b>OCR says there is no recognizer for my language</b></summary>

Flect uses the text recognition built into Windows, which can only read languages whose recognizer is installed on your PC. Open Flect's settings → **OCR** to see what is installed and to add a language. Language packs are little bit heavy and the installer asks for administrator rights.
</details>
　
<details>
<summary><b>How does compressing to a target size work?</b></summary>

For video, Flect works down a ladder and stops at the first rung that gets under your target: repackage the streams, re-encode only the audio, then re-encode the picture - and after that, correct the bitrate using the size the first attempt actually produced and try once more.

The menu deliberately stays short. The depth lives in the settings instead: codec, hardware acceleration, and whether compression is allowed to trade resolution or frame rate for size. For more detailed control, consider using [Compressor](https://compressor-v1.vercel.app).

Video compression stages through a hidden scratch directory next to the destination, so a partial file never appears - the output shows up only once it is complete.
</details>
　
<details>
<summary><b>My trimmed clip starts a bit earlier than I marked</b></summary>

That is the price of not re-encoding. Video is stored in chunks that begin with a keyframe, and the frames after one cannot be decoded without it - so a cut that copies the streams has to begin at the keyframe before your mark, which can be a few seconds early. Everything you asked for is there; there is just a little extra in front, and the file is finished the moment you click.

If you need the cut exactly where you put it, open Flect's settings → **Video → Trim** and choose to land on the exact frame. That re-encodes the clip, so it takes as long as any other encode and loses a little quality.

Trim only appears when you have selected a single video or a single audio file - one start and end cannot mean the same thing across clips of different lengths. Audio uses the same accuracy setting as video.
</details>
　
<details>
<summary><b>Why did Explorer restart when I installed?</b></summary>

Explorer loads the menu handler into itself and holds onto it. Installing over a version that has already been used therefore needs Explorer to let go first. Setup does that on its own, and only when the file is genuinely locked.
</details>
　
<details>
<summary><b>The menu has more entries than I need</b></summary>

Open Flect from the Start menu, go to **General → Context menu items**, and untick anything you do not want. Unchecked entries disappear from the Explorer menu entirely.
</details>
　
<details>
<summary><b>Where are my settings stored?</b></summary>

In `%APPDATA%\Flect\settings.json`. The handful of values the Explorer menu itself needs are mirrored to `HKCU\Software\Flect`.

**Reset settings** in the app clears both of those, and nothing else - the shell registration and the learned encoder results stay put.
</details>
　
<details>
<summary><b>How do I uninstall?</b></summary>

Through **Settings › Apps › Installed apps** in Windows, like any other program. Files you have already produced are left alone.
</details>
　
<details>
<summary><b>My antivirus flags Flect as a virus</b></summary>

Flect's installer and executables are not code-signed, so Windows SmartScreen and some antivirus products may warn about them or quarantine them as unknown software. This is a false positive caused by the missing signature, not by anything Flect does. An installer that bundles tools such as ffmpeg is also more likely to trip heuristic detection.

Flect is distributed only through GitHub Releases and the official site (flect.konayuki.xyz). Each release publishes the SHA-256 of its files, so you can compare it with your download to confirm it has not been altered. If the hashes match, choose **More info** and then **Run anyway** on the warning, or add Flect's install folder to your antivirus exclusions. You do not need to turn off your antivirus.
</details>
　
<details>
<summary><b>Known limitations</b></summary>

- WebM can only hold VP9 or AV1. While WebM is the chosen container, H.264 and H.265 are swapped for VP9 and the audio is encoded as Opus. **Auto** saves VP9 as `.webm` and every other codec as `.mp4`.
- MOV cannot hold VP9 or AV1, so resizing, rotating or converting a `.mov` with either codec selected writes H.264 instead.
- Hardware acceleration is offered only after Flect confirms your GPU can actually encode. It checks the first time you open the settings, and rechecks if you change graphics card or driver. If an encode fails on the GPU anyway, it finishes on the CPU instead.
</details>

---

## For development

### Build

```powershell
.\scripts\fetch.ps1          # Downloads dependencies
.\scripts\build.ps1          # Compiles both halves
.\scripts\package.ps1        # Wraps installer
```

- If blocked, insert `powershell -ExecutionPolicy RemoteSigned -File ` at the top of the command.
- `scripts\package.ps1` needs Inno Setup (`winget install JRSoftware.InnoSetup`).

Flect is two halves: C++ shell extension (`src/Shell`) to render the menu inside Explorer, and a .NET worker (`src/App`) that does the actual processes and manages settings. The menu is a classic `IContextMenu` handler, which is why Windows 11 files it under "Show more options".

### Better Windows 11 context menu

`src/Shell/Modern` adds **Flect** directly to Windows 11's initial right-click menu through `IExplorerCommand` and a sparse MSIX package. It reuses the existing file classification, menu labels, hidden-item settings, presets, and worker commands. The classic handler stays available.

Windows supports only one level of `IExplorerCommand` subcommands. The modern Flect submenu therefore lists operations such as **Resize** and **Convert**; selecting one opens its format or preset choices in a small native popup. Operations without choices start the existing worker immediately. File inspection is deferred from Explorer's synchronous UI path, and the popup and worker run in separate processes.

To build and try the optional extension, install normal Flect first and use an x64 Windows 11 machine with Visual Studio C++ build tools and a Windows SDK:

```powershell
.\scripts\modern\test.ps1                 # Build and test COM contracts
.\scripts\modern\package.ps1              # Create and sign the sparse package locally
.\scripts\modern\register-elevated.ps1    # Request UAC, trust the local signer, and register
```

The local packaging script creates a non-exportable code-signing key in `CurrentUser\My` and exports only the public certificate to the ignored `build\modern` directory. Registration adds that certificate to `LocalMachine\TrustedPeople`, so it requires administrator approval. The add-on binaries live in `%LOCALAPPDATA%\FlectModernMenu`, separate from the existing Flect installation. Explorer may need to be reopened or the user signed out and back in after registration. An add-on update that finds its DLL still loaded also requires signing out before retrying.

This is an opt-in development package; the normal installer and release signing workflow are unchanged. A distributable release should use the project's production signing identity rather than sharing the locally generated development certificate.

```powershell
.\scripts\modern\test.ps1 -InvokeWorker -Packaged       # Also test installed COM activation and JSON formatting
.\scripts\modern\uninstall.ps1                          # Remove the modern menu only
.\scripts\modern\uninstall.ps1 -RemoveLocalCertificate  # Also remove its machine trust entry (UAC)
```

The default smoke tests run without an installed worker or elevated permissions and are included in CI. They cover Unicode paths, multiple selection, unsupported and mixed selections, folders, submenu enumeration, COM lifetime, and packaged activation when requested. Uninstalling the add-on preserves the original Flect installation and its settings.

### Dependencies

| Purpose | Component | Comes from |
| --- | --- | --- |
| Runtime | .NET 10 Desktop Runtime | Setup automatically checks |
| Images | Magick.​NET (ImageMagick) | NuGet |
| Video | ffmpeg / ffprobe | `scripts\fetch.ps1` |
| Archives | 7-Zip (7za.exe + 7z.exe) | `scripts\fetch.ps1` |
| PDF | PDFtoImage / PDFium / PdfPig | NuGet |
| Hashing | System.IO.Hashing | NuGet |
| Encoding detection | UTF.Unknown | NuGet |
| Decompile `.jar` | cfr.jar | `scripts\fetch.ps1` |
| Decompile prerequisite | JDK / JRE | Installed by the user |
| Write HEIC | Windows HEVC Video Extensions | Installed by the user |
| Subtitles | faster-whisper | Installed at the first use |

---

## Privacy policy

Flect does not collect telemetry, usage data or personal information, and it never uploads the files you work on. It connects to other networked systems only in these cases.

- **Auto update** - While **Enable auto update** is on in **Settings > General** (on by default), Flect asks GitHub for the latest release when you sign in to Windows, and downloads the new Setup from GitHub Releases. The [GitHub General Privacy Statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) applies.
- **AI features** - The first time you use Remove Background or Subtitles, Flect installs their Python packages from the [Python Package Index](https://pypi.org) ([Privacy Notice](https://policies.python.org/pypi.org/Privacy-Notice/)). Remove Background downloads its model from GitHub, and Subtitles downloads its model from [Hugging Face](https://hf.co) ([Privacy Policy](https://huggingface.co/privacy)).
- **Preview** - An HTML file on your PC reaches the network only after you allow it in the preview pane.
- **Language pack** - When you ask Flect to install an OCR language, Windows downloads the language pack.

---

## License

Flect is licensed under the [Apache License 2.0](LICENSE).

If you reuse, redistribute, or incorporate source code from Flect into another project, you must:

- Preserve all existing copyright, license, and attribution notices, as required by the Apache License 2.0.
- Include appropriate attribution to the original author, [**Konayukiw**](https://github.com/Konayukiw), in your project's `README.md`, `NOTICE`, `NOTICES`, `THIRD-PARTY-NOTICE`, `THIRD-PARTY-NOTICES` or `LICENSE` file.
- Include a copy of the Apache License 2.0 and comply with its applicable terms.

Suggested attribution:

> Portions of this project are derived from [Flect](https://flect.konayuki.xyz), originally created by @Konayukiw.

This attribution requirement applies to projects incorporating Flect's source code, not projects that merely use Flect as an end-user application.

It bundles third-party components under their own licences including ImageMagick, FFmpeg (GPLv3), PDFium, 7-Zip (LGPL) and CFR. Every component, its licence and the full licence text are listed in [NOTICES](/NOTICES.md).
