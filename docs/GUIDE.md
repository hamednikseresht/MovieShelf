# MovieShelf: the complete guide

> This is the full user guide. New here? Start with the [README](../README.md), [Windows install](INSTALL-WINDOWS.md) or [Python on macOS / Linux](PYTHON-OTHER-PLATFORMS.md).

MovieShelf turns your movie files, or a plain list of movie names, into a movie library on your own PC: posters, IMDb ratings, cast, critics' scores, quality, duplicates and problems in one place. It matches every name against the IMDb data stored on your computer, so it works offline after the first update. Nothing is uploaded, and your movie files are never renamed, moved or deleted.

MovieShelf comes as two apps that share one library:

| | 🪟 **Windows app** | 🐍 **Python app** |
|---|---|---|
| **Runs on** | Windows 10 (1809+) and 11, 64-bit | Windows, macOS, Linux |
| **Install** | `MovieShelf-Setup.exe` (a wizard) | `Setup.bat` (Windows) or `run.sh` (macOS / Linux) |
| **Look** | Native WinUI 3 window | A web page in its own window or your browser |

Both look and work almost the same, and both read and write the same data folder, so you can switch at any time. Where they differ, this guide says so.

## 📖 Help inside the app

**Help** at the foot of the navigation rail opens the built-in guide: a contents list, a search box and twenty topics (welcome, setup, the first-run intro, getting the optional keys, the main window, adding movies, finding movies, the movie details, your collection, the list check, problems, folders and ffprobe, export, backups, AI, settings, updates, shortcuts, troubleshooting, files and licences). Pages such as Settings, Problems and Export have a small **?** that jumps to their topic. In the Python app, *Open as a page* shows the same guide as a normal web page that can be printed.

The **FA / EN** button in the title bar (or Settings → Appearance → Language) switches the menus and the Help between English and Persian (فارسی). In Persian the whole layout is mirrored. Movie titles, cast and other movie data stay as they are.

## 🚀 Setup and first start

### 🪟 Windows app: the setup wizard

