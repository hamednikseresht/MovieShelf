# 🪟 Install MovieShelf on Windows

> ✅ Windows 10 (version 1809 or newer) and Windows 11, 64-bit. Nothing else needs to be installed first.
> 💾 About **250 MB** for the program, plus about **3 GB** for the IMDb data (optional at setup, otherwise downloaded on the first start). Keep about 4 GB free.

## 🧭 Step by step

### 1️⃣ Download

Get **`MovieShelf-Setup-1.0.14.exe`** from the [latest release](https://github.com/hamednikseresht/MovieShelf/releases/latest) (about 39 MB).

🔐 *Optional check:* compare the file's SHA-256 with `SHA256SUMS.txt` on the release page:

```powershell
Get-FileHash .\MovieShelf-Setup-1.0.14.exe -Algorithm SHA256
```

### 2️⃣ Run it

Double-click the file. If Windows shows **"Windows protected your PC"** (SmartScreen), choose **More info → Run anyway**. This happens because the file is not code-signed.

| | |
|---|---|
| <img src="images/setup-welcome.png" width="420"> | **Welcome.** Pick English or فارسی. The wizard (and the app) switch to right-to-left for Persian. |
| <img src="images/setup-location.png" width="420"> | **Install location.** *Just for me* needs no administrator rights. *For all users* asks for it. *Portable* keeps the library next to the program. |
| <img src="images/setup-components.png" width="420"> | **Components.** Choose **Full (recommended)**: it downloads the **IMDb data** now (about 1.9 GB, for matching titles, cast and ratings) and **ffprobe** (about 110 MB, reads the real resolution and audio languages of your files), so everything works from the first start. Typical and Minimal skip both; the IMDb data then downloads on the first update. |
| <img src="images/setup-ready.png" width="420"> | **Ready.** Check the summary and press **Install**. |
| <img src="images/setup-progress.png" width="420"> | **Installing.** Safe to cancel: everything is rolled back. |
| <img src="images/setup-finish.png" width="420"> | **Finish.** Tick *Start MovieShelf* and you are done. |

### 3️⃣ First start

<img src="images/first-run.png" width="380" align="right">

A few steps set up your library; the rest of the app shows when they are done.

1. **Name** the list (for example *Home*). Already have a **full backup** from another PC? Press **Load a backup instead**.
2. **Movies:** the 📁 **Movie folder** (MovieShelf finds every movie in it), the 📝 **Movie list** (a `.txt` or `.csv` with movie names, one per line, or a folder of them), or both. One is enough; add more later in **Settings** (folders) or with **Load list**.
3. **IMDb data:** **Download it now** (about 2 GB, **once**; skipped if Setup already downloaded it) or **Later** (press **Update** when you are ready).
4. **Keys** (optional): TMDB and OMDb, for better posters, plots and critic scores.
5. **Internet:** MovieShelf checks it can reach the IMDb data and that the keys work.
6. **Start:** MovieShelf matches your movies and gets posters, cast and scores. Plan for **10 to 20 minutes**. A progress bar shows the work, and you can close the app: finished parts are kept.

Want a second library (for children, or a friend's disk)? Click the list name in the title bar and choose **New list…**.

<br clear="right">

### 4️⃣ Add more movies later

- 📁 **Settings → Movie folders:** one folder per line. It saves when you leave the box and is read at once.
- 📝 **Load list** (top bar): pick a file or folder, see the duplicates, then **Add to current list** or **Start a new list**.

<img src="images/load-list-choose.png" width="420">

## 🔄 Update, repair, uninstall

Run a newer setup file over the old one: it offers **Upgrade or repair** and keeps your library and choices. To remove MovieShelf use **Settings → Apps → Installed apps → MovieShelf → Uninstall** (or run `uninstall.exe` in the install folder). It asks what to keep, and keeps your **library** unless you untick it.

## 🤫 Silent install

```bat
MovieShelf-Setup-1.0.14.exe /S [/D=path] [/ALLUSERS] [/COMPONENTS=imdb,ffprobe] [/DESKTOP] [/NODESKTOP] [/NOSTARTMENU] [/PORTABLE] [/RUN] [/LANG=fa] [/LOG=path]
uninstall.exe /S [/DELETEDATA=library,backups,settings,posters,imdb,all] [/LOG=path]
```

- `/D=C:\Tools` installs into **`C:\Tools\MovieShelf`** (the wizard adds the `MovieShelf` folder).
- `-y` means the same as `/S`.
- Exit codes: `0` done, `1` failed, `2` bad arguments, `3` cancelled, `4` Windows too old, `5` damaged setup file, `6` done but an optional download failed, `1223` administrator prompt declined.

## 🛠️ Troubleshooting

| Problem | Fix |
|---|---|
| SmartScreen blocks the file | **More info → Run anyway**, or build it yourself: [BUILD.md](BUILD.md) |
| "This version of Windows is not supported" | Needs Windows 10 version 1809 or newer, 64-bit |
| The IMDb download stops | Press **Start** or **Update** again. Downloads resume where they stopped |
| Posters are missing | Open **Problems → Other → No poster** and press **Retry missing posters** |
| `ffprobe not found` | Re-run setup and tick **ffprobe**, or `winget install Gyan.FFmpeg`, then restart |
| Nothing found in my folder | Check the path in **Settings → Movie folders**. Network drives must be connected |
| Where are the logs? | `%LOCALAPPDATA%\MovieShelf\data\` (`native.log`, `install.log` is in the install folder) |

Still stuck? [Open an issue](https://github.com/hamednikseresht/MovieShelf/issues/new/choose) and attach the log. Please remove anything private first.

## 📂 Where things are

| What | Where |
|---|---|
| Program | `%LOCALAPPDATA%\Programs\MovieShelf` (just for me) or `C:\Program Files\MovieShelf` (all users) |
| Library, posters, settings, IMDb data, backups | `%LOCALAPPDATA%\MovieShelf` |
| Your movie lists (default) | `Documents\MovieShelf\lists` |
