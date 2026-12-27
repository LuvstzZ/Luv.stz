# Luv.stz

**AlmondGlass** is a lightweight Windows desktop overlay project that places a translucent decorative background over supported ChatGPT/Codex client windows.

> Project status: source code is published. A required wallpaper asset (`Almond.png`) is not included yet, so the repository is not currently a complete ready-to-run release.

## Repository layout

```text
.
├── AlmondGlass/
│   └── AlmondGlass.cs
├── .gitignore
├── LICENSE
└── README.md
```

## Features

- Targets Windows 11 x64.
- Uses a layered, click-through window for the decorative overlay.
- Provides a system-tray menu to adjust opacity, pause/resume, open the application folder, or exit.
- Stores the selected opacity level in `level.txt` beside the executable.
- The source comments describe the intended scope: it checks supported ChatGPT/Codex application windows and does not intentionally capture screen contents, read chat text, install keyboard hooks, or use network access.

## Requirements

- Windows 11, 64-bit.
- .NET Framework 4.8 compiler tools (`csc.exe`).
- A wallpaper image named **`Almond.png`**, placed in the same folder as the built executable.

The source expects the wallpaper to be available at runtime through `Almond.png`. The image is not currently included in this repository. Use an image that you own or are permitted to redistribute.

## Build

Open **64-bit Developer Command Prompt for Visual Studio** (or a command prompt where the .NET Framework 4.8 compiler is available), then run:

```bat
cd AlmondGlass
csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:AlmondGlass.exe AlmondGlass.cs
```

Copy your permitted `Almond.png` into the same directory as `AlmondGlass.exe`, then run the executable.

You can also run the built program's in-memory diagnostic checks with:

```bat
AlmondGlass.exe --check
```

The diagnostic mode also requires `Almond.png` beside the executable and writes its result to `test-result.txt`.

## Usage

1. Build the executable as described above.
2. Put `Almond.png` beside `AlmondGlass.exe`.
3. Start `AlmondGlass.exe`.
4. Use the flower icon in the Windows notification area (system tray) to change opacity, pause/resume, or exit.

The program is designed to run in the current session. Adding a shortcut to the Windows Startup folder is optional and is not done automatically.

## Limitations and safety notes

- This is a Windows-only project; it does not run on Android, iOS, or macOS.
- The repository currently contains the C# source only; it does not include a compiled executable or the required wallpaper image.
- Window detection relies on application/process and window metadata. Compatibility may change when the ChatGPT/Codex desktop applications are updated.
- The source has not been independently built or runtime-tested as part of this repository publication. Please test it in a non-critical environment before relying on it.
- Review the source and third-party asset licenses before redistribution.

## License

This project is distributed under the MIT License. See [LICENSE](LICENSE).
