// Persian for every guide, hint, explanation and question of the web app. i18n.js holds the menus; this file holds the sentences.
// Nothing in app.js needs wrapping: when the language is Persian, the text of the dialogs, the empty screen and the messages is
// matched by its English wording (GUIDES, or GUIDE_PATTERNS when a number or a name is part of it) and replaced.
// The movie grid and table are never touched, so titles stay as they are.
const GUIDES = {
  // problems
  'These names could not be matched for sure: a different name on IMDb, a wrong year, or several movies with the same title. Confirm the current match, pick another, or search.': 'این نام‌ها با اطمینان تطبیق داده نشدند: نام متفاوت در IMDb، سال اشتباه، یا چند فیلم هم‌نام. تطبیق فعلی را تأیید کنید، دیگری را انتخاب کنید، یا جستجو کنید.',
  'Your movie folder is not set, so only your list is checked. Set it in Settings → General to also find folders with no movie.': 'پوشهٔ فیلم تنظیم نشده است، پس فقط فهرست شما بررسی می‌شود. برای یافتن پوشه‌های بدون فیلم، آن را در تنظیمات ← عمومی مشخص کنید.',
  'Movies you have more than once. Each copy is marked Keep, Lower quality or Same quality. The app never deletes files: copy the names of the extra copies and remove them yourself, or ignore the movie if you want to keep both. If the copies are really different movies (Vol. 1 and Vol. 2, for example), use Fix match on the file that is the wrong movie.': 'فیلم‌هایی که بیش از یک نسخه دارید. هر نسخه با «نگه دارید»، «کیفیت پایین‌تر» یا «کیفیت برابر» مشخص شده است. برنامه هرگز فایلی را پاک نمی‌کند: نام نسخه‌های اضافی را کپی کنید و خودتان حذف کنید، یا اگر هر دو را می‌خواهید فیلم را نادیده بگیرید. اگر نسخه‌ها در واقع فیلم‌های متفاوتی هستند (مثلاً جلد ۱ و ۲)، روی فایل اشتباه «اصلاح تطبیق» را بزنید.',
  'Two or more copies of the same quality, so one is redundant. Often the same movie listed under two different names.': 'دو نسخه یا بیشتر با کیفیت برابر؛ پس یکی اضافه است. اغلب یک فیلم با دو نام متفاوت ثبت شده است.',
  'A better copy is already in your library next to a lower-quality one. The lower one can usually go.': 'کنار نسخهٔ کم‌کیفیت، نسخهٔ بهتری هم دارید. نسخهٔ پایین‌تر معمولاً قابل حذف است.',
  'One dubbed and one original-audio copy. Not redundant, so nothing to remove; ignore them once you have seen them.': 'یک نسخهٔ دوبله و یک نسخه با صدای اصلی. اضافه نیستند و چیزی برای حذف نیست؛ پس از دیدن، نادیده بگیرید.',
  'Files matched to one IMDb title whose names differ by a number (Vol. 1 / Vol. 2, Star Wars 4 / 6) or that look like bonus material. These are probably different movies: press Fix match on the file that is the wrong movie.': 'فایل‌هایی که به یک عنوان IMDb تطبیق خورده‌اند ولی نامشان در یک عدد فرق دارد (Vol. 1 و Vol. 2، یا Star Wars 4 و 6) یا شبیه محتوای اضافه‌اند. احتمالاً فیلم‌های متفاوتی هستند: روی فایل اشتباه «اصلاح تطبیق» را بزنید.',
  'Episodes of a TV series (file names with S01E02, or IMDb says it is a series). They are not copies and are not counted as problems. If one of them is a movie after all, press Not a series.': 'قسمت‌های یک سریال (نام فایل با S01E02، یا IMDb آن را سریال می‌داند). نسخهٔ تکراری نیستند و مشکل حساب نمی‌شوند. اگر یکی از آن‌ها در واقع فیلم است، «سریال نیست» را بزنید.',
  'The same file name found in more than one movie folder (needs your movie folders in Settings). Keep one, remove the others.': 'یک نام فایل در بیش از یک پوشهٔ فیلم پیدا شده است (پوشه‌های فیلم باید در تنظیمات مشخص باشند). یکی را نگه دارید و بقیه را حذف کنید.',
  'Movies where your best copy is SD, 480p or 576p. The most popular come first: the best candidates for an upgrade.': 'فیلم‌هایی که بهترین نسخهٔ شما SD یا 480p یا 576p است. محبوب‌ترین‌ها اول آمده‌اند: بهترین گزینه‌ها برای ارتقا.',
  'No resolution appears in the file name, so quality cannot be compared or checked.': 'در نام فایل وضوح تصویر نیامده، پس کیفیت قابل مقایسه یا بررسی نیست.',
  'Movies where every copy is Farsi-dubbed. Useful if you also want the original audio.': 'فیلم‌هایی که همهٔ نسخه‌هایشان دوبلهٔ فارسی است. اگر صدای اصلی را هم می‌خواهید، به کار می‌آید.',
  'The year in the file name is two or more years from IMDb’s year. The match may be a different movie.': 'سال در نام فایل دو سال یا بیشتر با سال IMDb فرق دارد. ممکن است تطبیق، فیلم دیگری باشد.',
  'The name of the file is not the real name of the film on IMDb: a typo, a missing word, a word that is not part of the name, or another language. The most different names come first. Fix the file name, or use Fix match if it is the wrong film. Files already in Matching (unsure matches) are not repeated here.': 'نام فایل، نام واقعی فیلم در IMDb نیست: غلط تایپی، کلمهٔ افتاده، کلمهٔ اضافه یا زبان دیگر. متفاوت‌ترین‌ها اول آمده‌اند. نام فایل را درست کنید، یا اگر فیلم اشتباه است «اصلاح تطبیق» را بزنید. فایل‌هایی که در «تطبیق» (نامطمئن) هستند اینجا تکرار نمی‌شوند.',
  'The file is named by the film’s original title, not by the name IMDb uses (usually the English one). Nothing is wrong with the match: rename the file if you want its usual name, or ignore the row. Name differs lists files that match neither name.': 'فایل با عنوان اصلی فیلم نام‌گذاری شده، نه نامی که IMDb به کار می‌برد (معمولاً انگلیسی). تطبیق درست است: اگر نام رایج را می‌خواهید فایل را تغییر نام دهید، یا ردیف را نادیده بگیرید. «نام متفاوت» فایل‌هایی را فهرست می‌کند که با هیچ‌کدام یکی نیستند.',
  'IMDb lists these as TV specials or TV shorts, not films. TV series and mini-series are not problems: they are in the Series section of the main list.': 'IMDb این‌ها را ویژه‌برنامه یا فیلم کوتاه تلویزیونی می‌داند، نه فیلم سینمایی. سریال‌ها و مینی‌سریال‌ها مشکل نیستند و در بخش «سریال‌ها»ی فهرست اصلی‌اند.',
  'The file name says one resolution but ffprobe sees a smaller picture: a mislabelled or upscaled file. Needs ffprobe (Settings → General → Movie folders).': 'نام فایل یک وضوح را می‌گوید اما ffprobe تصویر کوچک‌تری می‌بیند: فایل با برچسب اشتباه یا بزرگ‌نمایی‌شده. به ffprobe نیاز دارد (تنظیمات ← عمومی ← پوشه‌های فیلم).',
  'The length of the file is far from IMDb’s runtime: a cut-short download, a different cut, or the wrong movie. Needs ffprobe.': 'طول فایل با مدت فیلم در IMDb خیلی فرق دارد: دانلود ناقص، تدوین دیگر، یا فیلم اشتباه. به ffprobe نیاز دارد.',
  'The Persian title from TMDB is written in Latin letters. Open the movie and use Edit next to Persian to type the right one; your edit is kept.': 'عنوان فارسی دریافتی از TMDB با حروف لاتین نوشته شده است. فیلم را باز کنید و با «ویرایش» کنار «فارسی» عنوان درست را بنویسید؛ ویرایش شما حفظ می‌شود.',
  'Movies with something unusual missing: no poster, no cast, no IMDb rating, no genres or no length. A new film may simply not have them yet; for an old one the match is often wrong, so open the movie or use Revise to check it is the right IMDb title.': 'فیلم‌هایی که چیز غیرمعمولی کم دارند: بدون پوستر، بازیگران، امتیاز IMDb، ژانر یا مدت. فیلم تازه ممکن است هنوز این‌ها را نداشته باشد؛ در فیلم قدیمی اغلب تطبیق اشتباه است، پس فیلم را باز کنید یا با «بازبینی» عنوان IMDb را بررسی کنید.',
  'Movies that are probably matched to the wrong IMDb title: another title with the same name and year has far more votes, is a feature film while the match is a short, video or TV title, or has an IMDb rating while the match has none. Press Use the other title to switch, or open the movie to compare first. Ignore the row when the match is right. Matches you set yourself are not listed.': 'فیلم‌هایی که احتمالاً به عنوان اشتباه IMDb تطبیق خورده‌اند: عنوان دیگری با همان نام و سال رأی بسیار بیشتری دارد، یا فیلم سینمایی است در حالی که تطبیق فیلم کوتاه یا ویدیو یا تلویزیونی است، یا امتیاز دارد و تطبیق ندارد. «استفاده از عنوان دیگر» را بزنید، یا اول فیلم را باز و مقایسه کنید. اگر تطبیق درست است ردیف را نادیده بگیرید. تطبیق‌هایی که خودتان تعیین کرده‌اید فهرست نمی‌شوند.',
  'IMDb has more than one title with the same name and the same year as these movies (a film and its remake or short, two films with one name). The file may belong to the other one: open the movie, compare, and use Fix match or Revise if it is wrong. Ignore the row when the match is right.': 'IMDb بیش از یک عنوان با همین نام و سال دارد (فیلم و بازسازی یا کوتاه آن، دو فیلم هم‌نام). شاید فایل مال دیگری باشد: فیلم را باز و مقایسه کنید و اگر اشتباه است «اصلاح تطبیق» یا «بازبینی» را بزنید. اگر درست است ردیف را نادیده بگیرید.',
  'No poster was found for these. Retry downloads the missing ones from IMDb, or use Add a poster to choose an image file, or paste an image address.': 'برای این‌ها پوستری پیدا نشد. «تلاش دوباره» پوسترهای نبوده را از IMDb دانلود می‌کند، یا با «افزودن پوستر» یک فایل تصویر انتخاب کنید یا نشانی تصویر را بچسبانید.',
  'The folder of this title (in your movie folders) has no video file: it is empty, or holds only junk such as .nfo, .jpg or .url files, or only a sample. Remove the title from your list. This hides it in the library; your list files and folders are not changed, and it stays out of every update. Needs your movie folders in Settings.': 'پوشهٔ این عنوان (در پوشه‌های فیلم) فایل ویدیویی ندارد: خالی است، یا فقط فایل‌های اضافی مانند .nfo و .jpg و .url، یا فقط یک نمونه دارد. عنوان را از فهرست حذف کنید. فقط از کتابخانه پنهان می‌شود؛ فایل‌ها و پوشه‌ها تغییر نمی‌کنند و در به‌روزرسانی‌ها برنمی‌گردد. پوشه‌های فیلم باید در تنظیمات مشخص باشند.',

  // pages: wishlist, collections, rename, backup, lists
  'Movies you want to get or replace with a better copy. Add them from the list check, from Problems → Quality, from Collections, or here.': 'فیلم‌هایی که می‌خواهید تهیه کنید یا با نسخهٔ بهتر جایگزین شوند. از «بررسی فهرست»، «مشکلات ← کیفیت»، «مجموعه‌ها» یا همین‌جا اضافه کنید.',
  'Franchises in your library, and the movies of each that you do not have yet. The list of parts comes from TMDB.': 'مجموعه‌فیلم‌های کتابخانهٔ شما و قسمت‌هایی که هنوز ندارید. فهرست قسمت‌ها از TMDB می‌آید.',
  'A tidy name for every movie file, its subtitles, and the folder of the movie. You choose the pattern and what to rename. Nothing is renamed until you press Rename; a name that is already taken is never renamed over, and the last rename can be undone.': 'نامی مرتب برای هر فایل فیلم، زیرنویس‌ها و پوشهٔ آن. الگو و محدوده را خودتان انتخاب می‌کنید. تا «تغییر نام» را نزنید چیزی عوض نمی‌شود؛ روی نام موجود نوشته نمی‌شود و آخرین تغییر نام قابل برگشت است.',
  'All movies, or only the ones in one folder.': 'همهٔ فیلم‌ها، یا فقط فیلم‌های یک پوشه.',
  'Type your own pattern, or press a field to add it. Empty fields vanish with their brackets. The pattern is kept.': 'الگوی خودتان را بنویسید، یا روی یک فیلد بزنید تا اضافه شود. فیلدهای خالی همراه پرانتزشان حذف می‌شوند. الگو نگه داشته می‌شود.',
  'No video files in this folder.': 'در این پوشه فایل ویدیویی نیست.',
  'No file locations for these movies. Type the folder with their files under What to rename.': 'برای این فیلم‌ها محل فایل مشخص نیست. پوشهٔ فایل‌ها را در «چه چیزی تغییر نام یابد» بنویسید.',
  'The app does not know where your movies are. Type a folder under What to rename, or add your movie folders in Settings → General.': 'برنامه نمی‌داند فیلم‌های شما کجا هستند. یک پوشه در «چه چیزی تغییر نام یابد» بنویسید، یا پوشه‌های فیلم را در تنظیمات ← عمومی اضافه کنید.',
  'One .zip file with what you tick below. Restoring it on this or another PC brings everything back.': 'یک فایل zip با آنچه پایین انتخاب می‌کنید. بازیابی آن در این رایانه یا رایانهٔ دیگر همه چیز را برمی‌گرداند.',
  'Everything in one .zip file: the whole library, all settings and API keys, your list files, the posters and, if you want, the IMDb data. Use it for a complete safety copy or to move to another PC.': 'همه چیز در یک فایل zip: کل کتابخانه، همهٔ تنظیمات و کلیدها، فایل‌های فهرست، پوسترها و در صورت تمایل داده‌های IMDb. برای نسخهٔ پشتیبان کامل یا انتقال به رایانهٔ دیگر.',
  'Your favorites, watched flags, ratings, notes, manual matches, ignored problems, saved views, wishlist and the names in your movie lists. A copy is also saved automatically once a day in data/backups (the last 14 are kept).': 'علاقه‌مندی‌ها، دیده‌شده‌ها، امتیازها، یادداشت‌ها، تطبیق‌های دستی، مشکلات نادیده‌گرفته، نماهای ذخیره‌شده، فهرست خواسته‌ها و نام‌های فهرست‌ها. روزی یک بار هم نسخه‌ای خودکار در data/backups ذخیره می‌شود (۱۴ نسخهٔ آخر می‌ماند).',
  'Stored in the file as plain text. Keep the backup private.': 'به‌صورت متن ساده در فایل ذخیره می‌شود. نسخهٔ پشتیبان را خصوصی نگه دارید.',
  'Can be downloaded again, so it is off by default. Tick it to restore without downloading 1.9 GB.': 'دوباره قابل دانلود است، پس پیش‌فرض خاموش است. اگر روشن کنید، بازیابی بدون دانلود حدود ۲ گیگابایت انجام می‌شود.',
  'A removed list is not deleted: its folder is moved to the removed folder inside the lists folder of the MovieShelf data folder.': 'فهرست حذف‌شده پاک نمی‌شود: پوشهٔ آن به پوشهٔ removed داخل پوشهٔ lists در داده‌های MovieShelf منتقل می‌شود.',
  'No duplicates: every name is new.': 'تکراری نیست: همهٔ نام‌ها تازه‌اند.',
  'Nothing here.': 'چیزی اینجا نیست.',
  'The wishlist is empty.': 'فهرست خواسته‌ها خالی است.',
  'Nothing in this list.': 'در این فهرست چیزی نیست.',
  'No collections known yet.': 'هنوز مجموعه‌ای شناخته نشده است.',
  'Nothing matches. Loosen a setting above.': 'چیزی مطابقت ندارد. یکی از تنظیمات بالا را بازتر کنید.',
  'Nothing to check. Every title is matched.': 'چیزی برای بررسی نیست. همهٔ عنوان‌ها تطبیق دارند.',

  // load list, check list, copy, export, wizard
  'One folder per line. The app goes through them by itself, finds every movie and lists it; it saves and reads them when you leave the box. To bring in a list of names, use the Load list button at the top.': 'هر خط یک پوشه. برنامه خودش آن‌ها را می‌گردد و همهٔ فیلم‌ها را فهرست می‌کند؛ با خروج از کادر ذخیره و خوانده می‌شوند. برای افزودن فهرست نام‌ها از دکمهٔ «بارگذاری فهرست» در بالا استفاده کنید.',
  '.txt with one name per line, or .csv with a name, title + year, or IMDb id column': 'فایل txt با یک نام در هر خط، یا csv با ستون نام، عنوان و سال، یا شناسهٔ IMDb',
  'A folder of list files, or a folder of movies: the names of the video files inside it are loaded. Files are only read, never moved.': 'پوشه‌ای از فایل‌های فهرست، یا پوشهٔ فیلم: نام فایل‌های ویدیویی داخل آن بارگذاری می‌شود. فایل‌ها فقط خوانده می‌شوند و جابه‌جا نمی‌شوند.',
  'Add to current list: they join the lists you already have. Start a new list: your current list files are moved to a previous lists folder (nothing is deleted) and this list takes their place. Movies found in your movie folders stay either way.': '«افزودن به فهرست فعلی»: به فهرست‌های موجود اضافه می‌شوند. «شروع فهرست تازه»: فایل‌های فهرست فعلی به پوشهٔ previous lists می‌روند (چیزی پاک نمی‌شود) و این فهرست جایشان را می‌گیرد. فیلم‌های پوشه‌های فیلم در هر دو حالت می‌مانند.',
  'Reads the video file names inside it and its sub-folders. Files are only read, never moved.': 'نام فایل‌های ویدیویی داخل پوشه و زیرپوشه‌ها را می‌خواند. فایل‌ها فقط خوانده می‌شوند و جابه‌جا نمی‌شوند.',
  'Pick the movies and the columns, then save an Excel or CSV file.': 'فیلم‌ها و ستون‌ها را انتخاب کنید، سپس فایل Excel یا CSV ذخیره کنید.',
  'Same as the search box: genre:horror year:>2000 -zombie': 'مانند کادر جستجو: genre:horror year:>2000 -zombie',
  'Loading the profile…': 'در حال بارگذاری مشخصات…',
  'TMDB has no profile for this person.': 'TMDB برای این شخص مشخصاتی ندارد.',
  'No movies found for this person.': 'فیلمی برای این شخص پیدا نشد.',

  // settings
  'Get one at themoviedb.org → Settings → API.': 'از themoviedb.org ← Settings ← API دریافت کنید.',
  'Get one at omdbapi.com/apikey.aspx (free: 1,000 titles a day; the rest continue on the next update).': 'از omdbapi.com/apikey.aspx دریافت کنید (رایگان: ۱۰۰۰ عنوان در روز؛ بقیه در به‌روزرسانی بعد ادامه می‌یابد).',
  'Ollama runs models on this PC and needs no key; its address is usually http://localhost:11434. The other providers need an account and an API key from their website, and charge for use.': 'Ollama مدل‌ها را روی همین رایانه اجرا می‌کند و کلید نمی‌خواهد؛ نشانی آن معمولاً http://localhost:11434 است. سرویس‌های دیگر به حساب و کلید API از سایتشان نیاز دارند و هزینه دارند.',
  'Anthropic, OpenAI and Google answer a batch within 24 hours (usually much sooner) for half the usual price. MovieShelf saves the answers when they arrive, even after a restart. With other providers, or a model that cannot take a batch, the movies are translated one request at a time.': 'Anthropic و OpenAI و Google پاسخ دسته‌ای را تا ۲۴ ساعت (معمولاً خیلی زودتر) با نصف قیمت می‌دهند. MovieShelf پاسخ‌ها را هنگام رسیدن ذخیره می‌کند، حتی پس از راه‌اندازی دوباره. با سرویس‌های دیگر، فیلم‌ها یکی‌یکی ترجمه می‌شوند.',
  'Only movies not yet translated into this language are sent; the ones already translated are skipped, and a stopped run continues where it ended.': 'فقط فیلم‌هایی که به این زبان ترجمه نشده‌اند فرستاده می‌شوند؛ ترجمه‌شده‌ها رد می‌شوند و کار متوقف‌شده از همان‌جا ادامه می‌یابد.',
  'Translated titles can be shown instead of the usual ones: Settings → Appearance → Movie titles in.': 'می‌توان عنوان‌های ترجمه‌شده را به جای عنوان معمول نشان داد: تنظیمات ← ظاهر ← زبان عنوان فیلم‌ها.',
  '“Update IMDb ratings” downloads only the ratings file (about 8 MB).': '«به‌روزرسانی امتیازها» فقط فایل امتیازها را دانلود می‌کند (حدود ۸ مگابایت).',
  '“Re-download IMDb data” refreshes everything (about 1.9 GB).': '«دانلود دوبارهٔ داده‌های IMDb» همه چیز را تازه می‌کند (حدود ۲ گیگابایت).',
  'What the app does on its own in the background.': 'کارهایی که برنامه خودش در پس‌زمینه انجام می‌دهد.',
  'A short tour of MovieShelf: the navigation, finding movies, fixing problems and the settings worth setting.': 'گشتی کوتاه در MovieShelf: منوها، یافتن فیلم، رفع مشکلات و تنظیمات مهم.',
  'Saved on this computer.': 'روی همین رایانه ذخیره شده است.',
  'Both keys are optional and free. Without them the app still works from the IMDb data.': 'هر دو کلید اختیاری و رایگان‌اند. بدون آن‌ها هم برنامه با داده‌های IMDb کار می‌کند.',
  'Privacy: what you type into AI search, a picture you search with, and the titles and plots you translate are sent to the provider you choose. Your library list, files and notes are not sent.': 'حریم خصوصی: آنچه در جستجوی هوشمند می‌نویسید، تصویری که با آن جستجو می‌کنید، و عنوان‌ها و خلاصه‌هایی که ترجمه می‌کنید به سرویس انتخابی فرستاده می‌شوند. فهرست کتابخانه، فایل‌ها و یادداشت‌ها فرستاده نمی‌شوند.',
  'The AI translates the titles and summaries of many movies at once. They are kept: each movie shows them under Saved translations, search finds movies by their translated titles, and the titles can replace the original ones. Titles and summaries are sent to your AI provider.': 'هوش مصنوعی عنوان و خلاصهٔ فیلم‌های زیادی را یک‌جا ترجمه می‌کند. ترجمه‌ها نگه داشته می‌شوند: هر فیلم آن‌ها را زیر «ترجمه‌های ذخیره‌شده» نشان می‌دهد، جستجو با عنوان ترجمه‌شده هم کار می‌کند و می‌توانند جای عنوان اصلی را بگیرند. عنوان و خلاصه به سرویس هوش مصنوعی شما فرستاده می‌شود.',
  '“Scan list & update” adds new lines from your list files. Manual matches are never overwritten.': '«اسکن فهرست و به‌روزرسانی» خطوط تازهٔ فایل‌های فهرست را اضافه می‌کند. تطبیق‌های دستی هرگز بازنویسی نمی‌شوند.',
  'Only needed if matches look wrong or the IMDb data is damaged.': 'فقط وقتی لازم است که تطبیق‌ها اشتباه به نظر برسند یا داده‌های IMDb خراب شده باشد.',
  'What the last updates did.': 'کارهای آخرین به‌روزرسانی‌ها.',
  'Adds plot, tagline, countries, languages, Persian titles, cast photos and backdrops.': 'خلاصه، شعار، کشورها، زبان‌ها، عنوان فارسی، عکس بازیگران و تصویر پس‌زمینه را اضافه می‌کند.',
  'Fills Rotten Tomatoes and Metacritic scores that Wikidata does not have.': 'امتیازهای Rotten Tomatoes و Metacritic را که Wikidata ندارد پر می‌کند.',
  'ffprobe not found. Install ffmpeg (winget install Gyan.FFmpeg), then restart the app.': 'ffprobe پیدا نشد. ffmpeg را نصب کنید (winget install Gyan.FFmpeg) و برنامه را دوباره باز کنید.',
  '(none set)': '(تنظیم نشده)',

  // downloads and questions
  'MovieShelf needs IMDb’s data: about 2 GB. If your internet is metered or has a data limit, wait until you are on another connection.': 'MovieShelf به داده‌های IMDb نیاز دارد: حدود ۲ گیگابایت. اگر اینترنت شما حجمی یا محدود است، صبر کنید تا به اتصال دیگری وصل شوید.',
  'Download the movie data?': 'داده‌های فیلم دانلود شود؟',
  'Download all IMDb data again?': 'همهٔ داده‌های IMDb دوباره دانلود شود؟',
  'Download': 'دانلود', 'Add': 'افزودن', 'Setting saved': 'تنظیم ذخیره شد',
  'Start a new list?': 'فهرست تازه شروع شود؟',
  'Your current list files are moved to the “previous lists” folder inside your list folder. Nothing is deleted. The new list takes their place. Movies from your movie folders stay.': 'فایل‌های فهرست فعلی به پوشهٔ previous lists داخل پوشهٔ فهرست می‌روند. چیزی پاک نمی‌شود. فهرست تازه جایشان را می‌گیرد. فیلم‌های پوشه‌های فیلم می‌مانند.',
  'Another job is running': 'کار دیگری در حال اجراست',
  'They are hidden from the library and no update brings them back. Your list files and your movie files are not changed.': 'از کتابخانه پنهان می‌شوند و هیچ به‌روزرسانی آن‌ها را برنمی‌گرداند. فایل‌های فهرست و فیلم تغییر نمی‌کنند.',
  'Mark as not on IMDb?': 'به‌عنوان «در IMDb نیست» علامت بخورد؟',
  'This file keeps no IMDb data (no poster, cast or ratings). You can fix it again later.': 'این فایل هیچ دادهٔ IMDb نخواهد داشت (پوستر، بازیگران، امتیاز). بعداً می‌توانید دوباره اصلاح کنید.',
  'The files and folders get the new names shown in the list. A name that is already taken is skipped. You can undo it afterwards.': 'فایل‌ها و پوشه‌ها نام‌های تازهٔ فهرست را می‌گیرند. نام گرفته‌شده رد می‌شود. بعداً قابل برگشت است.',
  'Undo the last rename?': 'آخرین تغییر نام برگردانده شود؟',
  'The files and folders get their old names back.': 'فایل‌ها و پوشه‌ها نام‌های قبلی را پس می‌گیرند.',
  'Restore this backup?': 'این پشتیبان بازیابی شود؟',
  'Favorites, ratings, notes, views and list names from the backup are merged into your library. Nothing is deleted. Names missing from your lists are written back to a list file.': 'علاقه‌مندی‌ها، امتیازها، یادداشت‌ها، نماها و نام فهرست‌ها از پشتیبان با کتابخانه ادغام می‌شوند. چیزی پاک نمی‌شود. نام‌های کم‌شده دوباره در فایل فهرست نوشته می‌شوند.',
  'Re-match everything?': 'همه دوباره تطبیق داده شوند؟',
  'Every automatically matched file is matched again. Matches you set yourself are kept. This takes a few minutes.': 'همهٔ فایل‌های خودکارتطبیق‌شده دوباره تطبیق داده می‌شوند. تطبیق‌های دستی حفظ می‌شوند. چند دقیقه طول می‌کشد.',
  'Only the saved view goes; your movies are not touched.': 'فقط نمای ذخیره‌شده حذف می‌شود؛ فیلم‌ها دست‌نخورده می‌مانند.',
  'Replace your library with this backup?': 'کتابخانه با این پشتیبان جایگزین شود؟',
  'Your current library and the parts you ticked are replaced. A safety copy is saved first, so this can be undone.': 'کتابخانهٔ فعلی و بخش‌های انتخاب‌شده جایگزین می‌شوند. اول نسخهٔ ایمنی ذخیره می‌شود، پس قابل برگشت است.',
  'Restored, with notes': 'بازیابی شد، با توضیحات',

  // fields and tooltips
  'Audio languages': 'زبان‌های صدا',
  'This is the wrong IMDb title, for example one of two movies with the same name and year. Give it another IMDb link or number.': 'این عنوان IMDb اشتباه است، مثلاً یکی از دو فیلم هم‌نام و هم‌سال. پیوند یا شمارهٔ دیگری بدهید.',
  'Take this movie out of your library. Your list files and movie files are not changed.': 'این فیلم از کتابخانه بیرون می‌رود. فایل‌های فهرست و فیلم تغییر نمی‌کنند.',
  'Your notes… (saved automatically)': 'یادداشت‌های شما… (خودکار ذخیره می‌شود)',
  'Go back to the title from TMDB': 'بازگشت به عنوان TMDB',
  'Title and year, or IMDb link / tt-number': 'عنوان و سال، یا پیوند یا شمارهٔ tt از IMDb',
  'Settings sections': 'بخش‌های تنظیمات',
  'Poster: image address or file path': 'پوستر: نشانی تصویر یا مسیر فایل',
  'Image address (https://…) or a file path': 'نشانی تصویر (https://…) یا مسیر فایل',
  'Kinds of problems': 'انواع مشکلات',
  'Read your list files and movie folders again and rebuild this list': 'فایل‌های فهرست و پوشه‌ها دوباره خوانده و این فهرست بازسازی شود',
  'Apply this view': 'اعمال این نما',
  'Title (Year), for example Heat (1995)': 'عنوان (سال)، مثلاً Heat (1995)',
  'Add a movie to the wishlist': 'افزودن فیلم به فهرست خواسته‌ها',
  'Folder path (empty = all movies)': 'مسیر پوشه (خالی = همهٔ فیلم‌ها)',
  'Search titles, people, files…  try  year:1999  rating:>8': 'جستجوی عنوان، افراد، فایل… مثلاً year:1999 rating:>8',
  'Search tips and recent searches': 'نکته‌های جستجو و جستجوهای اخیر',
  'Selected movies': 'فیلم‌های انتخاب‌شده',
  'Rate the selected movies': 'امتیاز دادن به فیلم‌های انتخاب‌شده',
  // headings and buttons of the pages
  'See which movies are new, which you already have, and whether a copy is better or worse quality. Nothing changes until you click “Add”.': 'ببینید کدام فیلم‌ها تازه‌اند، کدام را دارید و کیفیت کدام نسخه بهتر یا بدتر است. تا «افزودن» را نزنید چیزی تغییر نمی‌کند.',
  'A list file': 'یک فایل فهرست',
  'A folder of movies': 'پوشه‌ای از فیلم‌ها',
  'Or type the path of a file or folder': 'یا مسیر فایل یا پوشه را بنویسید',
  'Check': 'بررسی',
  'Or paste names, one per line': 'یا نام‌ها را بچسبانید، هر خط یکی',
  'Check pasted names': 'بررسی نام‌های چسبانده‌شده',
  'Missing movies': 'فیلم‌های کم',
  'Complete': 'کامل',
  'Update': 'به‌روزرسانی',
  'Scan list & update': 'اسکن فهرست و به‌روزرسانی',
  'Update IMDb ratings': 'به‌روزرسانی امتیازهای IMDb',
  'Update RT & Metacritic': 'به‌روزرسانی RT و Metacritic',
  'Retry missing posters': 'تلاش دوباره برای پوسترها',
  'Export': 'خروجی',
  'Export to Excel…': 'خروجی به Excel…',
  'Rename plan…': 'طرح تغییر نام…',
  'People': 'افراد',
  'Whom to scan': 'چه کسانی اسکن شوند',
  'Scan people now': 'اسکن افراد',
  'Scan people automatically after each update': 'اسکن خودکار افراد پس از هر به‌روزرسانی',
  'File details (ffprobe)': 'جزئیات فایل (ffprobe)',
  'Read audio languages, subtitles, length and real picture size with ffprobe': 'خواندن زبان صدا، زیرنویس، مدت و اندازهٔ واقعی تصویر با ffprobe',
  'Read files now': 'خواندن فایل‌ها',
  'Full backup': 'پشتیبان کامل',
  'Save full backup…': 'ذخیرهٔ پشتیبان کامل…',
  'Load full backup…': 'بارگذاری پشتیبان کامل…',
  'Quick backup (your own data only)': 'پشتیبان سریع (فقط داده‌های شما)',
  'Export backup…': 'ذخیرهٔ پشتیبان…',
  'Import backup…': 'بازیابی از پشتیبان…',
  'Restore an automatic backup': 'بازیابی پشتیبان خودکار',
  'Restore': 'بازیابی',
  'Rebuild': 'بازسازی',
  'Re-match everything': 'تطبیق دوبارهٔ همه',
  'Re-download IMDb data': 'دانلود دوبارهٔ داده‌های IMDb',
  'Library': 'کتابخانه',
  'list entries': 'ردیف فهرست',
  'matched to IMDb': 'تطبیق‌یافته با IMDb',
  'unique titles': 'عنوان یکتا',
  'posters': 'پوستر',
  'with cast & crew': 'با عوامل',
  'with RT / Metacritic': 'با RT / Metacritic',
  'Movie folders': 'پوشه‌های فیلم',
  'Add a folder…': 'افزودن پوشه…',
  'Automatic updates': 'به‌روزرسانی خودکار',
  'Download posters from IMDb': 'دانلود پوستر از IMDb',
  'Search IMDb online for titles not found offline': 'جستجوی آنلاین IMDb برای عنوان‌های پیدانشده',
  'Keep IMDb ratings fresh (weekly) and critic scores (monthly)': 'تازه نگه داشتن امتیازهای IMDb (هفتگی) و منتقدان (ماهانه)',
  'Updates': 'به‌روزرسانی برنامه',
  'Check for updates automatically': 'بررسی خودکار نسخهٔ تازه',
  'Install updates automatically': 'نصب خودکار نسخهٔ تازه',
  'Check now': 'اکنون بررسی کن',
  'Introduction': 'معرفی',
  'Show the intro again': 'نمایش دوبارهٔ معرفی',
  'Appearance': 'ظاهر',
  'Theme': 'پوسته',
  'Light, dark, or follow Windows.': 'روشن، تیره یا مطابق Windows.',
  'Light': 'روشن',
  'Dark': 'تیره',
  'System': 'سیستم',
  'Poster size': 'اندازهٔ پوستر',
  'How large movie cards are in the grid.': 'اندازهٔ کارت فیلم‌ها در شبکه.',
  'Small': 'کوچک',
  'Medium': 'متوسط',
  'Large': 'بزرگ',
  'Movie titles in': 'زبان عنوان فیلم‌ها',
  'The language of the titles in the grid, the table and the movie page. A movie without a title in that language shows its usual title. AI translations of titles add more languages (Settings → AI).': 'زبان عنوان‌ها در شبکه، جدول و صفحهٔ فیلم. فیلمی که عنوانی به آن زبان ندارد، عنوان معمولش را نشان می‌دهد. ترجمهٔ هوش مصنوعی زبان‌های بیشتری اضافه می‌کند (تنظیمات ← هوش مصنوعی).',
  'Default layout': 'چیدمان پیش‌فرض',
  'What to rename': 'چه چیزی تغییر نام یابد',
  'Show this folder': 'نمایش این پوشه',
  'Name pattern': 'الگوی نام',
  'Preview': 'پیش‌نمایش',
  'Default pattern': 'الگوی پیش‌فرض',
  'Country & language': 'کشور و زبان',
  'Choose from': 'انتخاب از',
  'Kind of pick': 'نوع پیشنهاد',
  'Length': 'مدت',
  'IMDb rating': 'امتیاز IMDb',
  'Only movies I have not watched': 'فقط فیلم‌های ندیده',
  'Watched': 'دیدم',
  'Pick again': 'پیشنهاد دیگر',
  'Preparing the problem list': 'در حال آماده‌سازی فهرست مشکلات',
  'Looking for problems…': 'در حال جستجوی مشکلات…',
  'Not found': 'پیدا نشد',
  'Ambiguous': 'مبهم',
  'Spelling differs': 'املای متفاوت',
  'No year': 'بدون سال',
  'Online match': 'تطبیق آنلاین',
  'Select all': 'انتخاب همه',
  'Not found on IMDb — the name may be misspelled, or the year in the name is wrong': 'در IMDb پیدا نشد؛ شاید نام غلط نوشته شده یا سال آن نادرست است',
  'Search IMDb…': 'جستجو در IMDb…',
  'Remove from list': 'حذف از فهرست',
  'Not found on IMDb': 'در IMDb پیدا نشد',
  'Possible matches:': 'تطبیق‌های احتمالی:',
  'View': 'مشاهده',
  'Use this': 'استفاده از این',
  'File to folder': 'فایل به پوشه',
  'Now matched to:': 'تطبیق فعلی:',
  'Looks right': 'درست است',
  'movies': 'فیلم',
  'files': 'فایل',
  'average IMDb rating': 'میانگین امتیاز IMDb',
  'watched': 'دیده‌شده',
  'need review': 'نیازمند بررسی',
  'By decade': 'بر اساس دهه',
  'Genres': 'ژانرها',
  'Top directors': 'پرکارترین کارگردانان',
  'Top actors': 'پرکارترین بازیگران',
  'Quality': 'کیفیت',
  'Countries': 'کشورها',
  'Wanted': 'خواسته',
  'Found': 'پیدا شد',
  'All': 'همه',
  'Copy wanted': 'کپی خواسته‌ها',
  'Save as text': 'ذخیره به‌صورت متن',
  'Save as CSV': 'ذخیره به‌صورت CSV',
  'Or maybe:': 'یا شاید:',
  'Several titles share this name and year': 'چند عنوان همین نام و سال را دارند',
  'Off': 'خاموش',
  'Ollama (on this PC)': 'Ollama (روی همین رایانه)',
  'Custom (OpenAI-compatible)': 'دلخواه (سازگار با OpenAI)',
  'Custom (Anthropic-compatible)': 'دلخواه (سازگار با Anthropic)',
  'All movies': 'همهٔ فیلم‌ها',
  'Movies from these years': 'فیلم‌های این سال‌ها',
  'The movies shown now (search and filters)': 'فیلم‌های نمایش‌داده‌شده (جستجو و فیلترها)',
  'Best rated': 'بالاترین امتیاز',
  'Surprise me': 'غافلگیرم کن',
  'Hidden gems': 'گنج‌های پنهان',
  'Any': 'هر کدام',
  'Up to 100 min': 'تا ۱۰۰ دقیقه',
  'Choose a folder…': 'انتخاب پوشه…',
};

