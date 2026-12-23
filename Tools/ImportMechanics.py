"""Run from the project root after ImportSkillBoards. Validate both Godot hashes."""
import json, hashlib, pathlib, re
root=pathlib.Path('sort_streak_kit/data/levels')
dest=pathlib.Path('Assets/Resources/SkillBoards')
def read(path):return json.loads(path.read_bytes())
def digest(raw):
    o={k:v for k,v in raw.items() if k not in ('id','seed','note','sunlightPotSource','frozenGameplaySource')}
    return hashlib.md5(json.dumps(o,sort_keys=True,separators=(',',':')).encode()).hexdigest()
def convert(raw):
    def col(x):
        s=x if isinstance(x,str) else x['column']
        head,_,tail=s.partition('|')
        tokens=tail.split(',') if tail else []
        info={} if isinstance(x,str) else x['columnInfo']
        assert all(re.fullmatch(r'[?f]?\d+',t) for t in tokens)
        return dict(Capacity=0 if head=='x' else int(raw['capacity']),Target=-1 if head in ('-','x') else int(head),
            Flowers=[int(t.lstrip('?f')) for t in tokens],Ice=[i for i,t in enumerate(tokens) if t.startswith('f')],
            Covered=[i for i,t in enumerate(tokens) if t.startswith('?')],Retire=head=='x',
            Condition={None:0,'collect_type':1,'collect_count':2}[info.get('condition')],
            Threshold=int(info.get('count',0)),LockValue=int(info.get('typeId',0)))
    ropes=list(map(col,raw['initial']))
    for i in raw.get('frozenPots',[]): ropes[i]['FrozenPot']=True
    queue=list(map(col,raw['incoming']))
    goal=int(raw['targetCups'])
    while len(queue)<goal-1:queue.append(col('x'))
    assert len(queue)==goal-1 and sum(len(c['Flowers']) for c in ropes+queue)==goal*raw['capacity']
    return dict(Version=1,Goal=goal,Ropes=ropes,Queue=queue)
items=[]
for r in json.loads((root/'juice_frozen_levels.json').read_bytes(),parse_int=float):
    level=int(r['level'])
    assert level>=26 and (level-26)%5==0
    items.append(dict(level=level,uid=digest(r['raw']),board=convert(r['raw'])))
assert len(items)==121
recipes=json.loads((root/'juice_sunlight_pot_recipes.json').read_bytes(),parse_int=float)
sources={}
for n in range(1,6):
    for item in read(dest/f'chapter_{n}.json')['items']:
        sources[item['uid']]=item['board']
tags={(e['level'],e['uid'],e['tags']) for e in read(dest/'catalog.json')['entries']}
for r in recipes:
    raw=r['source_raw']
    assert digest(raw)==r['source_hash']
    if r['level']<=125:
        assert (r['level'],r['source_uid'],r['tags']) in tags
        base=convert(raw)
        for c in base['Ropes']+base['Queue']:
            assert not c.pop('Ice')
        assert base==sources[r['source_uid']]
    if r['status']!='ready':continue
    sun=int(r['sun_type'])
    target=int(r['target'])
    for ci,i in r['cells']:
        col=raw['initial'][int(ci)]
        head,tail=col['column'].split('|')
        tokens=tail.split(',')
        old=tokens[int(i)]
        assert int(old.lstrip('?'))==r['original_type']
        tokens[int(i)]=('?' if old.startswith('?') else '')+str(sun)
        col['column']=head+'|'+','.join(tokens)
    col=raw['initial'][target]
    col['column']=str(sun)+'|'+col['column'].split('|')[1]
    raw['sunlight']={'typeId':sun}
    raw['frozenPots']=[i for i,c in enumerate(raw['initial']) if i!=target and c['column'][0].isdigit()]
    assert digest(raw)==r['converted_hash'],r['level']
    board=convert(raw)
    board['Ropes'][target]['SunPot']=True
    items.append(dict(level=int(r['level']),uid=r['converted_hash'],source=r['source_uid'],tags=r['tags'],board=board))
assert len(items)==284
solutions=pathlib.Path('Docs/GodotData/MechanicSolutions.tsv')
guides={}
if solutions.exists():
    for row in solutions.read_text(encoding='utf-8-sig').splitlines():
        uid,status,path=row.split('\t')
        if status=='Solved':guides[uid]=[dict(zip(('source','cut','destination'),map(int,s.split(',')))) for s in path.split(';')]
for item in items:item['guide']=guides.get(item['uid'],[])
(dest/'mechanics.json').write_text(json.dumps(dict(items=items),separators=(',',':')),encoding='utf8')
print('Frozen 121, Sunlight 163, skipped 17, distinct boards',len({x['uid'] for x in items}),'guides',len(guides))
