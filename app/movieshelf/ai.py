"""Settings -> AI: search in plain words and plot translation through the AI provider the user chooses.
Anthropic (Messages API), OpenAI and DeepSeek (chat completions), Google (Gemini generateContent) and Ollama on this PC
(/api/chat), all over plain HTTPS with the standard library: one small request per feature, no extra package.
The same keys, request shapes and prompts as the Windows app (MovieShelf.Core/Ai.cs)."""
import base64
import json
import os
import re
import subprocess
import sys
import tempfile
import urllib.error
import urllib.parse
import urllib.request

from .online import UA

# key, label, default model, needs a key, default address
PROVIDERS = [
    ('anthropic', 'Anthropic (Claude)', 'claude-opus-5-5', True, 'https://api.anthropic.com'),
    ('openai', 'OpenAI', '', True, 'https://api.openai.com/v1'),
    ('deepseek', 'DeepSeek', 'deepseek-chat', True, 'https://api.deepseek.com'),
    ('google', 'Google (Gemini)', '', True, 'https://generativelanguage.googleapis.com/v1beta'),
    ('ollama', 'Ollama (on this PC)', '', False, 'http://localhost:11434'),
    # any service that speaks the OpenAI or the Anthropic API (OpenRouter, Groq, LM Studio, a company proxy …): the address is required,
    # the key optional
    ('openai_compat', 'Custom (OpenAI-compatible)', '', False, ''),
    ('anthropic_compat', 'Custom (Anthropic-compatible)', '', False, ''),
]
CUSTOM = {'openai_compat', 'anthropic_compat'}
BY_KEY = {p[0]: p for p in PROVIDERS}

SEARCH_PROMPT = '''You turn a request for a personal movie library into the library's search language. Reply with one JSON object only:
{"query": "...", "imdb": ["tt0000000", ...], "note": "..."}

The search language (all parts must match):
- free words match titles, people and file names; "exact phrase"; -word leaves it out
- year:1999  year:1990-1999  year:>2010   runtime:<100 (minutes)   rating:>8 (IMDb)   votes:>50k   rt:>90 (Rotten Tomatoes)   mc:>70 (Metacritic)   myrating:>=8
- genre:comedy  dir:nolan  writer:kaufman  actor:pitt  person:name  country:france  lang:persian  collection:"star wars"  type:series
- res:4k res:1080p  src:bluray  codec:x265  audio:dts  sub:persian
- is:fav is:watched is:unwatched is:dubbed is:dual is:hdr is:4k is:top is:noposter   has:poster has:plot has:rt has:cast has:notes
Field values are words, not regular expressions. Use only these fields; put anything else as free words or leave it out.

Rules:
- "query": the search that fits the request, using the fields above. An empty string when the request only names films or a theme.
- "imdb": when the request names films, or asks for a theme, plot, mood or "films like X" that the fields cannot express, list up to 40 IMDb ids
  (tt numbers) of well-known films that fit, only ids you are sure of. Otherwise an empty list.
- "note": one short sentence, in the language of the request, saying what you searched for.'''


IMAGE_NOTE = ('\nThe request is a picture (a poster, a scene, a cover or a photo of a list). Name the film or films it shows. '
              'Text read from the picture by OCR (may be wrong or empty): {ocr}')
IMAGE_ASK = 'Which film or films does this picture show?'
# Other names of the same language, so a translation saved as "Persian" is found when the user types "Farsi", "fa" or "فارسی"
LANG_ALIASES = {'fa': 'Persian', 'farsi': 'Persian', 'persian': 'Persian', 'فارسی': 'Persian', 'پارسی': 'Persian',
                'en': 'English', 'english': 'English', 'ar': 'Arabic', 'arabic': 'Arabic', 'عربی': 'Arabic',
                'de': 'German', 'german': 'German', 'deutsch': 'German', 'fr': 'French', 'french': 'French', 'français': 'French',
                'es': 'Spanish', 'spanish': 'Spanish', 'español': 'Spanish', 'tr': 'Turkish', 'turkish': 'Turkish', 'türkçe': 'Turkish',
                'it': 'Italian', 'italian': 'Italian', 'ru': 'Russian', 'russian': 'Russian', 'zh': 'Chinese', 'chinese': 'Chinese',
                'ja': 'Japanese', 'japanese': 'Japanese', 'ko': 'Korean', 'korean': 'Korean'}


def lang_name(lang):
    """The usual name of a language the user typed: spaces tidied, a known other name ("farsi", "fa") becomes "Persian"."""
    lang = ' '.join((lang or '').split())
    return LANG_ALIASES.get(lang.casefold(), lang)