// sentences with a number or a name in them
const GUIDE_PATTERNS = [
  [/^Current results \(([\d,]+)\)$/, 'نتایج فعلی ($1)'],
  [/^Whole library \(([\d,]+)\)$/, 'کل کتابخانه ($1)'],
  [/^(\d) and up$/, '$1 و بالاتر'],
  [/^Directors and writers \(([\d,]+) to fetch\)$/, 'کارگردانان و نویسندگان ($1 مورد برای دریافت)'],
  [/^Directors, writers and the first five actors \(([\d,]+) to fetch\)$/, 'کارگردانان، نویسندگان و پنج بازیگر اول ($1 مورد برای دریافت)'],
  [/^Everyone with a credit \(slow: tens of thousands\) \(([\d,]+) to fetch\)$/, 'همهٔ عوامل (کند: ده‌ها هزار) ($1 مورد برای دریافت)'],
  [/^Check for missing movies \((\d+) not checked yet\)$/, 'بررسی فیلم‌های کم ($1 هنوز بررسی نشده)'],
  [/^(\d+) wanted, (\d+) found$/, '$1 خواسته، $2 پیدا شده'],
  [/^total runtime \(([\d,]+) days\)$/, 'مجموع زمان ($1 روز)'],
  [/^Year in the name \((\d+)\) differs from IMDb \((\d+)\)$/, 'سال در نام ($1) با IMDb ($2) فرق دارد'],
  [/^(.+) of disk space is taken by redundant copies \(from your movie folders\)\.$/, '$1 از فضای دیسک را نسخه‌های اضافی گرفته‌اند (طبق پوشه‌های فیلم).'],
  [/^Pick a backup \.zip made by Save a full backup\. It brings back.*$/, 'یک فایل zip ساخته‌شده با «ذخیرهٔ پشتیبان کامل» انتخاب کنید. کتابخانه، تنظیمات، کلیدها، فایل‌های فهرست و پوسترها برمی‌گردند. آنچه در پشتیبان نیست (مانند داده‌های IMDb) بعداً و با اجازهٔ شما دانلود می‌شود.'],
  [/^Pick a backup \.zip made by Save a full backup\. What you choose.*$/, 'یک فایل zip ساخته‌شده با «ذخیرهٔ پشتیبان کامل» انتخاب کنید. آنچه پایین انتخاب می‌کنید جای داده‌های فعلی را می‌گیرد. اول نسخه‌ای از کتابخانه و تنظیمات فعلی در data\\backups ذخیره می‌شود.'],
  [/^The IMDb data \(about 2 GB\) is downloaded to (.+); the search index built from it is imdb_index\.db in the folder above it\.$/, 'داده‌های IMDb (حدود ۲ گیگابایت) در $1 دانلود می‌شود؛ نمایهٔ جستجو imdb_index.db در پوشهٔ بالاتر است.'],
  [/^IMDb ratings are not downloaded yet\.$/, 'امتیازهای IMDb هنوز دانلود نشده‌اند.'],
  [/^IMDb ratings are up to date today\.$/, 'امتیازهای IMDb امروز به‌روز شده‌اند.'],
  [/^IMDb ratings are (\d+) days old\.$/, 'امتیازهای IMDb $1 روز قدیمی‌اند.'],
  [/^ffprobe found\. ([\d,]+) of ([\d,]+) files read(.*)\. Only new or changed.*$/, 'ffprobe پیدا شد. $1 از $2 فایل خوانده شده است. در به‌روزرسانی‌های بعدی فقط فایل‌های تازه یا تغییرکرده خوانده می‌شوند.'],
  [/^Showing the first 120 of ([\d,]+)\.$/, '۱۲۰ مورد اول از $1 نشان داده شده است.'],
  [/^Showing 40 of ([\d,]+)\. The files contain all of them\.$/, '۴۰ مورد از $1 نشان داده شده است. فایل‌ها همه را دارند.'],
  [/^([\d,]+) movies match\.(.*)$/, '$1 فیلم مطابقت دارد.'],
  [/^([\d,]+) videos here could not be identified$/, '$1 ویدیوی این پوشه شناسایی نشد'],
  [/^([\d,]+) movie names found(?: in (\d+) lists)?, ([\d,]+) of them new to your library\.$/, '$1 نام فیلم پیدا شد، $3 تای آن‌ها برای کتابخانه تازه است.'],
  [/^Using your current grouping \((.+)\)$/, 'با گروه‌بندی فعلی ($1)'],
  [/^you have (\d+) of (\d+)$/, '$1 از $2 را دارید'],
  [/^(\d+) in your library, parts not checked$/, '$1 در کتابخانه، قسمت‌ها بررسی نشده'],
  [/^Photos, biographies and full filmographies of directors.*$/, 'عکس، زندگی‌نامه و کارنامهٔ کامل کارگردانان، نویسندگان و بازیگران از TMDB می‌آید. هر مشخصات هنگام باز کردن دریافت می‌شود؛ اسکن آن‌ها را از پیش می‌گیرد تا فوری و بدون اینترنت باز شوند.'],
];

