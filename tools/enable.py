# O jogo desliga o mod sozinho quando ele falha ao carregar. Nos testes, ele precisa voltar ligado.
import json, os
p = os.path.expanduser('~/Documents/Klei/OxygenNotIncluded/mods/mods.json')
d = json.load(open(p, encoding='utf8')); m = next(x for x in d['mods'] if x['label']['id'] == 'Intercolonial')
if not (m['enabled'] and '' in m['enabledForDlc']) or m['crash_count']:
    m['enabled'] = True; m['enabledForDlc'] = sorted(set(m['enabledForDlc']) | {''}); m['crash_count'] = 0; m['status'] = 1
    json.dump(d, open(p, 'w', encoding='utf8'), ensure_ascii=False, indent=2); print('mod religado')
