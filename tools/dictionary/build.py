"""Dựng từ điển Anh - Việt đóng kèm app.

  python -I -X utf8 tools/dictionary/build.py <raw-wiktextract-data.jsonl.gz> <en_50k.txt> <cmudict.dict> <en-vi.tsv.gz>

Nguồn (xem docs/ASSET_LICENSES.md; hai nguồn đầu là CC BY-SA, CMUdict là BSD):
  nghĩa  https://kaikki.org/viwiktionary/  (Wiktionary tiếng Việt)
  thứ tự https://github.com/hermitdave/FrequencyWords  content/2018/en/en_50k.txt
  phiên âm https://github.com/cmusphinx/cmudict  (giọng Mỹ)
Mỗi dòng: từ <tab> phiên âm <tab> loại|nghĩa <tab> loại|nghĩa. Dòng "=went<tab>go" là dạng bất quy tắc.
"""
import collections, gzip, io, json, os, re, sys

LIMIT = 10000
POS = {'noun': 'n', 'verb': 'v', 'adj': 'adj', 'adv': 'adv', 'prep': 'prep', 'conj': 'conj', 'pron': 'pron',
       'intj': 'interj', 'num': 'num', 'article': 'article', 'det': 'det'}
FORM = re.compile(r'(?:số nhiều|quá khứ|phân từ|ngôi thứ ba|so sánh|cấp hơn|cao cấp|cấp nhất|dạng|cách viết|như)[^.]*?(?:của|là|khác)?\s+([a-z\'-]+)\.?$', re.I)
RUDE = {'fuck', 'fucking', 'fucked', 'fucker', 'motherfucker', 'shit', 'bullshit', 'cunt', 'bitch', 'whore', 'slut', 'dick', 'cock',
        'pussy', 'nigger', 'nigga', 'faggot', 'fag', 'asshole', 'tits', 'wank', 'wanker', 'bastard', 'piss', 'arse', 'damned', 'goddamn', 'cum', 'jap', 'chink'}
SKIP = re.compile(r'giao cấu|từ lóng|tiếng lóng|\+ (up|out|off|in|on|down)|ỉa|\{\{|^xem [a-z]+')
SUFFIX = [('ies', 'y'), ('es', ''), ('es', 'e'), ('s', ''), ('ied', 'y'), ('ed', ''), ('ed', 'e'), ('ing', ''), ('ing', 'e'), ('ly', ''),
          ('er', ''), ('er', 'e'), ('est', ''), ('est', 'e'), ('ier', 'y'), ('iest', 'y')]


def clean(gloss):
    gloss = re.sub(r'\[\[.*?\]\]|\[[^\]]*(\]|$)', '', gloss)
    while re.search(r'\([^()]*\)', gloss): gloss = re.sub(r'\([^()]*\)', '', gloss)
    gloss = re.sub(r'\s+', ' ', re.sub(r'\([^)]*$|[&()!]', '', gloss).replace('...', '')).strip(' .;,')
    parts = [p.strip(' .') for p in re.split(r'[;,]', gloss) if p.strip(' .')]
    out = ''
    for p in dict.fromkeys(parts):
        if len(out) + len(p) > 55 or out.count(',') >= 2: break
        out += (', ' if out else '') + p
    if not out and parts: out = parts[0][:55].rsplit(' ', 1)[0]
    return out[:1].lower() + out[1:] if out and not out[1:2].isupper() else out


def bases(word):
    for end, put in SUFFIX:
        if word.endswith(end) and len(word) - len(end) >= 2:
            stem = word[:-len(end)] + put
            yield stem
            if not put and len(stem) > 3 and stem[-1] == stem[-2]: yield stem[:-1]


VOWELS = dict(AA='ɑː', AE='æ', AH='ʌ', AO='ɔː', AW='aʊ', AY='aɪ', EH='e', ER='ɜːr', EY='eɪ', IH='ɪ', IY='iː', OW='oʊ', OY='ɔɪ', UH='ʊ', UW='uː')
SOUNDS = dict(B='b', CH='tʃ', D='d', DH='ð', F='f', G='ɡ', HH='h', JH='dʒ', K='k', L='l', M='m', N='n', NG='ŋ', P='p', R='r', S='s', SH='ʃ', T='t', TH='θ', V='v', W='w', Y='j', Z='z', ZH='ʒ')
ONSETS = {'PR', 'PL', 'BR', 'BL', 'TR', 'DR', 'KR', 'KL', 'GR', 'GL', 'FR', 'FL', 'THR', 'SHR', 'SP', 'ST', 'SK', 'SM', 'SN', 'SL', 'SW', 'TW', 'KW', 'KY', 'PY', 'BY', 'FY', 'MY', 'HHY', 'VY',
          'SPR', 'STR', 'SKR', 'SPL', 'SKW'}


