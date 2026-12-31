# WWE 2K19 PacSlotter

[![CI](https://github.com/Console-Modding-Arena/WWE2K19-PacSlotter/actions/workflows/ci.yml/badge.svg)](https://github.com/Console-Modding-Arena/WWE2K19-PacSlotter/actions/workflows/ci.yml)

Put any WWE 2K19 character mod `.pac` into any slot. Drop the pac on `PacSlotter.exe`, type the slot, attire and ring/entrance, and you get `ch<id>.pac` next to the exe. It's the same conversion as the character import in Custom Character Tools (CCT) 2019, as a small standalone tool.

**[Download](https://github.com/Console-Modding-Arena/WWE2K19-PacSlotter/releases/latest)** · **[Step-by-step guide with screenshots](docs/GUIDE.md)**

## What it does to the file

For a normal 2K19 pac (`EPK8` header) it copies the file and rewrites only the 5-digit character ID stored at offset `0x80F` (and every following 16-byte entry that holds an ID, like CCT). For an `HSPC` pac it first rebuilds it into an `EPK8` character pac the way CCT does. The file name and ID are `slot (100-999)` + `attire - 1` + `2` (ring) or `4` (entrance).

## Build from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet test
dotnet publish src/PacSlotter -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -o dist
```

## CI

Every push and pull request runs the unit tests on Linux and Windows, builds the Windows exe, and runs that exe end to end on a Windows runner (`scripts/smoke-test.ps1`). Pushing a `v*` tag publishes a release only when all of that passes. Running the **CI** workflow by hand (Actions → CI → Run workflow) also retakes the guide screenshots on a Windows runner and commits them to `docs/img`.

## License

MIT. Not affiliated with 2K, WWE or the CCT author.
