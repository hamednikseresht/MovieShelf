# Changelog

## 1.0.22 (2026-12-25)

- **Screen readers** now say the title and year of a movie card or table row, and the name of the icon buttons (search tips, AI search,
  language, theme, poster grid, table, reverse order), in English and Persian. Windows app.
- **Setup:** "Full (recommended)" is no longer cut off, and the "Close MovieShelf" button has more room.

## 1.0.21 (2026-12-25)

- **Ask before large downloads.** The app now asks before it downloads the IMDb data or ffprobe, shows the size, and says to wait if the
  connection is metered or limited. Setup says the same beside its download choices. Both apps.
- **Rename works for any folder.** Choosing a folder that is not one of your movie folders no longer says "No movie files here". Undo appears
  right after renaming.
- **Persian from the start.** The app opens in the language chosen in Setup, or Windows' language if there is none. Persian sentences that
  contain "MovieShelf" or "IMDb" now read in the right order. Untranslated text in the first-run wizard, the toolbar, the menu and the guides
  is translated, and the help pages cover the new features in English and Persian.
- Titles for American releases no longer lose "The" (for example "The Matrix"). Titles already stored change after the IMDb data is imported again.
- Fixed: an error box when two windows were opened at once, a clipped line in Setup, an empty library that said it was downloading while it
  waited for your answer, and download choices without a name for screen readers.

## 1.0.20 (2026-12-25)

- **Batch actions in Problems.** Tick rows, or none for every row of the tab: remove the lower-quality copies of many movies at once (the best
  copy stays), copy the names of the files to delete, confirm matches, use the other title, add to the wishlist, ignore or restore. Each change
  asks first. Removing only hides an entry in the library; no file is deleted. Both apps.
- **Rename in the app.** The rename plan can now do the renaming: all movies, one folder, or the movies you ticked in the library. It shows old
  and new names, asks, never writes over an existing name, and can be undone. The library follows the new names. The script, table and name list
  are still there. Another list that uses the same folders does not follow a rename. Both apps.

## 1.0.19 (2026-12-15)

- The IMDb rating, Votes, Rotten Tomatoes and Metacritic filters are now a range: one line with two thumbs, the lowest on the left and the
  highest on the right, instead of "at least" only. All the way right means no upper limit. Both apps; saved views keep both limits.

## 1.0.18 (2026-12-15)

- New in Problems → Other: **Original name**. It lists movies whose file name matches the film's original title but not the name IMDb uses
  (usually the English one), and shows both. Both apps.
- The IMDb rating filter now has a lowest and a highest rating (a second slider, "IMDb rating up to"), not only "at least". Views keep it. Both apps.

## 1.0.17 (2026-12-13)

- Fixed: the "Persian" line on a movie's page said "none" although the AI had translated the title. It now shows the AI translation when you have
  no title of your own and TMDB has none. **Edit** still sets your own title, which wins.
- The same Persian title is used under the posters, in exports and in the search order. Both apps.

## 1.0.16 (2026-12-08)

- Fixed: the Windows app closed when "Half price: send them as one batch" was ticked or unticked.
- An unexpected error in the Windows app now shows a message and the app keeps running.
- Translating: a title the AI hands back untranslated (Latin letters for Persian, Arabic, Russian, Chinese, Japanese or Korean) is no longer
  counted as translated, so Translate asks for it again.
- When nothing is left to translate, the Windows app says how many movies are not matched to IMDb, and where to choose the language of titles.
- The Windows app writes its settings file so that a crash or power cut cannot leave it half written.

## 1.0.15 (2026-12-07)

