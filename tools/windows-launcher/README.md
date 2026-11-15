# Windows Korean launcher

This fork-side companion launches the five separately built Korean desktop apps and checks the official Storytold GitHub releases. The application opens before the release request. Each app automatically checks at most once per day and prompts once per newer stable version. The optional `--check` shortcut reports all five versions on demand.

The updater never downloads or installs a release. Update the baseline versions in `Launcher.cs` when replacing the Korean builds. Keep the portable data folders and notices alongside the executables.

Build on Windows with .NET Framework 4.8:

```powershell
.\Build.ps1 -OutputPath 'C:\path\to\ArtCraft\Korean-Localization\Craft-Korean.exe'
```

Place the executable in a directory one level below the shared ArtCraft root. It expects the app binaries at `../<app>/dist/korean/<app>.exe`. Create shortcuts passing the app name, such as `PdfCraft`, or `--check`. No credentials are used. The only network requests are to the public GitHub release endpoints. Release-check state is stored under the user's local app data.
