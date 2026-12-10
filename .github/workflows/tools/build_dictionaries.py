#!/usr/bin/env python3
"""Downloads and normalizes permitted UK & EN dictionaries into src/UASwitcher/Data/."""
import io
import re
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT / "src" / "UASwitcher" / "Data"
UK_URL = "https://github.com/slavkaa/ukraine_dictionary/raw/refs/heads/master/Full_pack_v.10.zip"
EN_URL = "https://raw.githubusercontent.com/dwyl/english-words/master/words_alpha.txt"

UK_ROW_RE = re.compile(r"^\(\d+,\s*'([^']+)'")
UK_WORD_RE = re.compile(r"^[а-яіїєґ][а-яіїєґ'-]{0,46}[а-яіїєґ]$|^[а-яіїєґ]$")
EN_WORD_RE = re.compile(r"^[a-zA-Z'-]{1,48}$")

# Rare/abbreviated UK tokens that collide directly with top-frequency English words
UK_COLLISION_EXCLUDE = {"кув", "еру", "нуі", "тщ", "іше", "іру"}

CORE_UK_WORDS = {
    "в", "у", "і", "й", "з", "із", "зі", "о", "об", "не", "ні", "та", "ж", "же", "би", "б",
    "а", "але", "чи", "або", "бо", "як", "що", "щоб", "щоби", "якщо", "хоча", "хоч", "адже",
    "навіть", "лише", "тільки", "вже", "уже", "ще", "ось", "от", "ну", "так", "ні", "де", "тут",
    "там", "куди", "звідки", "коли", "чому", "навіщо", "для", "без", "при", "про", "під", "над",
    "між", "через", "після", "перед", "біля", "коло", "до", "на", "за", "по", "від", "я", "ти",
    "він", "вона", "воно", "ми", "ви", "вони", "мене", "мені", "мною", "тебе", "тобі", "тобою",
    "його", "йому", "ним", "її", "їй", "нею", "нас", "нам", "нами", "вас", "вам", "вами", "їх",
    "їм", "ними", "себе", "собі", "собою", "мій", "моя", "моє", "мої", "мого", "моєму", "моїм",
    "твій", "твоя", "твоє", "твої", "свій", "своя", "своє", "свої", "наш", "наша", "наше", "наші",
    "ваш", "ваша", "ваше", "ваші", "цей", "ця", "це", "ці", "цього", "цьому", "цим", "цій",
    "той", "та", "те", "ті", "того", "тому", "тим", "тієї", "хто", "кого", "кому", "ким", "чий",
    "версія", "архів", "абонент", "абсолютно", "безкоштовно", "важливо", "з'єднання", "привіт",
    "друже", "дякую", "будь", "ласка", "добре", "погано", "гаразд", "звісно", "звичайно"
}

CORE_EN_WORDS = {
    "a", "i", "to", "in", "on", "is", "it", "of", "at", "by", "or", "an", "as", "be", "do",
    "go", "he", "if", "me", "my", "no", "ok", "so", "up", "us", "we", "hi", "hey", "hello",
    "yes", "not", "the", "and", "for", "are", "but", "you", "all", "can", "had", "her", "was",
    "one", "our", "out", "day", "get", "has", "him", "his", "how", "man", "new", "now", "old",
    "see", "two", "way", "who", "boy", "did", "its", "let", "put", "say", "she", "too", "use",
    "red", "black", "blue", "green", "white"
}


def build_uk():
    out = DATA_DIR / "uk_words.txt"
    words = set(CORE_UK_WORDS)
    if out.exists():
        for line in out.read_text(encoding="utf-8", errors="ignore").splitlines():
            t = line.strip().lower().replace("’", "'")
            if UK_WORD_RE.match(t) and t not in UK_COLLISION_EXCLUDE:
                words.add(t)

    print("Downloading Ukrainian dictionary archive...")
    raw = urllib.request.urlopen(UK_URL, timeout=90).read()
    with zipfile.ZipFile(io.BytesIO(raw)) as outer:
        with zipfile.ZipFile(io.BytesIO(outer.read("v.10/Word.v.10.zip"))) as inner:
            with inner.open("Word.v.10.sql") as sql_file:
                for raw_line in sql_file:
                    line = raw_line.decode("utf-8", errors="ignore").lstrip()
                    m = UK_ROW_RE.match(line)
                    if not m:
                        continue
                    token = m.group(1).strip().lower().replace("’", "'").replace("`", "'")
                    if UK_WORD_RE.match(token) and token not in UK_COLLISION_EXCLUDE:
                        words.add(token)

    words -= UK_COLLISION_EXCLUDE
    out.write_text("\n".join(sorted(words)) + "\n", encoding="utf-8")
    print(f"Wrote {len(words)} Ukrainian words to {out}")


def build_en():
    out = DATA_DIR / "en_words.txt"
    words = set(CORE_EN_WORDS)
    if out.exists():
        for line in out.read_text(encoding="utf-8", errors="ignore").splitlines():
            t = line.strip().lower()
            if EN_WORD_RE.match(t):
                words.add(t)

    print("Downloading English dictionary...")
    text = urllib.request.urlopen(EN_URL, timeout=90).read().decode("utf-8", errors="ignore")
    for w in text.splitlines():
        t = w.strip().lower()
        if EN_WORD_RE.match(t):
            words.add(t)

    out.write_text("\n".join(sorted(words)) + "\n", encoding="utf-8")
    print(f"Wrote {len(words)} English words to {out}")


if __name__ == "__main__":
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    build_uk()
    build_en()
