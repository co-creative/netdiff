"""Reference anchoring ladder for the agent-edit corpus (review-proposal-model task 4.9a).

Applies the spec's ladder (edit-anchoring/spec.md) to each case's base with Python's str.find, a whitespace
normaliser and the original diff-match-patch (pip package diff-match-patch) match_bitap, independent of the C#
implementation, and derives the intended regions from difflib opcodes base -> intended, widened to whole lines.

usage: python -I expected_ladder.py <pylib dir> <corpus dir>
"""
import difflib
import glob
import json
import os
import re
import sys

sys.path.insert(0, sys.argv[1])
from diff_match_patch import diff_match_patch  # noqa: E402

CORPUS = sys.argv[2]
THRESHOLD = 0.5
MAX_BITS = 32

dmp = diff_match_patch()
dmp.Match_Threshold = THRESHOLD
dmp.Match_Distance = 2**31 - 1
dmp.Diff_Timeout = 0


# ---------- whitespace normalisation ----------
WS = re.compile(r"\s+")


def normalise(s):
    """Every run of white space becomes one space. Returns (text, starts, ends): for normalised char k, the range
    [starts[k], ends[k]) of s it stands for."""
    out, starts, ends = [], [], []
    i = 0
    while i < len(s):
        if s[i].isspace():
            j = i
            while j < len(s) and s[j].isspace():
                j += 1
            out.append(' '), starts.append(i), ends.append(j)
            i = j
        else:
            out.append(s[i]), starts.append(i), ends.append(i + 1)
            i += 1
    return ''.join(out), starts, ends


def find_all(text, pattern):
    places, i = [], text.find(pattern)
    while i >= 0:
        places.append(i)
        i = text.find(pattern, i + len(pattern))
    return places


# ---------- diff mapping (pattern -> matched base text) ----------
def map_start(diffs, p):
    c1 = c2 = 0
    for op, t in diffs:
        n = len(t)
        if op == 0:
            if c1 + n > p:
                return c2 + (p - c1)
            c1 += n; c2 += n
        elif op == -1:
            if c1 + n > p:
                return c2
            c1 += n
        else:
            c2 += n
    return c2


def map_end(diffs, p):
    if p == 0:
        return 0
    c1 = c2 = 0
    for op, t in diffs:
        n = len(t)
        if op == 0:
            if c1 + n >= p:
                return c2 + (p - c1)
            c1 += n; c2 += n
        elif op == -1:
            if c1 + n >= p:
                return c2
            c1 += n
        else:
            if c1 >= p:
                return c2
            c2 += n
    return c2


def levenshtein(diffs):
    lev = ins = dele = 0
    for op, t in diffs:
        if op == 1: ins += len(t)
        elif op == -1: dele += len(t)
        else:
            lev += max(ins, dele); ins = dele = 0
    return lev + max(ins, dele)


def fuzzy_candidates(base, pattern, before_len, find_len):
    """Every place within the threshold, by searching the whole base and then the text before and after each place
    found. Returns (match_start, match_end, find_start, find_end, score)."""
    found = []
    m = len(pattern)
    head = pattern[:MAX_BITS]

    def search(lo, hi):
        if hi - lo <= 0:
            return
        text = base[lo:hi]
        idx = dmp.match_bitap(text, head, 0)
        if idx < 0:
            return
        window = text[idx: idx + m]
        diffs = dmp.diff_main(pattern, window, False)
        end = map_end(diffs, m)
        accepted = True
        lev = levenshtein(diffs)
        if m > MAX_BITS:
            accepted = lev <= THRESHOLD * m
        if accepted:
            found.append((lo + idx, lo + idx + end,
                          lo + idx + map_start(diffs, before_len) if find_len else None,
                          lo + idx + map_end(diffs, before_len + find_len),
                          lev / m))
            search(lo, lo + idx)
            search(lo + idx + max(end, 1), hi)
        else:
            head_end = map_end(dmp.diff_main(head, text[idx: idx + len(head)], False), len(head))
            search(lo, lo + idx)
            search(lo + idx + max(head_end, 1), hi)

    search(0, len(base))
    return sorted(found)


