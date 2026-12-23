"""Run at project root with Python and cryptography. Uses the supplied offline chapter files."""
from pathlib import Path
import json
a=json.loads(Path('sort_streak_kit/assets/builtin/chapter_default_1_5.json').read_text(encoding='utf8'))['data']
import re,base64
from cryptography.hazmat.primitives.ciphers import Cipher,algorithms,modes
key=base64.b64decode(re.search(r'KEY_B64: = "([^"]+)"',Path('sort_streak_kit/scripts_godot/data/level_data/aes_decryptor.gd').read_text(encoding='utf8'))[1])
def decode(row):
 b=base64.b64decode(row['initialLayout']);d=Cipher(algorithms.AES(key),modes.CBC(b[:16])).decryptor()
 s=d.update(b[16:])+d.finalize()
 assert 1<=s[-1]<=16 and s[-s[-1]:]==bytes([s[-1]])*s[-1]
 return json.loads(s[:-s[-1]])

def column(c,capacity):
    head,tail=c['column'].split('|')
    items=tail.split(',') if tail else []
    lock=c['columnInfo']
    condition={None:0,'collect_type':1,'collect_count':2}[lock.get('condition')]
    assert c['columnType']==('unlock' if condition else 'default')
    assert head!='x' or (not items and not condition)
    return dict(Capacity=0 if head=='x' else capacity,Target=-1 if head in ('-','x') else int(head),
                Flowers=[int(i.lstrip('?')) for i in items],
                Covered=[i for i,t in enumerate(items) if t.startswith('?')],
                Condition=condition,LockValue=lock.get('typeId',0),Threshold=lock.get('count',0),Retire=head=='x')

def convert(b):
    cap=b['capacity']
    goal=b['targetCups']
    def columns(k):
        caps=b.get('columnCaps',{}).get(k,[cap]*len(b[k]))
        assert len(caps)==len(b[k])
        return [column(c,n) for c,n in zip(b[k],caps)]
    ropes=columns('initial')
    queue=columns('incoming')
    assert len(queue)<goal
    while len(queue)<goal-1:
        queue.append(dict(Capacity=0,Target=-1,Flowers=[],Covered=[],Retire=True))
    targets=[c for c in ropes+queue if c['Target']>=0]
    assert len(targets)==goal
    assert sum(len(c['Flowers']) for c in ropes+queue)==sum(c['Capacity'] for c in targets)
    return dict(Version=1,Goal=goal,Ropes=ropes,Queue=queue)

dest=Path('Assets/Resources/SkillBoards')
dest.mkdir(parents=True,exist_ok=True)
boards={}
entries=[]
for ch in a:
    for r in ch['levels']:
        uid=r['levelUniqueId']
        board=convert(decode(r))
        assert boards.setdefault(uid,board)==board
        entries.append(dict(level=25*(ch['chapterIndex']-1)+r['levelIndex'],uid=uid,
                            tags=r['levelUserTags'],kind=r['difficultyType'].lower(),difficulty=int(r['difficulty'])))
assert len(boards)==392 and len(entries)==587
def output(name,data):
    (dest/(name+'.json')).write_text(json.dumps(data,separators=(',',':')),encoding='utf8')
guides={}
for line in Path('Docs/GodotData/SkillSolutions.tsv').read_text(encoding='utf-8-sig').splitlines():
    uid,status,path=line.split('\t')
    assert status=='Solved'
    guides[uid]=[dict(zip(('source','cut','destination'),map(int,step.split(',')))) for step in path.split(';')]
assert guides.keys()==boards.keys()
output('catalog',dict(entries=entries))
for chapter in range(1,6):
    uids=dict.fromkeys(e['uid'] for e in entries if (e['level']-1)//25+1==chapter)
    output('chapter_'+str(chapter),dict(items=[dict(uid=k,board=boards[k],guide=guides[k]) for k in uids]))
print('Imported',len(entries),'entries and',len(boards),'distinct boards')

special={}
for line in Path('Docs/GodotData/SpecialSolutions.tsv').read_text(encoding='utf-8-sig').splitlines():
    bank,num,uid,status,path=line.split('\t')
    assert status=='Solved'
    special[int(bank),int(num),uid]=[dict(zip(('source','cut','destination'),map(int,step.split(',')))) for step in path.split(';')]
for suffix,extension,count in [('', '.jsonl',200),('_v2','.json',158)]:
    base='sort_streak_kit/data/levels/special_challenge_levels'+suffix
    index=json.loads(Path(base+'_index.json').read_bytes())
    data=Path(base+extension).read_bytes()
    assert len(index['offsets'])==count
    items=[]
    for i,start in enumerate(index['offsets']):
        end=start+index['lengths'][i] if suffix else data.index(b'\n',start) if b'\n' in data[start:] else len(data)
        row=json.loads(data[start:end])
        assert not row['gameplay_type']
        uid=row['level_unique_id']
        items.append(dict(uid=uid,board=convert(row['raw']),guide=special[int(bool(suffix)),i+1,uid]))
    output('special'+(suffix or '_v1'),dict(items=items))
    print('Imported',len(items),'special challenges',suffix or '_v1')