VISION = {'anthropic', 'openai', 'google', 'ollama', 'openai_compat', 'anthropic_compat'}  # providers whose models can read a picture (DeepSeek's chat model cannot)
IMAGE_TYPES = {'.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.png': 'image/png', '.webp': 'image/webp', '.gif': 'image/gif', '.bmp': 'image/bmp'}
MAX_IMAGE = 8 * 1024 * 1024

TITLE_CHUNK, PLOT_CHUNK = 40, 8  # films per request in a batch translation


def title_prompt(lang):
    return (f'You translate movie titles into {lang}. For each film give the title it is known by in {lang} (its official release title there, '
            'if it has one), otherwise a faithful translation. Keep the year out of the title. Reply with one JSON object only: '
            '{"items": [{"id": "...", "title": "..."}, ...]} with the same ids.')


def plot_prompt(lang):
    return (f'You translate movie descriptions into {lang}. Keep names of people and films as they are usually written in {lang}. '
            'Reply with one JSON object only: {"items": [{"id": "...", "plot": "...", "tagline": "..."}, ...]} with the same ids '
            '(an empty string for a part that was empty).')


class AiError(ValueError):
    pass


def _current_claude(m):  # Claude models that take output_config.effort
    return bool(re.match(r'^claude-(opus|sonnet|fable|mythos|haiku)-5', m))


def _fallback_claude(m):  # Claude models with the server-side refusal fallback ("default" picks one by refusal category)
    return bool(re.match(r'^claude-(opus-5|sonnet-5-5|fable-5-[12])', m))


def _error_text(body):
    try:
        n = json.loads(body)
        e = n.get('error') if isinstance(n, dict) else None
        m = e.get('message') if isinstance(e, dict) else e if isinstance(e, str) else (n.get('message') if isinstance(n, dict) else None)
        return f' – {m}' if m else ''
    except ValueError:
        return f' – {body[:200]}' if body else ''


def json_in(text):
    """The first JSON object in a model's answer (some wrap it in a code fence or a sentence)."""
    a, b = text.find('{'), text.rfind('}')
    if a < 0 or b <= a:
        return None
    try:
        o = json.loads(text[a:b + 1])
        return o if isinstance(o, dict) else None
    except ValueError:
        return None


