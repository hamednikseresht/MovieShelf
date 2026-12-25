<div align="center">

<img src="docs/images/banner.png" alt="MovieShelf" width="100%">

### Turn a folder of movie files into a library you can search, sort and trust.

Posters · IMDb ratings · instant search · duplicate and quality checks · English and فارسی · works offline

[![Release](https://img.shields.io/github/v/release/hamednikseresht/MovieShelf?style=for-the-badge&color=ffbd1f)](https://github.com/hamednikseresht/MovieShelf/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/hamednikseresht/MovieShelf/total?style=for-the-badge&color=2ea44f)](https://github.com/hamednikseresht/MovieShelf/releases)
[![License](https://img.shields.io/github/license/hamednikseresht/MovieShelf?style=for-the-badge)](LICENSE)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=for-the-badge&logo=windows11&logoColor=white)
![macOS](https://img.shields.io/badge/macOS-Python-000000?style=for-the-badge&logo=apple&logoColor=white)
![Linux](https://img.shields.io/badge/Linux-Python-FCC624?style=for-the-badge&logo=linux&logoColor=black)

**[⬇️ Download for Windows](https://github.com/hamednikseresht/MovieShelf/releases/latest)** ·
**[🐍 macOS / Linux guide](docs/PYTHON-OTHER-PLATFORMS.md)** ·
**[📖 Full guide](docs/GUIDE.md)** ·
**[💬 Ask a question](https://github.com/hamednikseresht/MovieShelf/issues)**

<img src="docs/images/demo.gif" alt="MovieShelf: browsing, searching, movie details, duplicates, renaming, statistics, Persian and dark theme" width="100%">

</div>

---

## 📸 A closer look

<table>
<tr>
<td width="50%"><img src="docs/images/screens/library.jpg" alt="Poster library with filters"><br><b>Your library</b>: posters, ratings, quality badges, filters</td>
<td width="50%"><img src="docs/images/screens/movie.jpg" alt="Movie details"><br><b>Movie details</b>: plot, cast, your stars and notes</td>
</tr>
<tr>
<td><img src="docs/images/screens/search.jpg" alt="Search by year and rating"><br><b>Search language</b>: <code>year:1920-1929 rating:&gt;8</code></td>
<td><img src="docs/images/screens/duplicates.jpg" alt="Duplicate movies"><br><b>Duplicates</b>: see which copy to keep</td>
</tr>
<tr>
<td><img src="docs/images/screens/rename.jpg" alt="Rename plan"><br><b>Rename</b>: preview old and new names, undo after</td>
<td><img src="docs/images/screens/statistics.jpg" alt="Statistics"><br><b>Statistics</b>: decades, genres, directors, quality</td>
</tr>
<tr>
<td><img src="docs/images/screens/persian.jpg" alt="Persian right-to-left layout"><br><b>فارسی</b>: full right-to-left layout</td>
<td><img src="docs/images/screens/dark.jpg" alt="Dark theme"><br><b>Dark theme</b></td>
</tr>
</table>

<sub>The screenshots use a sample library of classic films with public-domain posters from Wikimedia.</sub>

## ✨ What is MovieShelf?

You have a pile of movie files (or just a list of names). MovieShelf turns them into a **beautiful, searchable library** with posters, ratings, cast, quality info and more. It works **offline** after the first update, keeps your data **on your own PC**, never deletes your files, and renames them only when you ask.

> 🧠 **How it finds your movies:** point it at a **movie folder**, or **load a list** (a `.txt` or `.csv` with one name per line), or both. It matches every name against the IMDb dataset on your computer.

## 🚀 Pick your version

| | 🪟 **Windows app** (recommended) | 🐍 **Python app** (any platform) |
|---|---|---|
| **For** | Windows 10 (1809+) and Windows 11, 64-bit | Windows, macOS, Linux |
| **Install** | One setup file, a wizard, uninstaller included | `./run.sh` (macOS / Linux) or `Setup.bat` (Windows) |
| **Needs** | Nothing else | Python 3.9 or newer (set up for you) |
| **Look** | Native WinUI 3 window, very fast | Web page in its own window or your browser |
| **Same library?** | ✅ Both read the same data format | ✅ |
| **Get it** | [**MovieShelf-Setup-1.0.21.exe**](https://github.com/hamednikseresht/MovieShelf/releases/latest) | [**MovieShelf-Python-1.0.21.zip**](https://github.com/hamednikseresht/MovieShelf/releases/latest) or clone this repo |

## 🪟 Windows: install in 3 steps

1. ⬇️ Download **`MovieShelf-Setup-1.0.21.exe`** from the [latest release](https://github.com/hamednikseresht/MovieShelf/releases/latest).
2. ▶️ Run it and follow the wizard (English or فارسی). Windows may show a blue *SmartScreen* box: choose **More info → Run anyway** (the app is not code-signed, see [Security](#-security-and-privacy)).
3. 🎉 Start **MovieShelf** from the Start menu. On the first start, give it your **movie folder** and/or a **list file**, press **Start**, and wait 10 to 20 minutes while it downloads the IMDb data (about 2 GB, once).

📘 Step by step with pictures: [docs/INSTALL-WINDOWS.md](docs/INSTALL-WINDOWS.md)

<details>
<summary>🤫 Silent install (for IT or scripts)</summary>

```bat
MovieShelf-Setup-1.0.21.exe /S /D=C:\Tools /NODESKTOP
"C:\Tools\MovieShelf\uninstall.exe" /S
```
All options: [docs/INSTALL-WINDOWS.md](docs/INSTALL-WINDOWS.md#-silent-install).
</details>

## 🍎🐧 macOS and Linux: run the Python app

```bash
git clone https://github.com/hamednikseresht/MovieShelf.git
cd MovieShelf
chmod +x run.sh
./run.sh
```

The first run creates a private Python environment (no changes to your system Python) and opens MovieShelf in your browser. Full guide and troubleshooting: [docs/PYTHON-OTHER-PLATFORMS.md](docs/PYTHON-OTHER-PLATFORMS.md).

> ⚠️ I develop and test on Windows. The macOS and Linux scripts are written carefully but have had less testing, so please [open an issue](https://github.com/hamednikseresht/MovieShelf/issues) if something does not work.

## 🧰 Features

### 📚 Your library
- 🖼️ **Poster grid or table**, sorted by title, year, IMDb rating, votes, Rotten Tomatoes, Metacritic, runtime, date added, or your own stars
- 🎞️ **Movie window:** plot, tagline, directors, cast (click a name for a **person profile**), every file with its quality
- ⭐ **Favorite, Watched, your own rating and notes** on every movie
- 📺 **Series** have their own section
- 🧑‍🎤 **People profiles** with photo, bio and filmography (TMDB)
- 🗃️ **Separate lists:** keep several libraries (home, children, a friend's disk), each with its own movies and settings, and switch in a click or with Alt+1..9. The IMDb data, posters and everything fetched online (plots, scores, people, AI translations) are shared, so nothing is fetched twice
- 🖱️ **Right-click menu** on every movie: favorite, watched, rating, show in folder, fix match, copy the title or IMDb link, copy its files
- 🔤 **Titles in your language:** English, the original title, Persian or any language you translated titles into

### 🔎 Find anything, fast
- 🧠 **Search language:** `year:1990-1999 rating:>8 genre:comedy dir:nolan actor:pitt res:4k is:unwatched has:poster -horror "exact phrase"`
- 🎚️ **Filters** for status, genre, decade, rating, votes, resolution, source, audio, country, language
- 💾 **Saved views**, group-by, and **Watch next** suggestions
- 📦 **Copy movie files:** filter by year, director, actor, writer or rating, then copy those movies' files (whole folders, with subtitles) to another drive. Originals untouched, files already there skipped

### 📥 Getting movies in
- 📁 **Movie folders:** every movie in them is listed and goes away when its video does
- 📝 **Load list:** a `.txt` or `.csv` list, a folder of lists, or a folder of movies. You see **repeated, existing and similar names first**, then **add to the current list** or **start a new one** (old lists are moved aside, nothing is deleted)
- 🔍 **Check a list:** compare a list against your library: new, better, worse or already there

### 🧹 Keep it clean
- 🚩 **Problems window:** wrong matches, **duplicates**, low quality, name differs, year differs, no poster, empty folders, dubbed only, with one-click **Fix match**
- ✏️ **Rename:** tidy names for your files, subtitles and folders with your own pattern, for example `{title} ({year}) [{res} {src}]`. Rename all movies, one folder or the movies you picked, after a preview, with Undo; or save a script and run it yourself
- ✅ **Batch actions in Problems:** remove the lower-quality copies of many movies at once (the best copy stays), confirm matches, ignore or add to the wishlist in one step
- 🎯 **ffprobe** support reads real resolution, codec, audio and subtitle languages

### 🗂️ Collections and extras
- 🧩 **Collections:** what you own and what is missing from each franchise
- 🎁 **Wishlist** and 📊 **Statistics** (click a bar to filter)
- 📤 **Export** to Excel (`.xlsx`) or CSV with the columns you choose
- 💾 **Backups:** a quick personal backup every day, plus full `.zip` backups to move to another PC
- 🌍 **English and Persian (فارسی)** with full right-to-left layout, light and dark themes
- 👋 **Guided first start:** name the list, point to your movies, download the IMDb data now or later, add keys if you like, check the connection, start
- 🐞 **Crash reports:** an unexpected error can be sent as a prefilled GitHub issue (nothing is sent until you press Submit)

### 🤖 AI (optional)
- **AI search:** describe what you want (“funny 90s films with Jim Carrey”, “films like Inception”) and it becomes a search
- **Translate** plots into Persian or any language
- Works with **Anthropic (Claude), OpenAI, DeepSeek, Google (Gemini)** or **Ollama** on your own PC. Set it up in **Settings → AI** ([guide](docs/GUIDE.md#ai-features-optional))

## 🧙 Setup and first start

| Install wizard | Install options | First start |
|:--:|:--:|:--:|
| <img src="docs/images/setup-welcome.png" alt="Setup welcome page"> | <img src="docs/images/setup-components.png" alt="Setup components page"> | <img src="docs/images/first-run.png" alt="First start wizard"> |

## ❓ Quick answers

<details>
<summary>🌐 Does it need the internet?</summary>

Only to **download the IMDb data once** (about 2 GB), to refresh ratings weekly, and to fetch posters. After that browsing, searching and filtering work **offline**.
</details>

<details>
<summary>🔑 Do I need API keys?</summary>

No. **TMDB** and **OMDb** keys are optional (Settings). Without them you still get IMDb data, posters and Wikidata scores.
</details>

<details>
<summary>🗑️ Will it touch my movie files?</summary>

**Only when you ask.** It reads your folders. The one thing that changes names is **Rename** in the rename plan: it shows old and new names, asks, never writes over an existing name, and can be undone. It never deletes a movie file.
</details>

<details>
<summary>📦 Where is my data?</summary>

Windows: `%LOCALAPPDATA%\MovieShelf`. macOS and Linux: see the [Python guide](docs/PYTHON-OTHER-PLATFORMS.md#where-your-data-lives). Uninstalling asks what to keep, and keeps your library by default.
</details>

<details>
<summary>🔁 I used the old name "MovieDB". Is my library safe?</summary>

MovieShelf is the new name of MovieDB. Rename your old folder `%LOCALAPPDATA%\MovieDB` to `MovieShelf` and your library, settings and backups carry over. Old full backups (`.zip`) restore fine.
</details>

<details>
<summary>🛟 Something went wrong</summary>

Check the **Troubleshooting** topic in the app's Help (the **?** button), or [open an issue](https://github.com/hamednikseresht/MovieShelf/issues/new/choose) with the log from `%LOCALAPPDATA%\MovieShelf\data\`.
</details>

## 📚 Documentation

| 📖 Guide | What is inside |
|---|---|
| [**docs/GUIDE.md**](docs/GUIDE.md) | The complete user guide: search, problems, collections, backup, export, files |
| [**docs/INSTALL-WINDOWS.md**](docs/INSTALL-WINDOWS.md) | Windows install with pictures, silent install, uninstall, fixes |
| [**docs/PYTHON-OTHER-PLATFORMS.md**](docs/PYTHON-OTHER-PLATFORMS.md) | Run MovieShelf on macOS, Linux or Windows with Python |
| [**docs/BUILD.md**](docs/BUILD.md) | Build the Windows app and the setup file yourself, run the tests |
| [**CHANGELOG.md**](CHANGELOG.md) | What changed in each release |

The app also has its own **Help** (the **?** button) in English and Persian.

## 🗺️ Repository map

```
MovieShelf/
├─ app/            🐍 Python app (server + web pages): macOS, Linux, Windows
├─ native/         🪟 Windows app (C#, .NET 10, WinUI 3) and its setup wizard
│  ├─ MovieShelf.Core/        engine: matcher, IMDb index, backups, export, search
│  ├─ MovieShelf.App/         the windows and dialogs
│  ├─ MovieShelf.Core.Tests/  368 tests, including parity checks against the Python app
│  └─ Installer/              the one-file setup and uninstall wizard
├─ docs/           📖 guides and images
├─ tests/          ✅ Python and search tests
├─ run.sh          ▶️ start on macOS / Linux
└─ Setup.bat       ▶️ set up and start the Python app on Windows
```

## 🔒 Security and privacy

- 🏠 Your library never leaves your PC. MovieShelf talks to IMDb (dataset downloads), TMDB / OMDb (only if you add a key), Wikidata and poster hosts.
- 🔑 API keys are stored in your own settings file, never sent anywhere else.
- 🛡️ The Windows setup is **not code-signed** (signing costs money), so *SmartScreen* may warn. Check the file with the `SHA256SUMS.txt` published on each release, or [build it yourself](docs/BUILD.md).

## 🤝 Contributing

Bug reports, ideas, translations and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## 🙏 Credits and data

- 🎥 Ratings and titles come from the **IMDb non-commercial datasets**. This is a personal-use tool, see [IMDb's terms](https://developer.imdb.com/non-commercial-datasets/).
- 🌐 Extra details and photos: [TMDB](https://www.themoviedb.org/) (*this product uses the TMDB API but is not endorsed or certified by TMDB*), [OMDb](https://www.omdbapi.com/), [Wikidata](https://www.wikidata.org/).
- 🔤 Fuzzy matching: [RapidFuzz](https://github.com/rapidfuzz/RapidFuzz). Windows UI: [Windows App SDK](https://github.com/microsoft/WindowsAppSDK). Own window in Python: [pywebview](https://github.com/r0x0r/pywebview).

## 📄 License

[MIT](LICENSE) © 2026 Hamed Nikseresht

<div align="center">

⭐ **If MovieShelf helps you, give it a star. It makes my day!** ⭐

</div>