1. Download **`MovieShelf-Setup.exe`** from the [latest release](https://github.com/hamednikseresht/MovieShelf/releases/latest) and run it. If Windows shows *Windows protected your PC*, choose **More info → Run anyway** (the file is not code-signed).
2. Pick the wizard's language (English or فارسی).
3. Pick where to install: **Just for me** (no administrator rights), **For all users** (Windows asks for permission) or **Portable** (the library stays next to the program).
4. Pick the setup type. **Full (recommended)** is selected for you:

   | Part | What it does |
   |---|---|
   | **MovieShelf application** | The program itself. Always installed; .NET and the Windows App SDK are included. |
   | **IMDb datasets, downloaded now** | Six files from IMDb (about 1.9 GB) used to match titles, cast and ratings. Without them, MovieShelf downloads the same files on its first update. |
   | **ffprobe, for reading video quality** | Reads the real resolution, length, audio languages and subtitles of your video files. Downloaded from gyan.dev and checked against its SHA-256. |

   **Why Full?** It installs all three, so matching, ratings and video quality work from the very first start and nothing else needs to be set up. *Typical* and *Minimal* install only the program (Minimal also adds no desktop shortcut); *Custom* lets you tick each part. Without internet the downloads are turned off, and the IMDb data comes later with the first update.
5. Choose the shortcuts, check the summary and press **Install**. Cancelling rolls everything back.

`MovieShelf-Setup.exe /S` installs silently; see [Windows install](INSTALL-WINDOWS.md) for every option. To remove MovieShelf, use Windows Settings → Apps → Installed apps → MovieShelf → **Uninstall**; it asks what to keep and keeps your library unless you say otherwise.

### 🐍 Python app: `Setup.bat`

Double-click **`Setup.bat`**. It asks nothing:

| Step | What it does | If it fails |
|---|---|---|
| Python | Finds Python 3.9 or newer, or installs Python 3.12 for your user with winget. | Install Python 3.12 from python.org and tick "Add python.exe to PATH". Then run Setup.bat again. |
| Python packages | Creates a private environment (`%LOCALAPPDATA%\MovieShelf\venv`) and installs `rapidfuzz` and `pywebview`. | The hint names the cause: no internet, proxy or VPN, SSL inspection by an antivirus, or a file in use. |
| WebView2 | Checks the Edge runtime that draws the window and installs it if missing. | Without it, the app opens in your web browser instead. |
| Shortcut | Puts a MovieShelf shortcut on the desktop. | Use `MovieShelf.bat` instead. |

Every step is logged to `%LOCALAPPDATA%\MovieShelf\data\setup.log`. Setup is safe to run again to repair. `Setup.bat --no-run` installs without starting the app; `python run.py --browser` opens the app in your browser; `python run.py --server` runs only the server. On macOS and Linux use `./run.sh` ([guide](PYTHON-OTHER-PLATFORMS.md)).

### 🎬 The first start

The first time MovieShelf opens (and each time you make a new list), a few steps set up the library. Nothing else of the app shows until they are done; **Back** returns to an earlier step.

1. **Name**: name the list (for example *Home*). Have a full backup (.zip)? **Load a backup instead** brings back the library, settings, API keys, list files and posters; anything the backup does not hold (such as the IMDb data) is downloaded afterwards.
2. **Movies**: the **Movie folder** (MovieShelf goes through it and lists every movie it finds), the **Movie list** (a `.txt` or `.csv` with movie names, or a folder of them), or both. One is enough.
3. **IMDb data**: **Download it now** (recommended; about 2 GB, 10 to 20 minutes, once) or **Later** (nothing is downloaded and the library stays empty until you press **Update**). Lists share the data, so a second list skips this.
4. **Keys** (optional): TMDB and OMDb keys; they can also be added later in Settings → Online data.
5. **Internet**: checks that the IMDb data can be reached and that the keys work (a key that fails is not saved).
6. **Start**: a summary; **Start** saves it and, unless you chose Later, builds the library.

Python app: a new list's first step also offers to open a list you already have. Windows app: closing the dialog leaves the list empty, and the list button in the title bar opens another one.

### ⏳ The first update

MovieShelf then builds your library. Plan for 10 to 20 minutes (less if the Windows setup already downloaded the IMDb data). A progress strip under the title bar shows how far it is.

1. It downloads the IMDb data (about 1.9 GB) to `%LOCALAPPDATA%\MovieShelf\data\imdb` and builds the search index `imdb_index.db` from it.
2. It reads your movie folders and lists and matches every name to IMDb.
3. It fetches posters, IMDb ratings and Rotten Tomatoes / Metacritic scores (and plots and photos, if you add a TMDB key).

You can keep working, or close the app: finished parts are kept and the next start continues. **Stop** on the strip ends an update at once (a half-downloaded file is removed, finished work is kept). After this, every start runs a short update that picks up new movies.

## 👋 The first-run intro (1.0.9)

On the first start, and once for everyone who updates to 1.0.9, a short intro shows you around in five steps:

1. **Welcome to MovieShelf**: what it does (it only reads; nothing on your disk is changed).
2. **Everything is on the left**: the navigation rail and its pages; Back or Esc returns to the library.
3. **Find any movie**: the search box, filters and the movie details.
4. **Fix what needs a look**: Problems, and the fix beside each row.
5. **Make it yours**: movie folders, TMDB and OMDb keys, an AI model and updates, with the option **Install updates automatically (recommended)**.

**Next**, **Back** and **Skip** move through it; **Get started** closes the last step. To see it again: **Settings → General → Introduction → Show the intro again**.

## 🔑 Getting the optional keys

MovieShelf works without any key: everything comes from the IMDb data on your PC. Free keys from two movie sites add more. Keys are kept only in your own `settings.json` and are sent only to the site they belong to.

### TMDB (The Movie Database)

Adds plots, taglines, Persian titles, backdrops, cast photos, people profiles and collections (franchises).

1. Go to [themoviedb.org](https://www.themoviedb.org/) and create a free account; confirm it from the email TMDB sends.
2. Sign in, open your account settings and go to the **API** section.
3. Request an API key: choose the developer (personal use) option and fill in the short form.
4. TMDB shows two codes: the short **API Key** and the long **API Read Access Token**. MovieShelf accepts either one (it recognises the long token by its length and sends it the right way). Copy one.
5. In MovieShelf open **Settings → Online data**, paste it into **TMDB API key** and press **Test & save**. It is saved only if it works.
6. Press **Scan list & update** (Settings → Maintenance) to fetch the new details.

### OMDb

Fills the Rotten Tomatoes and Metacritic scores that Wikidata does not have.

1. Go to [omdbapi.com](https://www.omdbapi.com/) and open the **API Key** page.
2. Choose the **FREE** plan (1,000 requests a day), type your email address and send the form.
3. Open the email from OMDb and click its link to activate the key; the key is in the same email.
4. In MovieShelf open **Settings → Online data**, paste it into **OMDb API key** and press **Test & save**.
5. Press **Update RT & Metacritic** (Settings → Maintenance). The free plan covers 1,000 movies a day; the rest continue on the next update.

### AI keys

The [AI features](#-ai-features-optional) need a key from the provider you choose: Anthropic (Claude) at console.anthropic.com, OpenAI at platform.openai.com, DeepSeek at platform.deepseek.com, Google (Gemini) at aistudio.google.com. Ollama runs on your own PC and needs no key. Paste the key in **Settings → AI** and press **Test & save**.

## 🪟 The main window

Both apps use the Windows 11 layout.

### Navigation rail

| Item | Opens |
|---|---|
| **Library** | Your movies (the main page) |
| **Watch next** | A few picks for tonight |
| **Wishlist** | Movies you want, or want in better quality |
| **Collections** | Franchises and their missing parts |
| **Statistics** | Totals and charts |
| **Problems** | Matching problems, duplicates, quality and more (with a count) |
| **Tools → Check list** | Compare another list or drive with your library |
| **Tools → Rename plan** | Tidy file names, as a script you run yourself |
| **Tools → Backups** | Save and restore backups (in the Python app it opens the backup part of Settings → Maintenance) |
| **Help**, **Settings** | At the foot of the rail |

The **☰** button in the title bar opens the rail with labels (in the Python app a narrow window hides the rail until you open it). In Persian the rail moves to the right.

### Pages, Back and Esc

Settings, Problems, Statistics, Wishlist, Collections, the tools, Help and a person's profile open as **pages** next to the rail. **Back** in the title bar, **Esc**, or **Library** in the rail returns to the library (in the Python app, typing a search does too). The library keeps its filters and scroll position. Short tasks (Fix match, Add movie, Load list, Export, Watch next) open as dialogs. A movie's details open as a dialog in the Python app and in a pane beside the list in the Windows app.

### Title bar

The **search box** (press `/` to jump to it; the **?** shows search tips, clickable examples and recent searches), the **AI** button, the **language** switch (FA / EN) and the **theme** (light, dark, system). While an update runs, a strip below it shows the progress with **Stop** and **View log**.

### Library page and command bar

At the top: the page title, the count and **All / Movies / Series**. *Series* holds the TV series and mini-series (the poster shows the years it ran and the length of an episode); the choice is remembered and search, filters and counts work inside it. Then **Group**, **Sort**, the reverse button and **poster grid / table**, and the command bar:

| Button | Does |
|---|---|
| **Filters** | Shows or hides the filter pane |
| **Add movie** | Adds one movie by IMDb link or `tt` number |
| **Load list** | Brings in a list file or folder of names |
| **Select** | Select several movies and change them together |
| **Export** | Excel or CSV of the movies shown |
| **Watch next** | Picks from the results (a shuffle button in the Python app) |
| **Update** *(Windows)* | Updates the library from your lists and folders |
| **…** *(Windows)* | **Poster size** and **Check a list** |

Active filters show as removable tags under the bar. Posters show the IMDb rating, resolution, badges such as FA (Farsi dubbed), RT and MC scores, a warning when the match needs a check, and heart / tick marks for favorites and watched.

## ➕ Adding movies

There are three ways; one is enough.

1. **Movie folders** (Settings → General): one folder per line, or **Add a folder…**. Saved and read when you leave the box. MovieShelf finds every movie and lists it; a movie found this way goes away when its video does. Folders are only read, never written.
2. **Load list** (command bar; also in Settings → General in the Windows app): a `.txt` (one name per line), a `.csv` (a name column, title + year columns, or an IMDb id column), a folder of lists, or a folder of movies. You first see how many names are new and which are repeated, already in the library, or look like a movie you have. Then choose **Add to current list** or **Start a new list** (your current list files move to a `previous lists` folder; nothing is deleted).
3. **Add movie** (command bar): paste an IMDb link or a `tt` number and press **Add**. MovieShelf reads the name and year from IMDb, adds the movie to `added.txt` in your list folder, keeps the choice as a manual match and fetches the cast, rating and poster. A movie you already have is reported, not added twice.

## 🔎 Finding movies

### The search language

All words must match somewhere (titles in every language including saved translations, people, files, genres, year); capitals and accents do not matter.

| Type | Finds |
| --- | --- |
| `"love story"`, `-zombie`, `-genre:horror` | exact phrase; leave a word or an operator out |
| `tt0111161`, `id:tt0113277,tt0068646` | one IMDb id, or a list |
| `year:1990-1999`, `year:>2005`, `year:<=1980` | a range, after / before |
| `rating:>8`, `rt:>=90`, `mc:>=75`, `votes:>100k`, `myrating:8` | IMDb, Rotten Tomatoes, Metacritic, votes, your rating (a bare number means "at least") |
| `runtime:<100`, `files:>1` | length in minutes, number of files |
| `genre:horror`, `dir:nolan`, `actor:"tom hanks"`, `writer:`, `person:` | genre and people |
| `title:`, `country:`, `lang:`, `type:`, `collection:` | title only, place, language, kind, franchise |
| `res:1080p`, `res:4k`, `src:bluray`, `codec:x265`, `file:farsi` | your files |
| `audio:persian`, `sub:english` | audio / subtitle languages (needs ffprobe) |
| `is:fav`, `is:watched`, `is:unwatched`, `is:review`, `is:multiple`, `is:noposter` | flags |
| `is:top`, `is:dubbed`, `is:dual`, `is:hdr`, `is:4k` | rated 8+, Farsi dubbed, dual audio, HDR, 4K |
| `has:poster`, `has:plot`, `has:cast`, `has:rating`, `has:rt`, `has:mc`, `has:notes` | movies that have this data |

Numbers can be `8`, `>8`, `<=8`, `7-9` or `100k`. Each operator shows as a removable tag. A word with a colon that is not an operator is searched as plain text.

### Filters, saved views, grouping and sorting

- **Filters** (left pane): Library (favorites, watched, needs review, several files, no poster, top rated), Genre, Year, Ratings (sliders for IMDb, votes, RT, MC), Runtime, Quality, Type, Country & language. **Reset all** clears them. Several genres must all match; several qualities may any match. Filters are remembered between runs.
- **Saved views**: set up search and filters, then **Saved views → Save the current view…**, type a name, **Save**. Click a view to apply it; the cross deletes it.
- **Group** by decade, year, genre, IMDb rating, quality, type, first letter or watched (click a group name to fold it). **Sort** by title, year, IMDb rating, Rotten Tomatoes, Metacritic, popularity, runtime, recently added or your rating; the arrow reverses it, and so does clicking a table column.
- **Poster size** (small, medium, large) is in Settings → Appearance (and under **…** in the Windows command bar). The Python app also has a **Default layout** (posters or table).

## 🎞️ The movie details

Click a poster or row. You see the poster, titles (English, original, IMDb, Persian), ratings, year, length, genres, plot, cast and crew, other titles and your files.

- **Favorite**, **Watched** (keeps the date), **My rating** (1–10 stars) and **Notes** (saved as you type).
- Links to IMDb, Letterboxd, TMDB and a trailer search. Click a genre to see all its movies.
- Click any cast, director, writer or crew name to open their **profile**: photo, birth and death, birthplace, professions, biography and their movies by job. Your movies come first; the others follow with a **Wishlist** button. *Show all in the library* filters by the person. Photo, biography and the full filmography need a TMDB key; profiles are kept for 90 days (*Refresh* fetches again), and **Settings → Maintenance → People → Scan people now** fetches them in advance.
- **Your files**: every file with its quality (resolution, source, codec, 10-bit, HDR, audio, Farsi dubbed, edition), size and folder, plus length, picture size, audio and subtitles if ffprobe read it. **Show in folder** opens Explorer; **Remove from list** takes the entry out of the library (files and lists are not changed).
- ✏️ **Wrong movie? Fix match** (per file): MovieShelf searches IMDb; type another title, or paste a link or `tt` number; **View** checks a result on IMDb; **Use this** picks it; **Mark as not on IMDb** if it is not a film. Kept for good.
- ✏️ **Revise IMDb match** (whole movie): when the movie belongs to another IMDb title (often one of two with the same name and year), paste the right link or number or search, then **Use this**. All files move to the new title and its details and poster are fetched again.
- **Persian title**: from TMDB, cleaned up; **Edit** to type your own, **Reset** to go back. Kept in backups.
- 🖼️ **Add poster / Change poster**: choose an image file (JPEG, PNG, WebP or GIF, up to 15 MB) or paste an image address or file path, then **Use**. Updates never replace it; the full backup holds it. **Remove poster** clears it.
- 🌍 **Translate** and **Saved translations**: see [AI features](#-ai-features-optional).
- The tomato shows the Rotten Tomatoes score (red when fresh, 60%+; a green splat when rotten), the **M** badge the Metacritic score. These icons are drawn for MovieShelf, not official logos.

## 🗂️ Your collection

- **Select**: click movies (Shift-click for a range, *Select all results* for everything shown), then use the bottom bar: **Favorite**, **Watched**, **Not watched**, **Rate…**, **Wishlist**, **Export**, **Remove from list**. **Done** or Esc leaves.
- 🎲 **Watch next**: six picks from the current results or the whole library, by default only unwatched. Choose *Best rated*, *Surprise me* or *Hidden gems* (7.2+ with fewer than 60,000 votes), a length and a minimum rating. **Watched** on a pick marks it and brings another; **Pick again** reshuffles. Recently watched movies are listed too.
- 🔖 **Wishlist**: type *Title (Year)* and **Add**, or add from the list check, Problems → Quality, a selection, a person's profile or Collections. **Mark found**, tabs *Wanted / Found / All*, **Copy wanted**, **Save as text** / **Save as CSV**.
- 📚 **Collections**: franchises in your library; with a TMDB key, **Check for missing movies** (Windows: **Fetch collection details**) lists the parts you do not have. Tabs *Missing movies / Complete / All*; **Add … missing to wishlist**, **Show in library**.
- 📊 **Statistics**: totals and charts by decade, genre, director, actor, quality, rating and country. Click a bar to filter; click a person to open their profile.
- 🖱️ **Movie menu**: right-click a poster or row (or press the `Menu` key or `Shift`+`F10`): **Open**, **Add to favorites**, **Mark as watched**, **My rating**, **Show in folder**, **Wrong movie? Fix match** / **Find on IMDb**, **Open on IMDb**, **Copy the title**, **Copy the IMDb link**, **Copy its files to…**, **Select this movie**. On a selected movie in selection mode it acts on the whole selection.
- 📦 **Copy movie files**: filter (year, director, actor, writer, rating, quality…) or select movies, then the copy button in the command bar (Windows: **Copy files**), **Copy files…** in the selection bar, or **Copy its files to…** in the movie menu. Choose the movies shown or the selected ones and a destination folder. A movie with its own folder is copied as the whole folder; otherwise the file and the same-named files beside it (subtitles). The originals are never changed, anything already in the destination is skipped (never overwritten), progress shows on the strip and **Stop** stops it (a half-copied file is removed).

## 🗃️ Separate lists

A list is a library of its own (home collection, children's films, a friend's disk): its own movies, list files, movie folders, favorites, notes, ratings, settings, API keys and backups. What comes from the internet is shared: the IMDb data, the posters, and what TMDB, OMDb, Wikidata and the AI gave for a movie or a person (plots, cast, critic scores, profiles and photos, translations). A movie or a person another list already has is never fetched or paid for again.

- **Switch**: click the list name at the left of the title bar and choose a list, or press `Alt`+`1` … `Alt`+`9`. The Python app switches in place (the page reloads); the Windows app restarts on the other list. If a job is running, **Stop it and switch** stops it first (finished work is kept).
- **New list…**: name it and press **Create and open**; it opens with the first-run steps.
- **Rename or remove lists…**: **Rename**, or **Remove** (not the open list). A removed list is not deleted: its folder moves to `lists\removed`.

## ✅ Check a list or folder

Open **Check list** (Tools) to compare before adding, or to compare a whole drive. Choose **A list file**, **A folder of movies**, type a path, or paste names. Nothing changes until you add.

| Result | Meaning |
|---|---|
| New | Not in your library yet |
| Better quality | You have it, but this copy is better (resolution, then source, HDR, 10-bit and audio channels; only facts known for both copies) |
| Other version | You have it, but the audio differs (Farsi dubbed or original) |
| Lower quality / Already have | You already have a better or equal copy |
| Same file | This exact name is already in your list |
| Not found | No IMDb match, with a reason |
| Needs a check | Name or year differs, or several movies share the title: pick one |
| Twice in this list | Appears more than once in the checked list |
| Only in library | You have it, the checked list does not |

Tick what you want and press **Add selected to library** (Windows: **Add**; the names go to `added.txt` and are matched) or **Add selected to wishlist**. **Export report (CSV)** saves the result. Folders: samples and extras are skipped, DVD / Blu-ray folders count as one movie, and a generic name such as `movie.mkv` takes its folder's name.

## 🧹 Problems

Four tabs with counts; every sub-list has a short explanation at the top. Nothing here changes your files.

- **Matching**: *All*, *Not found*, *Ambiguous*, *Spelling differs*, *No year*, *Online match*. **Looks right** confirms, **Use this** picks a candidate, **Search IMDb…** searches. Fixes are never overwritten.
- **Duplicates**: each copy is marked *Keep*, *Lower quality* or *Same quality*. Sub-lists *Same quality*, *Lower copy*, *Dubbed + original* (not redundant), *Different movies?* (Vol. 1 / Vol. 2: probably wrong matches, use *Not the same movie? Fix match*), *Same file twice* and *Series* (episodes, not counted; **This is a series** / **Not a series** move rows). **Copy paths to remove** puts the extra copies on the clipboard; with movie folders you also see sizes and wasted space.
- **Quality**: *Low quality* (SD, 480p, 576p; most popular first; **Add to wishlist**), *Unknown quality*, *Name vs picture* (needs ffprobe), *Dubbed only*.
- **Other**:
  - **Serious mismatch**: probably the wrong IMDb title (another title with the same name and year has at least 500 votes and 5 times as many, is a feature film while the match is a short, video or TV title, or has a rating while the match has none). **Use the other title** switches in one click; **View the other title** opens it on IMDb. Your own matches are left out.
  - **No video file**: the title's folder is empty or holds only junk (.nfo, .jpg, .url, a sample). **Remove from list** or **Remove all**.
  - **Name differs**: the file name is not the film's real name (typo, missing word, another language).
  - **Year differs**: two or more years from IMDb's year.
  - **Length differs**: far from IMDb's runtime (needs ffprobe).
  - **Persian title**: still in Latin letters; edit it in the movie.
  - **TV, not a film**: TV specials and shorts (series are not problems; they are in the Series section).
  - **No poster**: **Retry missing posters** or **Add a poster…**.
  - **Missing data**: no poster, cast, rating, genres or length; often a wrong match.
  - **Same name and year**: IMDb has other titles with the same name and year, each listed with type and votes; compare and use Fix match or Revise if needed.

On every list: **Ignore** hides a row until its files change (**Show ignored** and **Restore** bring it back); **Remove from list** hides a title for good without touching files; **Open movie**, IMDb and Google links; **Check again** re-reads your lists and folders; **Export list (CSV)**.

## 📁 Movie folders, ffprobe and the rename plan

With movie folders set, MovieShelf knows each file's place and size: *Show in folder*, wasted space, *Same file twice*, *No video file*, *Size (GB)* and *Folder path* export columns, and the rename plan.

### 🎧 ffprobe

ffprobe (part of ffmpeg) reads what is really inside a file. Get it with the Windows **Full** install, or `winget install Gyan.FFmpeg`. Then tick **Read audio languages, subtitles, length and real picture size with ffprobe** (Windows: Settings → General; Python: Settings → Maintenance → File details) and, if you like, **Read files now**. Each file is read once, and again only if it changes. You get audio and subtitle languages in the details and in search (`audio:persian`, `sub:english`), extra export columns, and the *Name vs picture* and *Length differs* lists.

### 🏷️ Rename plan

**Rename plan** (Tools) proposes tidy names for each movie's file, subtitles and folder from a pattern you choose (default `{title} ({year}) [{res} {src}]`; fields `{title} {year} {res} {src} {codec} {dub} {edition} {group} {imdb}`; empty fields vanish with their brackets). Preview it (Python: **Preview**; Windows: **Plan again**), then save the `.bat` script, a CSV and a list of new names. **MovieShelf never renames anything itself**: read the script, run it yourself, then bring the new names in with Load list. Names already taken are skipped; folders you listed yourself and DVD / Blu-ray folders are left alone.

## 📤 Export to Excel or CSV

Press **Export** (or Settings → Maintenance → *Export to Excel…*):

1. **Which movies**: selected, current results (filters and order kept) or whole library; **Narrow down further** by search text, years, rating, genre, quality or status.
2. **Layout**: one row per movie or per file; optionally one Excel sheet per group.
3. **File type**: Excel (.xlsx) or CSV.
4. **Columns**: tick by group, or *Essentials*, *Everything*, *Clear*. Remembered.

The Excel file has a frozen header row, filter buttons, sized columns, clickable IMDb links and an *Export info* sheet with the date and filters. Excel does not need to be installed.

## 💾 Backups and restore

Open **Backups** (Tools).

- **Quick backup**: your own data (favorites, watched, ratings, notes, manual matches, ignored problems, saved views, wishlist and the names in your lists). Saved **automatically once a day** in `data\backups` (the last 14 are kept). **Export backup…** saves one anywhere; **Import backup…** and restoring an automatic backup *merge* it back: nothing is deleted.
- **Full backup**: one `.zip` with the whole library, all settings **including API keys**, list files, posters and person photos, and optionally the IMDb data (about 3 GB; it can be downloaded again). Untick *API keys* to leave them out; the file holds them as plain text, so keep it private. Use it as a complete safety copy or to move to another PC.
- **Restore a full backup** (Python: *Load full backup…*; Windows: *Choose backup file…* then *Restore…*): tick what to restore and confirm. A safety copy of your current library, settings and list files is saved first in `data\backups\before-restore-<time>`, so a wrong restore can be undone. If the old list or movie folders are missing on the new PC, you are told, and the list folder points to the restored list files.

## 🤖 AI features (optional)

Connect a model in **Settings → AI**: choose the **Provider**, paste the **API key**, type a **Model** or press **List models**, leave **Server address (optional)** empty unless you need it, set **Translate into** (Persian by default) and press **Test & save** (it sends one tiny question and saves only when the answer comes back).

| Provider | What you need |
|---|---|
| **Anthropic (Claude)** | An API key from console.anthropic.com. Default model: `claude-opus-5-5` |
| **OpenAI** | An API key from platform.openai.com. Press **List models** and pick one |
| **DeepSeek** | An API key from platform.deepseek.com. Default model: `deepseek-chat` |
| **Google (Gemini)** | An API key from aistudio.google.com. Press **List models** and pick one |
| **Ollama** | Free, runs on your own PC, no key. Install Ollama, pull a model (`ollama pull llama3.1`), keep the address `http://localhost:11434` |
| **Custom (OpenAI-compatible)** | Any service that speaks the OpenAI API: OpenRouter (`https://openrouter.ai/api/v1`), Groq (`https://api.groq.com/openai/v1`), LM Studio (`http://localhost:1234/v1`) or a company proxy. Type its server address; the key is optional |
| **Custom (Anthropic-compatible)** | Any service or proxy that speaks the Anthropic Messages API. Type its server address (without `/v1`); the key is optional |

The paid providers charge for what you use.

- 🔎 **AI search** (the **AI** button): describe what you want, e.g. *"funny 90s films with Jim Carrey"*, *"unwatched sci-fi in 4K"*, *"films like Inception"*. The answer becomes a normal search you can read and change; for a theme or "films like …" you see the named films you own (`id:tt…,tt…`).
- 🖼️ **Search by picture** (Windows: *Search by image…*) in the AI box: a poster, scene, DVD cover or photo of a list (JPG, PNG, WebP, GIF or BMP, up to 8 MB). Without AI, Windows' own OCR reads the text (offline) and finds the films of your library named there. With a vision model (Claude, OpenAI, Gemini, or an Ollama vision model such as `llava`) the film is also recognised from the picture itself. DeepSeek cannot read pictures; with it only the OCR text is used. On macOS and Linux the Python app has no OCR, so picture search needs a vision model.
- 🌍 **Translate** (under a movie's plot): the plot and tagline in your language; kept, so it opens instantly next time.
- 📚 **Translate many movies** (Settings → AI): tick **Titles** and/or **Summaries (plot and tagline)**; choose all movies, a range of years, or the movies shown now (after a search or filters); type the language; optionally translate again what is already translated; start it. It runs in the background like an update, **Stop** ends it, and the next run continues where it stopped (translated movies are skipped). With Anthropic, OpenAI or Google, **Half price: send them as one batch** (on by default) sends everything through the provider's batch API: half the price, answers within 24 hours (usually much sooner), saved automatically when they arrive, even after a restart; the waiting batches are listed with **Cancel** and **Check now**. Other providers, or a model that cannot take a batch, translate one request at a time.
- **Saved translations**: each movie has one button per language. Search finds movies by their translated titles, and **Settings → Appearance → Movie titles in** shows the titles in English, the original language, Persian or a language of your AI translations (a movie without one keeps its usual title).

🔒 **Privacy:** only what you type into AI search, a picture you search with, and the titles and plots you translate are sent to the provider you chose. Your library list, files and notes are never sent. Keys stay in your own `settings.json`.

## ⚙️ Settings

| Tab | What is there |
|---|---|
| **General** | Library numbers; **Movie folders** (+ *Add a folder…*); Windows: **Load list…** and the **List folder**, and the ffprobe option; **Automatic updates** for your data (*Download posters from IMDb*, *Search IMDb online for titles not found offline*, *Keep IMDb ratings fresh (weekly) and critic scores (monthly)*); **Updates** for the app; **Introduction** (*Show the intro again*) |
| **Appearance** | Theme (light, dark, system), poster size, language; **Movie titles in** (English, original, Persian or an AI translation language); Python: default layout |
| **Online data** | **TMDB API key** and **OMDb API key**, each with **Test & save** ([how to get them](#-getting-the-optional-keys)) |
| **AI** | Provider, key, model, server address, translation language; **Translate many movies** |
| **Maintenance** | **Scan list & update**, **Update IMDb ratings** (about 8 MB), **Update RT & Metacritic**, **Retry missing posters**; Export; **People** (*Whom to scan*, *Scan people now*, *Scan people automatically after each update*); Python: ffprobe (*File details*); Rename plan; full and quick backup; **Rebuild** (*Re-match everything* keeps your own matches; *Re-download IMDb data*, about 1.9 GB) |
| **Activity log** | What the last updates did, and any errors |

### Ratings and critic scores

- **IMDb rating and votes** refresh weekly from IMDb's ratings file (about 8 MB), or with **Update IMDb ratings**.
- **Rotten Tomatoes and Metacritic** come from Wikidata (free, no key; about 80% coverage), refreshed monthly or with **Update RT & Metacritic**. An **OMDb key** fills the rest (1,000 titles a day on the free plan).

## 🔄 Updates (1.0.9)

When MovieShelf starts (at most once a day) it asks GitHub whether a new release exists. Nothing about you or your library is sent. **Settings → General → Updates** shows your version and the newest one:

- **Check for updates automatically**: on by default.
- **Install updates automatically**: off by default. The first-run intro and the first update notice suggest turning it on.
- **Check now**: look right away.

When a new version is found, a notice under the title bar offers **Update now** (Windows app: **Install the update**), **What's new** and **Later**.

- 🪟 **Windows app:** **Install the update** downloads the new installer, checks its SHA-256 against the release's `SHA256SUMS.txt`, and runs it silently. If MovieShelf is installed for all users, Windows asks for permission; if you say no, nothing changes and you can press it again. The app closes during the update and opens again after it. With automatic install on, the installer is downloaded and checked quietly and runs at the next start. Only a copy installed with MovieShelf Setup can update itself (elsewhere the option is greyed out with a note).
- 🐍 **Python app:** **Update now** downloads the new Python zip, checks its SHA-256, replaces the program files (your library, settings and Python environment are kept) and asks you to restart (**Restart now**). A copy that is a git clone is not changed: it tells you to run `git pull` instead.

**By hand:** Windows: run the new `MovieShelf-Setup.exe`; it upgrades in place. Python: close MovieShelf, unzip the new release over the old folder and run `Setup.bat`. Your data lives in `%LOCALAPPDATA%\MovieShelf`, so nothing is lost and nothing big is downloaded again.

## ⌨️ Keyboard shortcuts

| Keys | Action |
|---|---|
| `/` | Jump to the search box |
| `Esc` | Close a dialog or menu; go back from a page to the library; leave selection mode; clear the search |
| `Enter` / `Space` | Open the focused poster or row (or select it in selection mode) |
| `Shift`+click | Select a range in selection mode |
| `Tab` / `Shift`+`Tab` | Move between controls (focus stays inside a dialog) |
| `←` `→` | Switch Settings tabs (Python app) |
| `↑` `↓` | Move through the search tips and recent searches (Python app) |
| `Alt`+`1` … `Alt`+`9` | Open the first nine lists |
| Right-click, `Menu`, `Shift`+`F10` | The movie menu on a poster or row |

## 🛠️ Troubleshooting

| Problem | Fix |
|---|---|
| The window stays empty after the first start | Finish the first-run steps, or wait for the first update (watch the strip; 10 to 20 minutes), or, if you chose **Later** for the IMDb data, press **Update**. Details in Settings → Activity log |
| "MovieShelf ran into an error" | An unexpected error was kept. **Report on GitHub** opens a new issue with the version, Windows and the error filled in (your user name is removed from paths); add a sentence and press Submit (free GitHub account). Nothing is sent until you submit. **Not now** hides it |
| Where did the old top bar go? | Into the navigation rail (Problems, Wishlist, Collections, Statistics, Check list, Help, Settings) and the library command bar (Filters, Add movie, Load list, Select, Export, Watch next) |
| A movie has the wrong poster or details | **Wrong movie? Fix match** or **Revise IMDb match**; also see Problems → Other → Serious mismatch |
| Many titles "Need review" | Confirm them in Problems → Matching |
| No plots, cast photos or Persian titles | Add a TMDB key, then **Scan list & update** |
| RT / Metacritic missing | Add an OMDb key, then **Update RT & Metacritic** |
| `ffprobe not found` | Windows: run setup again and tick ffprobe (or choose Full); or `winget install Gyan.FFmpeg`, then restart |
| AI says to connect a model first | Settings → AI → **Test & save**. Picture search works without AI on Windows |
| A translation run stopped | Start it again with the same choices; it continues where it stopped |
| Windows asks for permission during an update | MovieShelf is installed for all users; choose Yes |
| The update says to use git pull | Your Python copy is a git clone: run `git pull` in its folder |
| Excel shows strange letters in a CSV | Use .xlsx, or open the CSV via "From text/CSV" with UTF-8 |
| Lost favorites after a problem | Backups → restore a recent automatic backup |

Logs: Windows app `%LOCALAPPDATA%\MovieShelf\data\native.log` (and `install.log` in the program folder); Python app `%LOCALAPPDATA%\MovieShelf\data\movieshelf.log` and `setup.log`.

**Is anything sent to the internet?** Only downloads (IMDb data, posters, ratings, Wikidata scores), the update check on GitHub, TMDB / OMDb lookups if you add keys, and what you send to an AI provider if you connect one. Your list and personal data stay on your PC.

## 🧠 How matching works

- Each name such as `13.Minutes.(Elser).2015.720p.Bluray.Ganool` is parsed into a title, an alternative title, the year and quality info, and matched offline against the official **IMDb datasets**: exact titles, all alternative titles (akas), English and original names, fuzzy matching within the year, and names glued together. Anything still not found is searched on IMDb online (if that option is on).
- **Quality** is read from the file name: resolution, source, x265, 10-bit, HDR, 5.1 / 7.1 audio, Farsi dubbed, dual audio, softsub, editions and release group. Lines ending in `.srt`, `.nfo`, `.jpg` and other side files are ignored.
- **Data per movie**: IMDb number, English, original and Persian titles, other titles, year, type, runtime, genres, IMDb rating and votes, RT and Metacritic, directors, writers, cast with characters, and other crew.

## 📂 Files and folders

```
MovieShelf\             (Python app)
  Setup.bat             the one setup: run it once (and again to repair)
  MovieShelf.bat        the one file that starts the app
  app\                  the program (Python code and the web pages)
  tests\, tools\        self-checks, the icon and the test runner
  native\               the Windows app source (C#, .NET 10, WinUI 3); see native\README.md
```

The Windows app is installed to `%LOCALAPPDATA%\Programs\MovieShelf` (just for me) or `C:\Program Files\MovieShelf` (all users), with `uninstall.exe`, `install.log` and, if chosen, `tools\ffprobe.exe`.

Everything either app makes goes to **`%LOCALAPPDATA%\MovieShelf`** (or the program folder for a portable install):

| Path | What |
|---|---|
| `data\library.db` | Your library, matches and personal data |
| `data\backups\` | Daily copies of your personal data (last 14) and pre-restore safety copies |
| `data\imdb\*.tsv.gz`, `data\imdb_index.db` | IMDb datasets (about 1.9 GB) and the offline title index (about 1 GB) |
| `data\posters\`, `data\people\` | Posters and person photos |
| `data\settings.json` | Settings, including the optional API keys |
| `lists.json`, `lists\<id>\` | The separate lists: their names, and the data of every list but the first (laid out like `data\`). The IMDb data, posters, person photos (`people\`) and online data (`online.db`) in `data\` are shared |
| `data\crash.json` | An unexpected error waiting to be reported (removed once reported or dismissed) |
| `data\native.log`, `data\movieshelf.log`, `data\setup.log` | Logs |
| `venv\` | The Python app's private environment |

## 🧪 Tests

```
tools\Tests.bat
```

or by hand:

```
python -m unittest discover -s tests
node --test tests/query.test.mjs tests/i18n.test.mjs
```

The first line tests the Python side (parsing, quality, problems, export, backup, collections, updates); `query.test.mjs` tests the search language in `app\web\query.js`; `i18n.test.mjs` checks that the English and Persian help of both apps (`app\web\help` and `native\MovieShelf.App\Help`, `en.html` and `fa.html`, one `<section>` per topic) have the same topics, that both apps cover the same topics, and that every menu text has a Persian translation (the `FA` list in `app\web\i18n.js`).

## 📜 Licences

IMDb data is used under IMDb's [non-commercial licence](https://developer.imdb.com/non-commercial-datasets/), for personal use only. Critic scores come from [Wikidata](https://www.wikidata.org/) (CC0) and, optionally, [OMDb](https://www.omdbapi.com/). Plots, photos and collections come from [TMDB](https://www.themoviedb.org/) when you add a key; this product uses the TMDB API but is not endorsed or certified by TMDB.