def ladder(base, edit, allow_fuzzy, allow_ws=True):
    before, find, after = edit.get('before') or '', edit['find'], edit.get('after') or ''
    pattern = before + find + after
    places = []  # (match_start, match_end, find_start, find_end)
    method = None
    exact = find_all(base, pattern)
    if exact:
        method = 'Exact'
        places = [(i, i + len(pattern), i + len(before), i + len(before) + len(find)) for i in exact]
    if not places and allow_ws:
        nb, bs, be = normalise(base)
        npat, ps, pe = normalise(pattern)
        hits = find_all(nb, npat)
        if hits:
            method = 'WhitespaceNormalized'
            fs = next(k for k in range(len(ps)) if ps[k] <= len(before) < pe[k])
            fe = next(k for k in range(len(ps)) if ps[k] <= len(before) + len(find) - 1 < pe[k])
            for h in hits:
                places.append((bs[h], be[h + len(npat) - 1], bs[h + fs], be[h + fe]))
    if not places and allow_fuzzy:
        cands = fuzzy_candidates(base, pattern, len(before), len(find))
        if cands:
            method = 'Fuzzy'
            places = [(a, b, c, d) for a, b, c, d, _ in cands]
    occ = edit.get('occurrence', 'one')
    if not places:
        cands = fuzzy_candidates(base, pattern, len(before), len(find))
        cands.sort(key=lambda c: (c[4], c[0]))
        return {'reason': 'NotFound', 'candidates': [c[2] for c in cands[:5]]}
    if occ == 'one':
        if len(places) > 1:
            return {'reason': 'Ambiguous', 'method': method, 'candidates': [p[2] for p in places[:5]]}
        chosen = places
    elif occ == 'all':
        chosen = places
    else:
        if len(places) < occ:
            return {'reason': 'OccurrenceOutOfRange', 'method': method}
        chosen = [places[occ - 1]]
    return {'method': method, 'places': chosen}


def narrow(base, place, replace):
    ms, me, fs, fe = place
    matched = base[fs:fe]
    p = 0
    while p < len(matched) and p < len(replace) and matched[p] == replace[p]:
        p += 1
    s = 0
    while s < len(matched) - p and s < len(replace) - p and matched[-1 - s] == replace[-1 - s]:
        s += 1
    start, length, text = fs + p, len(matched) - p - s, replace[p:len(replace) - s]
    if length == 0 and text == '':
        return None
    assoc = 'Before' if start > ms else 'After'
    return (start, length, text, assoc)


def overlaps(a, b):
    """a and b are (start, length); overlap as in Proposal.CheckOverlaps."""
    first, second = sorted([a, b])
    if first[1] == 0:
        return second[1] == 0 and second[0] == first[0]
    if second[1] == 0:
        return first[0] < second[0] < first[0] + first[1]
    return second[0] < first[0] + first[1]


def anchor_case(case, allow_fuzzy):
    base = case['base']
    intents = {i['id'] for i in case['agentEdits'].get('intents', [])}
    changes = []  # (start, length)
    out = []
    for edit in case['agentEdits']['edits']:
        if edit['intentId'] not in intents:
            out.append({'reason': 'UnknownIntent'}); continue
        r = ladder(base, edit, allow_fuzzy)
        if 'places' in r:
            narrowed = [narrow(base, p, edit['replace']) for p in r['places']]
            mine = [(n[0], n[1]) for n in narrowed if n]
            clash = [c for c in changes if any(overlaps(c, m) for m in mine)]
            if clash:
                out.append({'reason': 'Overlaps', 'method': r['method']}); continue
            changes.extend(mine)
            r = {'method': r['method'],
                 'places': [{'matchStart': p[0], 'matchLength': p[1] - p[0]} for p in r['places']],
                 'changes': [{'start': n[0], 'length': n[1], 'newText': n[2], 'association': n[3]} if n else None for n in narrowed]}
        out.append(r)
    return out


def line_bounds(text, i, j):
    s = text.rfind('\n', 0, i) + 1
    e = text.find('\n', max(i, j - 1) if j > i else i)
    e = len(text) if e < 0 else e + 1
    return s, e


def intended_regions(base, intended):
    sm = difflib.SequenceMatcher(None, base, intended, autojunk=False)
    regions = []
    for tag, i1, i2, _, _ in sm.get_opcodes():
        if tag == 'equal':
            continue
        s, e = line_bounds(base, i1, i2)
        if regions and s <= regions[-1][1]:
            regions[-1][1] = max(regions[-1][1], e)
        else:
            regions.append([s, e])
    return regions


def main():
    cases = {}
    for f in sorted(glob.glob(os.path.join(CORPUS, '*.json'))):
        if os.path.basename(f) == 'expected.json':
            continue
        case = json.load(open(f, encoding='utf-8'))
        assert all(ord(ch) <= 0xFFFF for ch in case['base'])
        cases[case['id']] = {
            'intendedRegions': intended_regions(case['base'], case['intended']),
            'default': anchor_case(case, False),
            'allowFuzzy': anchor_case(case, True),
        }
    doc = {
        'description': (
            'Expected anchoring outcome of every corpus case (review-proposal-model task 4.9), derived before the '
            'anchoring was implemented by applying the edit-anchoring ladder to each base with an independent script '
            '(Python str.find, a white space normaliser, and match_bitap of the original diff-match-patch with '
            'threshold 0.5 and distance 2^31-1). "default" uses the default AnchorOptions; "allowFuzzy" sets AllowFuzzy. '
            'Each entry is one edit, in input order: a method with its matched places (Before + Find + After) and the '
            'narrowed changes, or an unanchored reason. intendedRegions are the base lines that differ between base '
            'and intended (difflib), widened to whole lines; no anchored change may lie outside them.'),
        'cases': cases,
    }
    print(json.dumps(doc, indent=2, ensure_ascii=False))


main()
