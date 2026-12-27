# Nanavar  ·  نان‌آور

[Website](https://github.avestura.dev/nanavar/) · [وب‌سایت فارسی](https://github.avestura.dev/nanavar/fa/) · [Latest release](https://github.com/avestura/nanavar/releases/latest)

Nanavar is an MIT-licensed C# download manager for Windows 11 x64. It runs [Microsoft FastDownload](https://github.com/microsoft/FastDownload) inside the app. The interface supports English, Persian, right-to-left layout and Windows light and dark themes.

![Nanavar on Windows with sample downloads, queues and tags](docs/images/nanavar.png)

<details>
<summary>نمای فارسی در حالت تیره · Dark theme in Persian</summary>

![صفحهٔ دانلودهای نان‌آور با چیدمان راست به چپ](docs/images/nanavar-fa.png)

</details>

## Get started

[Download the Windows installer](https://github.com/avestura/nanavar/releases/latest/download/Nanavar-Setup-win-x64.msi) · [Download the portable EXE](https://github.com/avestura/nanavar/releases/latest/download/Nanavar-portable-win-x64.exe) · [All releases and checksums](https://github.com/avestura/nanavar/releases)

| Package | How to run | Library location |
| --- | --- | --- |
| `Nanavar-Setup-win-x64.msi` | Run the installer, then open Nanavar from Start | Your local application data folder under Nanavar |
| `Nanavar-win-x64.zip` | Extract the whole ZIP and open `Nanavar.exe` | Your local application data folder under Nanavar |
| `Nanavar-portable-win-x64.exe` | Put the single executable in a writable folder and open it | `Nanavar.Data` beside the executable |

All packages include the .NET runtime. The installer targets all users and requires administrator permission. Windows protects the saved library with your account. The portable executable can move between PCs. The protected library and partial downloads depend on the original account and paths.

1. Press **Ctrl+N** to enter a link or **Ctrl+V** to review clipboard links. Drop plain-text URLs on the window to prepare a batch.
2. Select a folder, a queue and optional comma-separated tags. Use **Schedule for later** to choose a local start time.
3. Select **Add to queue**. The default queue runs three files at a time. Each file starts with up to eight connections. Settings caps all queues at six simultaneous transfers by default.
4. Use a row's pause or resume button. Click the row for details. Right-click it or select **…** to edit tags, move an idle transfer, change its schedule, or export a FastDownload archive manifest.

The progress bar advances as data arrives. The speed estimate uses the last three seconds of network traffic. Pausing shows the amount already written to disk that can be reused on resume.

Keep Nanavar open for scheduled transfers. If you close it, due jobs in running queues start at the next launch. Active jobs pause on close. Partial download reuse requires an unchanged file and an origin validator. Servers that ignore ranges use a single stream and restart on resume. Uploads restart on retry.

## Advanced transfers

- **Performance** controls connections, segment size, bandwidth and timeouts. Direct writes and sparse allocation are on by default. Keep zero skipping off when the output must be a dense mountable VHD.
- **Disk & integrity** controls writers, decompression, zero skipping and duplicate blocks. Import a FastDownload JSON manifest to verify a particular archive before writing.
- **Network** accepts a per-download proxy and an optional Azure Blob semaphore folder. **Peer sharing** adds a chunk server on a trusted network. Review the [transfer guide](docs/workstreams/transfers.md) before enabling it.
- **Upload** sends a file to Azure Block Blob Storage. Choose raw bytes or a block archive with compression, hashes and optional sparse handling.
- **Settings** includes language, appearance, download folder, global limits, proxy defaults and GitHub update checks. Installing updates is a manual step.

## Build and test

Use Windows x64, the .NET 10 SDK, the .NET 8 ASP.NET Core runtime for upstream tests and PowerShell 7. The first restore reads NuGet.org and Microsoft's public BuildXL feeds. Run commands from the repository root.

```powershell
dotnet run --project desktop/Nanavar/Nanavar.csproj
dotnet test tests/FastDownload.Tests.csproj
./build/publish-nanavar.ps1
$env:NANAVAR_TEST_EXE = (Resolve-Path artifacts/release/Nanavar-portable-win-x64.exe).Path
dotnet test desktop/Nanavar.Tests/Nanavar.Tests.csproj -c Release
```

The publish script restores WiX into a temporary build directory and writes the three packages and SHA-256 files to `artifacts/release`. The two packaged-app tests require `NANAVAR_TEST_EXE` and `NANAVAR_INSTALLED_EXE` respectively. Set the latter to the installed desktop executable to run both checks. CI sets both. See [architecture decisions and workstreams](docs/README.md), [contributing](CONTRIBUTING.md) and the [upstream CLI reference](docs/fastdownload-cli.md).
