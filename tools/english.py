"""Lista os textos sem inglês em out/faltam.txt; com "juntar", acrescenta as traduções de out/en.txt, na mesma ordem."""
import re, glob, sys, os
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
P = 'src/Core/English.cs'; S = r'"((?:[^"\\]|\\.)*)"'
used = []
for f in sorted(glob.glob('src/**/*.cs', recursive=True)):
    if 'Dev' in f: continue
    for m in re.finditer(r'L\.T\(' + S, open(f, encoding='utf8').read()):
        if m.group(1) not in used: used.append(m.group(1))
e = open(P, encoding='utf8').read(); have = set(re.findall(r'\[' + S + r'\]', e))
new = [u for u in used if u not in have]
if len(sys.argv) > 1:
    old = open('out/faltam.txt', encoding='utf8').read().split('\n'); en = open('out/en.txt', encoding='utf8').read().rstrip('\n').split('\n')
    if len(old) != len(en): sys.exit(f'{len(old)} textos e {len(en)} traduções')
    at = e.rindex('        };'); e = e[:at] + ''.join(f'            ["{a}"] = "{b}",\n' for a, b in zip(old, en)) + e[at:]
    open(P, 'w', encoding='utf8', newline='').write(e)
else: open('out/faltam.txt', 'w', encoding='utf8').write('\n'.join(new)); print(len(new))