class Client:
    def __init__(self, provider, key='', model='', url='', opener=None):
        p = BY_KEY.get(provider or '')
        if not p:
            raise AiError('Choose an AI provider in Settings → AI first.')
        self.p = p
        self.key = (key or '').strip()
        self.model = (model or '').strip() or p[2]
        self.url = ((url or '').strip() or p[4]).rstrip('/')
        self.open = opener or urllib.request.urlopen  # tests pass their own
        if p[3] and not self.key:
            raise AiError(f'Add your {p[1]} API key in Settings → AI.')
        if p[0] in CUSTOM and not self.url:
            raise AiError('Type the address of your custom provider in Settings → AI.')

    def _call(self, url, body=None, headers=None, timeout=120):
        h = {'User-Agent': UA, 'Accept': 'application/json', **(headers or {})}
        data = None
        if body is not None:
            data = json.dumps(body).encode('utf-8')
            h['Content-Type'] = 'application/json'
        req = urllib.request.Request(url, data=data, headers=h, method='POST' if body is not None else 'GET')
        try:
            with self.open(req, timeout=timeout) as r:
                return json.loads(r.read().decode('utf-8') or '{}')
        except urllib.error.HTTPError as e:
            raise AiError(f'{self.p[1]}: HTTP {e.code}{_error_text(e.read().decode("utf-8", "replace"))}')
        except (urllib.error.URLError, OSError) as e:
            raise AiError(f'{self.p[1]} could not be reached: {getattr(e, "reason", e)}')

    def ask(self, system, user, max_tokens=4000, image=None):
        """One question, one answer (text). image: (bytes, media type) sent with the question, for providers in VISION."""
        if not self.model:
            raise AiError(f'Choose a model for {self.p[1]} in Settings → AI (press “List models”).')
        k = self.p[0]
        if image and k not in VISION:
            raise AiError(f'{self.p[1]} cannot read pictures.')
        b64, mt = (base64.b64encode(image[0]).decode('ascii'), image[1]) if image else (None, None)
        if k in ('anthropic', 'anthropic_compat'):
            h = {'anthropic-version': '2026-10-21', **({'x-api-key': self.key} if self.key else {})}
            content = [{'type': 'image', 'source': {'type': 'base64', 'media_type': mt, 'data': b64}}, {'type': 'text', 'text': user}] if image else user
            body = {'model': self.model, 'max_tokens': max_tokens, 'system': system, 'messages': [{'role': 'user', 'content': content}]}
            official = k == 'anthropic'   # effort and the refusal fallback exist on Anthropic's own API only
            if official and _current_claude(self.model):
                body['output_config'] = {'effort': 'low'}  # short, simple tasks: quick answers
            if official and _fallback_claude(self.model):
                h['anthropic-beta'] = 'server-side-fallback-2026-07-01'
                body['fallbacks'] = 'default'
            r = self._call(self.url + '/v1/messages', body, h)
            if r.get('stop_reason') == 'refusal':
                raise AiError('Claude declined this request.')
            return ''.join(b.get('text') or '' for b in r.get('content') or [] if b.get('type') == 'text')
        if k in ('openai', 'deepseek', 'openai_compat'):
            content = [{'type': 'text', 'text': user}, {'type': 'image_url', 'image_url': {'url': f'data:{mt};base64,{b64}'}}] if image else user
            body = {'model': self.model, 'messages': [{'role': 'system', 'content': system}, {'role': 'user', 'content': content}]}
            r = self._call(self.url + '/chat/completions', body, {'Authorization': 'Bearer ' + self.key} if self.key else {})
            return ((r.get('choices') or [{}])[0].get('message') or {}).get('content') or ''
        if k == 'google':
            m = self.model[7:] if self.model.startswith('models/') else self.model
            parts = ([{'inline_data': {'mime_type': mt, 'data': b64}}] if image else []) + [{'text': user}]
            body = {'systemInstruction': {'parts': [{'text': system}]}, 'contents': [{'role': 'user', 'parts': parts}]}
            r = self._call(f'{self.url}/models/{urllib.parse.quote(m)}:generateContent', body, {'x-goog-api-key': self.key})
            parts = (((r.get('candidates') or [{}])[0].get('content') or {}).get('parts')) or []
            return ''.join(p.get('text') or '' for p in parts)
        msg = {'role': 'user', 'content': user, **({'images': [b64]} if image else {})}
        body = {'model': self.model, 'stream': False, 'messages': [{'role': 'system', 'content': system}, msg]}
        r = self._call(self.url + '/api/chat', body, timeout=300)
        return (r.get('message') or {}).get('content') or ''

    def models(self):
        """The models this key can use, as the provider lists them."""
        k = self.p[0]
        if k in ('anthropic', 'anthropic_compat'):
            r = self._call(self.url + '/v1/models?limit=100', headers={'anthropic-version': '2026-10-21', **({'x-api-key': self.key} if self.key else {})}, timeout=30)
            names = [m.get('id') for m in r.get('data') or []]
        elif k in ('openai', 'deepseek', 'openai_compat'):
            r = self._call(self.url + '/models', headers={'Authorization': 'Bearer ' + self.key} if self.key else {}, timeout=30)
            names = [m.get('id') for m in r.get('data') or []]
        elif k == 'google':
            r = self._call(self.url + '/models?pageSize=200', headers={'x-goog-api-key': self.key}, timeout=30)
            names = [(m.get('name') or '').replace('models/', '') for m in r.get('models') or []
                     if 'generateContent' in (m.get('supportedGenerationMethods') or ['generateContent'])]
        else:
            r = self._call(self.url + '/api/tags', timeout=30)
            names = [m.get('name') for m in r.get('models') or []]
        return list(dict.fromkeys(n for n in names if n))


def search(client, request, genres=(), image=None, ocr=''):
    """AI search: {'query', 'imdb': [tt...], 'note'}. With image (bytes, media type) the request is the picture."""
    if not image and not (request or '').strip():
        raise AiError('Type what you are looking for.')
    extra = ('\nGenres in this library: ' + ', '.join(list(genres)[:60])) if genres else ''
    if image:
        extra += IMAGE_NOTE.format(ocr=ocr or '(none)')
    o = json_in(client.ask(SEARCH_PROMPT + extra, IMAGE_ASK if image else request.strip(), 4000, image=image))
    if o is None:
        raise AiError('The AI did not answer in the expected form. Try again or rephrase.')
    ids = []
    for x in o.get('imdb') or []:
        if isinstance(x, str) and re.fullmatch(r'tt\d{5,9}', x):
            t = f'tt{int(x[2:]):07d}'
            if t not in ids:
                ids.append(t)
    return {'query': str(o.get('query') or '').strip(), 'imdb': ids[:40], 'note': str(o.get('note') or '').strip()}


def translate(client, lang, plot, tagline):
    """(plot, tagline) in the language asked for."""
    system = (f'You translate movie descriptions into {lang}. Keep names of people and films as they are usually written in {lang}. '
              'Reply with one JSON object only: {"plot": "...", "tagline": "..."} (an empty string for a part that was empty).')
    user = json.dumps({'plot': plot or '', 'tagline': tagline or ''}, ensure_ascii=False)
    o = json_in(client.ask(system, user, 8000))
    if o is None:
        raise AiError('The AI did not answer in the expected form. Try again.')
    return str(o.get('plot') or '').strip(), str(o.get('tagline') or '').strip()


def _items(answer):
    o = json_in(answer)
    items = o.get('items') if o else None
    if not isinstance(items, list):
        raise AiError('The AI did not answer in the expected form.')
    return {str(x.get('id')): x for x in items if isinstance(x, dict) and x.get('id')}


