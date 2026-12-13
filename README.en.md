<img src="docs/images/app-icon.png" width="96" alt="Open Sekai Atlas icon" />

# Open Sekai Atlas

[简体中文](README.md) · **English** · [日本語](README.ja.md)

Open Sekai Atlas is an open-source falling-note rhythm game built around community-made charts. Search for charts, preview them and download them in the game, or import your own chart packages. Charts in your library play offline. It runs on Android and iOS / iPadOS, every feature is free, and there are no ads or memberships.

The project is a large rework and extension of the upstream [cubeww/OpenSekai](https://github.com/cubeww/OpenSekai).

**Current version 1.1.5** · [Download (Android / iOS)](https://github.com/Whirlw/opensekai-atlas/releases) · [How to play a chart](docs/guides/play-a-chart.md)

The interface is available in English and Japanese. Most of the linked documents are written in Chinese.

## Features

### Modern interface

A dark, flat interface whose accent colour and glow follow the cover in front of you. Home, Library, Servers, Results and the Shop share one set of cards and buttons; paging, expanding and pressing all have short, springy motion, and the splash, results, course certification and achievement unlocks each have their own animation. The shop's 12 themes change the colours and card shapes. [UI style guide](docs/reference/ui-style-guide.md)

<img src="docs/images/promo/en/ui.webp" width="640" alt="The new interface: library, servers, shop, settings and more" />

### Find charts in the game

Add a Sonolus server to browse its featured sections, search by keyword or with advanced filters, and open a chart's page to preview it, read comments and see its leaderboards, then download it, update it or play it right away. A chart you have not downloaded can be played once and saved to your library afterwards. Chart download websites can be added too. [Using servers](docs/guides/server-chart-downloads.md)

<img src="docs/images/promo/en/servers.webp" width="640" alt="Add a Sonolus server, browse community charts, preview, download or play" />

### Native support for Next SEKAI-family charts

The game plays Open Sekai chart packages and Next SEKAI, Next RUSH and NextRUSH+ charts. Charts from the official Next SEKAI server can be played directly or downloaded to your library. The built-in engine supports speed changes, curved holds, colored guide lines, down flicks and damage notes. Charts with dynamic stages or non-zero note heights that pass the compatibility check go to the Next SEKAI engine by default. [Playing and downloading from servers](docs/guides/server-chart-downloads.md) · [NextRUSH+ compatibility](docs/architecture/next-rush-compatibility.md) · [Chart package format](docs/architecture/chart-package.md)

<img src="docs/images/promo/en/charts.webp" width="640" alt="Next SEKAI-family charts: colored guide lines, down flicks, damage notes" />

### Resource packs and feel

Import resource packs and replace notes, hit effects, judgments, lanes, HUD, sounds and backgrounds by category, mixing packs as you like. Adjust note speed, judgment offset, simultaneous-note lines, 2D MV brightness, and music and effect volumes. The frame rate can follow the screen or be set to 90, 120, 144, 165, 185 or 240 FPS, depending on the device; ProMotion iPhones and iPads run at 120 Hz. [Resource pack screen](docs/architecture/resource-pack-screen.md) · [Settings](docs/reference/live-settings.md)

<img src="docs/images/promo/en/skins.webp" width="640" alt="Resource packs: notes, hit effects, judgments and backgrounds" />

### Ranking Score and achievements

Results show your score, rank, max combo and judgment breakdown. Scores you play by hand are kept on the device; your best 30 charts add up to a Ranking Score, shown with a tier badge for each band. Playing also unlocks achievements, medals and avatars. [Achievement rules](docs/reference/achievement-rules.md)

<img src="docs/images/promo/en/ranking.webp" width="640" alt="ALL PERFECT results, Ranking Score tiers and achievements" />

### Courses

Put several charts and pass conditions together as a course, play them in a row, and earn its course medal when you pass. A course can be copied as a short text to share; anyone who pastes it can save it. When you switch back to the game after copying a course, the game asks whether to import it.

<img src="docs/images/promo/en/dan.webp" width="640" alt="Make and share your own courses" />

### More

- **Manual play and autoplay.** Take on taps, holds, flicks and friction notes by hand, or watch the whole chart play itself in auto mode. You can pause, resume or restart during play.
- **Clip practice.** Cut out a section of a chart and drill it over a sequence of speeds.
- **Shop.** Trade the coins you earn by playing for avatars, themes and dynamic backgrounds.
- **Manage your library.** Import, export or delete chart packages, sort by title, level or last modified, and switch between grid and list views. The library remembers its sort, grouping and view. It reads Open Sekai chart packages (`.oskp`, or a `.zip` in that format); the desktop editor can also import a folder.
- **Request Ranked charts.** Charts on other Sonolus servers can be put forward for the Ranked list with an issue in this repository. Once approved they become Ranked in the next version and count toward your Ranking Score. [Request Ranked](CONTRIBUTING.md#申请-ranked)
- **Custom course medals.** Ask for a specially drawn medal for a course you have finalised; once approved it ships in the next version. [Special course medals](CONTRIBUTING.md#段位特殊奖牌)
- **Resource pack editor.** Make and edit resource packs in the browser, previewing notes, judgment text and hit effects while a chart plays, then export a ZIP to import into the game. [Use it online](https://opensekai-skin-editor.pages.dev/) · [Source](https://github.com/Whirlw/opensekai-skin-editor)

## Getting started

1. Download the package for your platform from [GitHub Releases](https://github.com/Whirlw/opensekai-atlas/releases).
   - **Android**: install `OpenSekaiAtlas-v<version>.apk` directly. It is built for ARM64 devices on Android 8.0 (API 26) or later.
   - **iOS / iPadOS**: download `OpenSekaiAtlas-v<version>-unsigned.ipa`; it needs iOS 16.0 or later. The game is not on the App Store and the ipa is unsigned: sign and install it with your own Apple ID through Sideloadly, AltStore or SideStore (a free account has to re-sign every 7 days). Devices that support TrollStore can install it directly. [iOS installation](docs/operations/ios-build.md#安装)
2. If you already have chart packages, open **Library** from the home screen and tap **Import** to pick a `.zip` or `.oskp` file. To find new charts, open **Servers** from the home screen, add the Sonolus server you use, and open a chart's page to download or play it. [Using servers](docs/guides/server-chart-downloads.md)
3. In the library, choose manual or auto play. On your first play you can adjust note speed and judgment offset in **Settings**.

## Running from source

Open the repository in **Unity 6000.7.0f1**, open `Assets/Game/Scenes/Library.unity` and press Play. [Setup and running](docs/getting-started/build-and-run.md) · [Android build](docs/operations/android-build.md) · [iOS build](docs/operations/ios-build.md) · [Developer docs](docs/README.md) · [Contributing and filing issues](CONTRIBUTING.md)

## License

The code is under the MIT License; Source Han Sans is under the SIL Open Font License 1.1. Art and audio distributed with the project are self-made or CC0, and third-party libraries and assets are distributed under their own licenses. Music, charts and covers in community chart packages follow their own terms. [MIT License](LICENSE) · [Asset provenance](docs/operations/asset-provenance.md)
