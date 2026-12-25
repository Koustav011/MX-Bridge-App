"""Generate input cases only. No Bluetooth access, app execution or hardware verdicts.
Run with Python 3.9+ from any directory. Edit results in a separate report.
"""
import csv
from itertools import product, permutations, combinations_with_replacement
from pathlib import Path
from collections import Counter
from math import comb

OUT = Path(__import__('sys').argv[1] if len(__import__('sys').argv) > 1 else Path(__file__).resolve().parent / 'cases'); OUT.mkdir(parents=True, exist_ok=True)
HOSTS = ('Windows', 'Android tablet', 'Android phone', 'macOS', 'iPhone', 'iPad')
SLOTS = (1,2,3)
def write(name, columns, rows):
    with (OUT / name).open('w', encoding='utf-8', newline='') as f:
        w=csv.writer(f)
        w.writerow(columns)
        w.writerows(rows)
def evidence(a,b):
    if {a,b}=={'Windows','Android tablet'}:
        return 'Owner confirmed both directions on the existing setup (2.x). Recheck changed builds.'
    if a==b=='Windows':
        return 'Implemented. Second PC and reverse handoff untested.'
    return 'No reported physical test.'
def main():
    pair_types=list(product(HOSTS, repeat=2))
    matrix=[(f'P{i:02}',a,b,'Two distinct units' if a==b else 'Different types',evidence(a,b),
             'Not run','Not run','Not run','','') for i,(a,b) in enumerate(pair_types,1)]
    write('Pair-Matrix.csv',['pair_id','from_host','to_host','hardware','prior_evidence','current_simulation','current_native_app','current_hardware','commit','evidence_link'],matrix)
    pairs=[]
    for (label,a,b,*_) in matrix:
        for src,dst in permutations(SLOTS,2):
            channels=['EMPTY']*3
            channels[src-1]=a
            channels[dst-1]=b
            pairs.append([f'{label}-{src}{dst}',*channels,src,dst,f'{src}>{dst}>{src}'])
    write('Two-Host-Routes.csv',['case_id','channel_1','channel_2','channel_3','source','target','round_trip'],pairs)
    triples=[]
    for i,hosts in enumerate(product(HOSTS,repeat=3),1):
        for a,b,c in permutations(SLOTS):
            triples.append([f'T{i:03}-{a}{b}{c}',*hosts,f'{a}>{b}>{c}>{a}',f'{a}>{b}>{a}'])
    write('Three-Host-Routes.csv',['case_id','channel_1','channel_2','channel_3','full_cycle','return_with_third_idle'],triples)
    assert len(set(pair_types))==36 and len(set(combinations_with_replacement(HOSTS,2)))==21
    assert len(pairs)==216 and all(x.count('EMPTY')==1 for x in pairs)
    assert len(triples)==1296 and len(set(tuple(sorted(r[1:4])) for r in triples))==comb(8,3)==56
    assert len({r[0] for r in pairs+triples})==1512
    assert set(Counter(tuple(r[1:4]) for r in triples).values())=={6}
    for row in triples:
        cycle=list(map(int,row[4].split('>')))
        assert cycle[0]==cycle[-1] and set(cycle)==set(SLOTS)
    print('Fixture integrity OK: 36 type cells, 216 two-host routes, 1296 three-host rows. No product tests executed.')
if __name__=='__main__':
    main()