def translate_titles(client, lang, items):
    """items: [{'id', 'title', 'orig', 'year'}] -> {id: title in lang} (only non-empty answers for the ids asked)."""
    got = _items(client.ask(title_prompt(lang), json.dumps({'items': items}, ensure_ascii=False), 4000))
    ids = {x['id'] for x in items}
    return {i: str(x.get('title') or '').strip() for i, x in got.items() if i in ids and str(x.get('title') or '').strip()}


def translate_plots(client, lang, items):
    """items: [{'id', 'title', 'plot', 'tagline'}] -> {id: (plot, tagline)} in lang."""
    got = _items(client.ask(plot_prompt(lang), json.dumps({'items': items}, ensure_ascii=False), 12000))
    ids = {x['id'] for x in items}
    out = {}
    for i, x in got.items():
        p, t = str(x.get('plot') or '').strip(), str(x.get('tagline') or '').strip()
        if i in ids and (p or t):
            out[i] = (p, t)
    return out


def image_type(name):
    return IMAGE_TYPES.get(os.path.splitext(name or '')[1].lower())


def ocr_words(text):
    """The text OCR found as a plain search: words of 2+ letters or digits, at most 8."""
    return ' '.join(re.findall(r'[^\W_]{2,}', text or '')[:8])


# Windows OCR (Windows.Media.Ocr) through Windows PowerShell 5.1, which can call WinRT; no Python package needed.
# The picture's path comes in an environment variable, so nothing from outside is pasted into the script.
_OCR_PS = r"""
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Wait-Op($op, $type) { $t = $asTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(-1) | Out-Null; $t.Result }
[void][Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
[void][Windows.Media.Ocr.OcrEngine, Windows.Foundation, ContentType = WindowsRuntime]
[void][Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics, ContentType = WindowsRuntime]
$file = Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync($env:MOVIESHELF_OCR_FILE)) ([Windows.Storage.StorageFile])
$stream = Wait-Op ($file.OpenAsync([Windows.Storage.FileAccessMode]::Read)) ([Windows.Storage.Streams.IRandomAccessStream])
$dec = Wait-Op ([Windows.Graphics.Imaging.BitmapDecoder]::CreateAsync($stream)) ([Windows.Graphics.Imaging.BitmapDecoder])
$max = [Windows.Media.Ocr.OcrEngine]::MaxImageDimension
$scale = [Math]::Min([Math]::Max(1.0, 1600.0 / [Math]::Max($dec.PixelWidth, $dec.PixelHeight)), $max / [Math]::Max($dec.PixelWidth, $dec.PixelHeight))
$tr = New-Object Windows.Graphics.Imaging.BitmapTransform
$tr.ScaledWidth = [uint32][Math]::Floor($dec.PixelWidth * $scale); $tr.ScaledHeight = [uint32][Math]::Floor($dec.PixelHeight * $scale)
$bmp = Wait-Op ($dec.GetSoftwareBitmapAsync([Windows.Graphics.Imaging.BitmapPixelFormat]::Bgra8, [Windows.Graphics.Imaging.BitmapAlphaMode]::Premultiplied, $tr, [Windows.Graphics.Imaging.ExifOrientationMode]::RespectExifOrientation, [Windows.Graphics.Imaging.ColorManagementMode]::DoNotColorManage)) ([Windows.Graphics.Imaging.SoftwareBitmap])
$eng = [Windows.Media.Ocr.OcrEngine]::TryCreateFromUserProfileLanguages()
if ($null -eq $eng) { $eng = [Windows.Media.Ocr.OcrEngine]::TryCreateFromLanguage((New-Object Windows.Globalization.Language 'en-US')) }
$res = Wait-Op ($eng.RecognizeAsync($bmp)) ([Windows.Media.Ocr.OcrResult])
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$res.Lines | ForEach-Object { $_.Text }
"""


def ocr(data, suffix='.png'):
    """The text Windows OCR reads in a picture ('' elsewhere, or when it cannot read it)."""
    if sys.platform != 'win32':
        return ''
    fd, path = tempfile.mkstemp(suffix=suffix)
    try:
        with os.fdopen(fd, 'wb') as f:
            f.write(data)
        ps = os.path.join(os.environ.get('SystemRoot', r'C:\Windows'), 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe')
        r = subprocess.run([ps, '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-Command', _OCR_PS],
                           capture_output=True, timeout=60, env={**os.environ, 'MOVIESHELF_OCR_FILE': path},
                           creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
        return r.stdout.decode('utf-8', 'replace').strip() if r.returncode == 0 else ''
    except (OSError, subprocess.SubprocessError):
        return ''
    finally:
        try:
            os.remove(path)
        except OSError:
            pass
