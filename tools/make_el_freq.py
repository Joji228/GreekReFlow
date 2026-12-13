#!/usr/bin/env python3
"""Builds src/GreekFlow.Core/Data/el_freq.txt, the word-frequency table used to rank
dictionary matches.

Source: hermitdave/FrequencyWords, content/2018/el/el_50k.txt (OpenSubtitles 2018),
licensed CC BY-SA 4.0: https://github.com/hermitdave/FrequencyWords

Only words that also appear in el.txt are kept, which drops the subtitle typos and
unaccented spellings (e.g. "ειναι", "απο") that the raw list contains. Words that el.txt
only has capitalized (days, months, places: "Σάββατο", "Αθήνα") count too, in lowercase.

Usage: python3 tools/make_el_freq.py path/to/el_50k.txt
"""
import pathlib
import sys

data = pathlib.Path(__file__).resolve().parent.parent / "src" / "GreekFlow.Core" / "Data"
dictionary = set()
for line in open(data / "el.txt", encoding="utf-8"):
    word = line.split("/")[0].strip()
    dictionary.add(word)
    dictionary.add(word.lower())

kept = 0
with open(data / "el_freq.txt", "w", encoding="utf-8", newline="\n") as out:
    for line in open(sys.argv[1], encoding="utf-8"):
        parts = line.split()
        if len(parts) == 2 and parts[0] in dictionary:
            out.write(f"{parts[0]} {parts[1]}\n")
            kept += 1
print(f"wrote {kept} words")
