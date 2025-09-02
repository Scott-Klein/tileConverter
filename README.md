# tileConverter (WinForms)

A Windows Forms tool to convert Westwood TMP tiles to PNG using a selected PAL palette.

## Requirements

- .NET SDK 8.0 (or change TargetFramework in `tileConverter.csproj` to `net6.0-windows`)
- Windows OS (uses WinForms and System.Drawing)

## Build

```bash
# build
dotnet build tileConverter.csproj -c Debug

# run
dotnet run --project tileConverter.csproj
```

## Debug

- Press F5 in VS Code to build and debug with the ".NET Launch (tileConverter)" configuration.

Notes:

- If only .NET 6 is installed, change `TargetFramework` to `net6.0-windows` and update `launch.json` program path accordingly.