def to_ipa(phones):
    """Dấu nhấn đặt trước cụm phụ âm đầu dài nhất mà tiếng Anh cho đứng đầu tiếng."""
    out, single = [], sum(p[-1].isdigit() for p in phones) == 1
    for i, p in enumerate(phones):
        if not p[-1].isdigit():
            out.append(SOUNDS[p]); continue
        kind, stress = p[:-1], p[-1]
        out.append({'AH': 'ə', 'ER': 'ər', 'IY': 'i'}.get(kind, VOWELS[kind]) if stress == '0' else VOWELS[kind])
        if stress == '0' or single: continue
        start = i
        while start > 0 and not phones[start - 1][-1].isdigit() and phones[start - 1] != 'NG' and (start == i or ''.join(phones[start - 1:i]) in ONSETS): start -= 1
        out[start] = ('ˈ' if stress == '1' else 'ˌ') + out[start]
    return '/' + ''.join(out) + '/'


def main(source, freq, cmu, target):
    rank = {}
    for i, line in enumerate(io.open(freq, encoding='utf-8')): rank.setdefault(line.split(' ')[0], i)
    fixes = {}
    for line in io.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'sua-nghia.txt'), encoding='utf-8'):
        if ' = ' not in line or line.startswith('#'): continue
        word, text = line.strip().split(' = ', 1)
        senses = []
        for part in text.split('; '):
            m = re.match(r'(n|v|adj|adv|prep|conj|pron|interj|article): (.+)', part)
            if m: senses.append([m[1], m[2]])
            else: senses[-1][1] += ', ' + part
        fixes[word] = senses
    words, ipa, irregular = collections.defaultdict(list), {}, {}
    for line in io.open(cmu, encoding='utf-8'):
        word, *phones = line.split('#')[0].split()
        if '(' not in word: ipa[word] = to_ipa(phones)
    for line in io.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../src/VinaFlash.Application/Content/word-forms.txt'), encoding='utf-8'):
        if line.startswith('#'): continue
        base, *forms = line.split()
        for form in forms: irregular.setdefault(form, base)
    with gzip.open(source, 'rt', encoding='utf-8') as lines:
        for line in lines:
            d = json.loads(line)
            word = d.get('word', '')
            if d.get('lang_code') != 'en' or word not in rank or not re.fullmatch(r"[a-z][a-z'-]*[a-z]|a|i", word): continue
            for sense in d.get('senses') or []:
                gloss = (sense.get('glosses') or [''])[0]
                if sense.get('form_of') or FORM.search(gloss): continue
                text = clean(gloss)
                if ' ' not in text and len(text) > 3 and text in rank: continue  # lấy tiếng Anh giải nghĩa tiếng Anh
                if SKIP.search(gloss): continue
                if text and d.get('pos') in POS: words[word].append([POS[d['pos']], text])
    for word, senses in fixes.items(): words[word] = senses
    chosen = [w for w in sorted(words, key=lambda w: rank.get(w, 10 ** 6))
              if w not in RUDE and not (w in irregular and w not in fixes) and (w in fixes or len(w) > 2)]
    kept = set()
    for word in chosen:
        if len(kept) >= LIMIT: break
        # "books" tra được qua "book" nên không chiếm chỗ; "morning" thì giữ vì "morn" hiếm hơn nhiều
        if word not in fixes and re.search('(s|ed|ing)$', word) and any(b in words and rank.get(b, 10 ** 6) < 2 * rank[word] for b in bases(word)) and not word.endswith('ss'): continue
        kept.add(word)
    kept |= set(fixes)
    rows = []
    for word in sorted(kept):
        merged = collections.OrderedDict()
        for pos, text in words[word]:
            merged.setdefault(pos, [])
            if len(merged[pos]) < 2 and text not in merged[pos]: merged[pos].append(text)
        # "sleep": ngủ hay gặp hơn sự ngủ
        if word not in fixes and 'v' in merged and next(iter(merged)) == 'n' and merged['n'][0].startswith('sự '): merged.move_to_end('v', last=False)
        cells = [f"{pos}|{'; '.join(texts)}" for pos, texts in list(merged.items())[:3]]
        rows.append('\t'.join([word, ipa.get(word, '')] + cells))
    for word, base in sorted(irregular.items()):
        if base in kept and word not in kept: rows.append(f'={word}\t{base}')
    data = '\n'.join(rows).encode('utf-8')
    with open(target, 'wb') as out:
        with gzip.GzipFile(fileobj=out, mode='wb', compresslevel=9, mtime=0) as z: z.write(data)
    print(len(kept), 'từ,', sum(r[0] == '=' for r in rows), 'dạng bất quy tắc,', os.path.getsize(target), 'byte')


main(*sys.argv[1:5])