### 🔧 Fixes
- Windows app: pressing **Translate** in Settings → AI no longer crashes with `COMException 0x8001010E`. The "half price" tick box was read from the background job instead of before it started (#2)
- Windows app: changing **Movie titles in** in Settings → Appearance no longer crashes with "Element not found" (`0x80070490`). The list is no longer emptied and refilled while its drop-down opens (#1)

## 1.0.14 (2026-12-06)

### 🗃️ Lists share what was fetched online (both apps)
- What TMDB, OMDb, Wikidata and the AI gave for a movie or a person is kept once for every list (`data\online.db`): plots, taglines, cast, collections, critic scores, people profiles and photos, and AI translations of titles and summaries. A movie or a person another list already has is filled in at once and never fetched or paid for again; lists made with an earlier version are taken in the first time the app opens
- Person photos moved to the shared `data\people` folder, beside the posters

### 🔧 Fixes
- Settings → Maintenance → People: the profile count and the "to fetch" numbers of **Whom to scan** follow a running scan instead of waiting until Settings is opened again

## 1.0.13 (2026-12-05)

### 🔧 Fixes
- Windows app: the first-run steps no longer close the app without a word when you press **Next** after naming the list (at the first start or for a new list). The error box at the foot of the steps was moved from one step to the next without being taken out of the previous one
- Windows app: the **Internet** step no longer stays on "Checking…" for ever; a check that fails in an unexpected way shows its error instead

## 1.0.12 (2026-12-05)

### 🗃️ Separate lists (both apps)
- Keep several libraries, for example your home collection, the children's films or a friend's disk. Each list has its own movies, list files, movie folders, favorites, notes, ratings, settings, API keys and backups; only the IMDb data and posters are shared, so nothing big is downloaded twice
- The list name sits at the left of the title bar: click it to switch, or press **Alt+1** to **Alt+9**. The Python app switches in place; the Windows app restarts on the other list. A running job is stopped first, after asking
- **New list…** opens the new list with the first-run steps. **Rename or remove lists…** renames a list or removes it; a removed list's folder is moved aside to `lists\removed`, never deleted

### 👋 First-run steps (both apps)
- The first start (and every new list) walks through six steps, with nothing else of the app showing meanwhile: **Name**, **Movies** (a movie folder, a list file or both), **IMDb data** (download now, or **Later** and press Update when ready), **Keys** (optional TMDB and OMDb), **Internet** (checks that the IMDb data can be reached and the keys work) and **Start** (a summary)
- **Load a backup instead** is still on the first step
- With the IMDb data put off, the empty library says so and has an **Update** button

### 📦 Copy movie files (both apps)
- Filter the library (year, director, actor, writer, rating, quality, anything) or select movies, then copy their files to another folder or drive: the copy button in the command bar, **Copy files…** in the selection bar, or **Copy its files to…** in the movie menu
- A movie with a folder of its own is copied as the whole folder, with subtitles and extras; otherwise the file and the same-named files beside it. The dialog shows how many files and how much space first
- The originals are never changed, files already in the destination are skipped (never overwritten), a half-copied file is removed, and the progress shows on the strip with **Stop**

### 🖱️ Movie menu (both apps)
- Right-click a poster or a table row (or press the Menu key or Shift+F10): Open, favorites, watched, My rating, Show in folder, Fix match / Find on IMDb, Open on IMDb, Copy the title, Copy the IMDb link, Copy its files to… and Select. In selection mode it acts on all the selected movies

### 🔤 Movie titles in (both apps)
- **Settings → Appearance → Movie titles in** chooses the language of the titles on the posters, in the table and on the movie page: English (the usual title), the original language, Persian, or any language you have AI title translations in. It moved here from Settings → AI and is saved with the list, so both apps agree

### 🐞 Report a crash on GitHub (both apps)
- An unexpected error is kept, and MovieShelf offers to report it (at once, or at the next start). **Report on GitHub** opens a new issue with the version, the system and the error filled in; your user name is removed from the paths and nothing is sent until you press Submit. **Details** shows the text, **Not now** hides it

### 🔧 Fixes
- The update check at the first start no longer saved the settings early, which made the first-run **Start** fail with "already set up"

### 💸 Half-price batch translation (both apps)
- **Settings → AI → Translate many movies** has **Half price: send them as one batch** (on by default). With Anthropic, OpenAI or Google, all the movies go through the provider's batch API: half the usual price, answered within 24 hours (usually much sooner).
- The answers are saved by themselves when they arrive: the app checks every two minutes, also after it was closed and opened again. The waiting batches are listed with how many requests are answered, a **Cancel** button (what was answered is still saved) and **Check now**.
- Movies waiting in a batch are never sent twice; requests that come back without an answer are translated on the next run.
- With DeepSeek, Ollama or a custom provider, or a model that cannot take a batch (the provider refuses it), the movies are translated one request at a time as before.

## 1.0.11 (2026-12-02)

### 🌐 Translate only what is missing (both apps)
- Translate many movies sends only the movies that are not translated yet into the chosen language. The ones already translated are skipped (tick "Translate again" to redo them).
- The language name no longer has to match exactly: "persian", "Farsi", "fa" and "فارسی" all find the translations saved as "Persian" (also English, Arabic, German, French, Spanish, Turkish, Italian, Russian, Chinese, Japanese and Korean), so a new run never starts again from the beginning.
- The start message says how many movies will be translated and how many are skipped; when everything chosen is translated already, nothing is sent and the app says so.

## 1.0.10 (2026-12-02)

### 🔘 Buttons that show what they do (both apps)
- Four clear roles in dialogs, forms and pages: the main action is a filled accent button, other actions (and Cancel) are neutral with a border, low-priority actions are plain accent text, and destructive ones are red: a red button in a confirm dialog, red text and border inside a list
- Windows dialogs make the main action the default button; Cancel is never the highlighted one, and a red confirm has no default, so Enter never removes anything

### 🤖 Custom AI providers (both apps)
- **Settings → AI:** **Custom (OpenAI-compatible)** and **Custom (Anthropic-compatible)** for OpenRouter, Groq, LM Studio, a company proxy or any service that speaks either API. Type its server address; the key is optional

### 🩺 Problems
- The actions sit in one row under each problem instead of a column on the right: the fix first, then the other actions, Ignore, and Remove from list last. Rows and buttons are a little larger

## 1.0.9 (2026-12-01)

### 👋 First-run intro (both apps)
- A short five-step tour on first use (and once after upgrading): the navigation rail, finding movies, Problems and the settings worth setting. The last step offers automatic updates. **Settings → General → Show the intro again** replays it

### 🔄 Updates from GitHub (both apps)
- MovieShelf asks GitHub for the newest release when it starts (at most once a day; nothing about you or your library is sent) and shows a notice with **What’s new** and **Later**
- **Settings → General → Updates:** check automatically, install automatically, Check now
- **Windows app:** **Install the update** downloads the new setup, checks it against the release’s SHA-256 checksums and runs it silently; with automatic updates it is downloaded during a session and installed at the next start. Windows asks for permission when MovieShelf is installed for all users. A copy not installed with Setup cannot update itself
- **Python app:** **Update now** downloads the new Python version, checks its checksum and replaces the program files (your library and settings stay); **Restart now** starts it. A git clone is told to use `git pull`

### 💿 Windows setup
- **Full (recommended)** is the first choice and selected by default: the IMDb data and ffprobe come with it, so matching, ratings and video quality work from the first start

### 📖 Help and guide
- The in-app Help (English and Persian, both apps) and the guide are rewritten for everything in the app today, with step-by-step instructions, new topics (the intro, getting the optional keys, adding movies, backups, AI, updates) and a guide to getting the free TMDB and OMDb keys

## 1.0.8 (2026-12-01)

### 🐍 Python app: the same Windows 11 redesign
- **Navigation rail** on the left: Library, Watch next, Wishlist, Collections, Statistics, Problems (with its count) and the tools (Check list, Rename plan, Backups); Help and Settings at the foot. The ☰ button opens it with labels; on a narrow window it hides until opened
- **Pages:** Settings, Problems, Statistics, Wishlist, Collections, List check, Rename plan, Help and a person's profile fill the content area next to the rail instead of opening as dialogs. **Back** in the title bar or **Esc** returns to the library; typing a search does too. A movie, Fix match and other short tasks stay dialogs
- **Library page:** a page title with the sections (All, Movies, Series) beside it, and one command bar (Filters, Add movie, Load list, Select, Export); the title bar keeps the search, the language and the theme
- **Fluent look:** Segoe UI Variable (the system font on other systems), a Mica-like base with a layered content area and its rounded corner, the Windows accent colour, 4 px controls and 8 px cards, underlined tabs, and Settings sections as cards
- Persian mirrors the whole layout (the rail moves to the right)

## 1.0.7 (2026-12-01)

### 🪟 Windows app: a Windows 11 redesign
- **Navigation rail** on the left, as in the Windows 11 Photos and Media Player apps: Library, Watch next, Wishlist, Collections, Statistics, Problems (with its count) and the tools (Check list, Rename plan, Backups); Help and Settings at the foot. The ☰ button in the title bar opens it with labels
- **One window:** Problems, Statistics, Wishlist, Collections, the tools, a person's profile, Help and Settings open as pages inside the main window instead of windows of their own. Each page has a Windows 11 page title; **Back** in the title bar or **Esc** returns to the library, which keeps its filters, scroll position and open movie
- **Library page:** a page title and one command bar (Filters, Add movie, Load list, Select, Export, Watch next) in place of the long top toolbar; the title bar keeps the search, the language and the theme
- **Settings** in the Windows 11 Settings style: each section is a card under its heading, aligned with the page title
- Built on the Windows 11 Fluent design: Mica, the Segoe UI Variable type ramp and Segoe Fluent Icons, rounded cards; Persian mirrors the whole layout (the rail moves to the right)

## 1.0.6 (2026-11-28)

### 📚 Translate many movies (both apps)
- **Settings → AI → Translate many movies:** titles and/or summaries of all movies, a range of years or the movies shown now, into any language. Runs in the background with progress and **Stop**; a stopped run continues where it left off
- Translations are kept in the library: every movie lists its **Saved translations** (one button per language), search finds movies by their translated titles, and **Show titles in** shows the translated titles everywhere
- The one-movie **Translate** no longer overwrites a translated title, and both kinds share the same store

### 🖼️ Search by picture (both apps)
- In the AI search box: **Search by picture…** with a poster, a scene, a cover or a photo of a list
- Windows reads the text with its built-in OCR (offline) and finds the films of your library whose titles are written there, so it works without AI too
- An AI model that understands pictures (Claude, OpenAI, Gemini, an Ollama vision model) recognises the film from the picture itself

## 1.0.5 (2026-11-28)

### 🎯 Serious mismatch (both apps)
- New list under **Problems → Other**: movies that are probably matched to the wrong IMDb title. Another title with the same name and year has far more votes (at least 500, and 5 times the votes of the match), is a feature film while the match is a short, video or TV title, or has an IMDb rating while the match has none. Matches you set yourself are left out
- **Use the other title** switches the movie to that title in one click and fetches its details; **View the other title** opens it on IMDb first
- **Same name and year** now lists every other IMDb title with the same name and year (it showed at most five), each with its type and votes

### 🪟 Windows app
- **Settings** opens inside the main window, over a dimmed background, instead of as a separate window. There is only ever one; Esc or the close button closes it

## 1.0.4 (2026-11-19)

### 🤖 AI (optional, both apps)
- **Settings → AI:** choose Anthropic (Claude), OpenAI, DeepSeek, Google (Gemini) or Ollama (on your own PC), paste the key, pick a model (**List models**), **Test & save**
- **AI search:** the **AI** button next to the search box turns a request in plain words into a search; for a theme or “films like …” it shows the films it names that you own
- **Translate:** plots and taglines into Persian (or any language you set); translations are kept
- The search language accepts a list of IMDb ids: `id:tt0113277,tt0068646`

### ⚡ Faster
- Windows app: the spelling suggestions in Problems are ready in about 5 s instead of 12 s on a 7,000-movie library (the IMDb name buckets load in parallel; same suggestions)

## 1.0.3 (2026-11-19)

### ⚡ Faster
- **Problems** opens much faster: the *Same name and year* check now uses the IMDb index's name keys and remembers its answers (on a 7,000-movie library the problem list went from about 7 s to under 1 s; the Windows Problems window shows its list in 0.5 s instead of 5.4 s)
- **Remove from list** in Problems: the row disappears at once, and the lists refresh in the background (both apps)
- Python app: the problem list no longer waits for a running update, and the spelling suggestions are prepared in the background when the app starts
- Windows app: the numbers in **Settings** and on the toolbar badges no longer wait for a running update

## 1.0.2 (2026-11-15)

### 🐍 Python app
- Everything new in 1.0.1 is now in the Python app too: **Add movie** (top bar), **Revise IMDb match** (in a movie's details), and the **Missing data** and **Same name and year** lists under Problems → Other

### 🪟 Windows app
- Problem lists sort exactly like the Python app (titles starting with İ)
- Python and Windows apps are checked against each other on the new lists (275 Windows tests, 92 Python tests)

## 1.0.1 (2026-11-12)

### 🪟 Windows app
- **Add movie**: add one movie by its IMDb link or `tt` number
- **Revise IMDb match** button in a movie's details: give the movie (all its files) another IMDb title by link, number or search
- Problems → Other: new **Missing data** list (no poster, cast, rating, genres or length) and **Same name and year** list (IMDb has other titles with the same name and year)

## 1.0.0 (first public release)

The first public release of **MovieShelf** (the new name of MovieDB).

### 🪟 Windows app
- Native WinUI 3 app for Windows 10 (1809+) and Windows 11, no other software needed
- One-file setup and uninstall wizard in English and Persian (just me, all users, or portable; silent install with `/S`)
- Poster grid and table, search language, filters, saved views, movie and person windows
- **Load list** (`.txt`, `.csv`, a folder of lists or a folder of movies) with a preview of repeated, existing and similar names; add to the current list or start a new one (old lists go to `previous lists`, nothing is deleted)
- Movie folders are a source of movies: every video found is listed and goes away with its file
- **Problems** window: matching, duplicates, quality and more, with Fix match per file, a Google search link and *Show in folder*
- **Rename plan** with your own pattern (`{title} {year} {res} {src} {codec} {dub} {edition} {group} {imdb}`) for videos, subtitles and folders; never renames over an existing name
- Check a list, wishlist, collections, statistics, Watch next, Excel and CSV export
- Quick backup (now with removed titles and your lists) and full backup with restore; backups made by MovieDB restore fine

### 🐍 Python app
- The same library on Windows, macOS and Linux (`run.sh`, `Setup.bat`), in its own window or your browser

### 📝 Docs
- Full guide, Windows install guide, Python guide, build guide
