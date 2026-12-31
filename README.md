# ToF Fishing Bot

A fishing assistant for *Tower of Fantasy* on Windows x64. Draw one rectangle around the fishing gauges. The bot finds the bottom of each arc, both ends of the track, and the orange target.

[**Download the latest Windows release**](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest) · [Watch the 19-second demo](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest/download/demo.mp4)

![Drawing a rectangle around both gauges automatically places markers on the fish, target, and fishing line.](docs/media/selection.gif)

## Your first catch

<img src="docs/media/app.png" width="270" align="right" alt="Setup window showing the saved fishing area and the Q, D, and &amp; / 1 key bindings">

The app uses French labels. The instructions below refer to the icons and button positions shown in the screenshot.

1. Open [Releases](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest) and download the file ending in `win-x64.zip`. Extract the entire archive and run `ToF_Fishing_Bot.exe`. The ZIP includes the .NET 10 runtime.
2. To practice without the game, click the eye icon in the fishing area panel. The sample image lets you try automatic detection without changing your saved settings.
3. Run the game in windowed mode on your primary monitor. Cast your line manually. When both arcs and the orange target appear, click the camera button in the bot. You have three seconds to switch back to the game.
4. On the frozen image, draw a rectangle around both arcs and the full track. Check that the fish and line markers sit at the bottom of their respective arcs. Drag a marker to move it or use the arrow keys for fine adjustments. If detection fails, click the pencil button to place the markers manually.
5. Save the area with the checkmark button. Check the key bindings, then click the green play button. If the gauges have disappeared, cast again in the game.

<br clear="right">

## Tracking and automatic recasting

![The compact window tracks the cursor as it moves along the bar, then the game displays the catch.](docs/media/fishing.gif)

The bot switches to a compact window during a session. The white line shows the cursor, and the orange band shows where the bot tries to keep it. Click the pin icon to keep the window on top. Leave the gauges and the center of the game window visible.

After reeling in a fish, the bot looks for the circular catch display and the prompt to click anywhere to close it. It clicks once, then waits for the result to disappear before casting again. If the result stays on screen, close it manually. To disable automatic recasting, open settings with the gear icon and clear the checkbox below the key bindings.

## Key bindings and settings

At the start of each session, the bot reads the most recently modified nonempty `Input.ini` from your local game profiles. It uses the `MoveRight` axis to identify both movement keys. If the profile has no explicit reel-in binding, the bot suggests the `WeaponSkill` key. Check it against the key shown below the reel-in button in the game.

To change a binding, open settings and clear the checkbox that mentions `Input.ini`. Click the action you want to change, press the new key, and save with the checkmark button.

The bot stores your markers and preferences in `settings.json`. If you enable Discord notifications, this file also contains your webhook URL. Keep it private.

## Troubleshooting

| Problem | What to check |
| --- | --- |
| The bot reports a permissions mismatch or Windows rejects a command | Run both the game and the bot with standard permissions when possible. If the game requires administrator privileges, the bot needs the same privileges. In our tests, switching to windowed mode alone did not resolve the rejected commands. |
| The capture is black or the markers are out of place | Use windowed mode on your primary monitor. Select the area again after moving the game window or changing the resolution. Exclusive fullscreen remains untested. |
| The bot stops moving the cursor | Check the sampled colors at the bottom of both arcs. The bot releases the movement keys if it loses sight of the target or cursor. |
| The catch result stays on screen | Check that automatic recasting is enabled. Keep the center of the game window and the prompt at the bottom visible. |

The log button at the bottom of the window opens `%LOCALAPPDATA%\ToF_Fishing_Bot\Logs`. Each session log records commands and state changes. The bot samples cursor and target positions once per second. Logs contain no screenshots.

Check the game's rules before using automation.

## Building from source

On Windows, install the .NET 10 SDK and open PowerShell in the repository root. Run the tests, then start the app.

```powershell
dotnet run --project Checks -c Release
dotnet run --project ToF_Fishing_Bot -c Release
```

To build a self-contained package, run `./scripts/package.ps1` in PowerShell 7. The script runs the tests and writes the ZIP and its SHA-256 checksum to `artifacts`.

To publish a release, update `Version` in `ToF_Fishing_Bot.csproj` and the release notes in [RELEASE.md](RELEASE.md). Push the matching tag, such as `v3.0.0`. The [GitHub Actions workflow](.github/workflows/release.yml) checks the version and publishes the files if the tests pass.

## Credits

This fork builds on [Michael David Pascual's ToF Fishing Bot](https://github.com/mdnpascual/ToF-Fishing-Bot), released under the [MIT License](LICENSE.txt).