const GUIDE_SKIP = '#grid, #table, script, style, textarea';
const guideOrig = new Map();   // node -> the English it had

function guideText(s) {
  const k = s.replace(/\s+/g, ' ').trim();
  if (!k) return null;
  if (GUIDES[k]) return GUIDES[k];
  for (const [re, fa] of GUIDE_PATTERNS) if (re.test(k)) return k.replace(re, fa);
  return null;
}

function translateGuides(root) {
  if (LANG !== 'fa' || !root || root.nodeType !== 1 || root.closest(GUIDE_SKIP)) return;
  // whole paragraphs first: a sentence with <b> or <span> inside is one entry
  for (const el of [root, ...root.querySelectorAll('p, small, .hint, .sub, .pr-help, .err-box, h2, h3, b')]) {
    if (!el.matches('p, small, .hint, .sub, .pr-help, .err-box, h2, h3, b') || el.closest(GUIDE_SKIP) || el.querySelector('button, input, select, a')) continue;
    const fa = guideText(el.textContent);
    if (fa && el.textContent !== fa) { guideOrig.set(el, el.innerHTML); el.textContent = fa; el.dir = 'rtl'; }
  }
  const walk = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  for (let n = walk.nextNode(); n; n = walk.nextNode()) {
    if (n.parentElement.closest(GUIDE_SKIP)) continue;
    const fa = guideText(n.textContent);
    if (fa && n.textContent.trim() !== fa) { guideOrig.set(n, n.textContent); n.textContent = fa; }
  }
  for (const el of [root, ...root.querySelectorAll('[title], [placeholder], [aria-label]')])
    for (const a of ['title', 'placeholder', 'aria-label']) {
      const v = el.getAttribute(a), fa = v && GUIDES[v.replace(/\s+/g, ' ').trim()];
      if (fa) { if (!el.hasAttribute('data-guide-en-' + a)) el.setAttribute('data-guide-en-' + a, v); el.setAttribute(a, fa); }
    }
}

function restoreGuides() {
  for (const [node, en] of guideOrig) {
    if (node.nodeType === 3) node.textContent = en; else { node.innerHTML = en; node.removeAttribute('dir'); }
  }
  guideOrig.clear();
  for (const a of ['title', 'placeholder', 'aria-label'])
    document.querySelectorAll(`[data-guide-en-${a}]`).forEach(el => { el.setAttribute(a, el.getAttribute('data-guide-en-' + a)); el.removeAttribute('data-guide-en-' + a); });
}

// everything app.js draws later (dialogs, messages, the empty screen) is translated as it appears
function watchGuides() {
  new MutationObserver(records => {
    if (LANG !== 'fa') return;
    for (const r of records) for (const n of r.addedNodes) translateGuides(n.nodeType === 1 ? n : n.parentElement);
  }).observe(document.body, { childList: true, subtree: true });
  new MutationObserver(() => { if (document.documentElement.lang === 'fa') translateGuides(document.body); else restoreGuides(); })
    .observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  translateGuides(document.body);
}
