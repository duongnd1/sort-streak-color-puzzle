const fs=require('fs'),json=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'')),base='Exports/FlowerStreak-1.1-Levels/',bank='Assets/Resources/SkillBoards/',boards=new Map;for(let n=1;n<=5;n++)for(let i of json(bank+'chapter_'+n+'.json').items)boards.set(i.uid,i);
const path=require('path'),{initial,apply}=require('./rules'),read=f=>fs.readFileSync(path.join(__dirname,f),'utf8')
const db={},groups=[],img={}
for(let i of json(bank+'special_v1.json').items)boards.set(i.uid,i)
function register(uid){
 if(db[uid])return
 let x=boards.get(uid)
 if(!x)throw Error(uid)
 let s=initial(x.board),guide=x.guide.map(m=>[m.source,m.cut,m.destination])
 for(let m of guide)if(!apply(s,...m))throw Error('Move failed '+uid)
 if(s.got.length!==s.goal)throw Error('Goal failed '+uid)
 db[uid]={board:x.board,guide}
}
for(let file of fs.readdirSync(base+'builtin').reverse()){
 const levels=[]
 for(let ch of json(base+'builtin/'+file).data)for(let x of ch.levels){
  register(x.levelUniqueId)
  let i=(ch.chapterIndex-1)*25+x.levelIndex-1
  ;(levels[i]??=[]).push({uid:x.levelUniqueId,tag:x.levelUserTags,diff:x.difficultyType,score:x.difficulty})
 }
 if(levels.length!==125||levels.flat().length!==587)throw Error(file)
 groups.push({name:'Chiến dịch · '+(file.includes('v2')?'V2':file.includes('baseline')?'Baseline':'Default'),file,levels})
}
const names={
 special_challenge_levels:'Thử thách',special_challenge_levels_original:'Thử thách · Gốc',special_challenge_levels_v2:'Thử thách · V2',
 juice_fallback_levels:'Dự phòng',juice_bead_levels:'Chuỗi hạt',
 juice_duo_pot_bank1_levels:'Giỏ đôi · 1',juice_duo_pot_bank2_levels:'Giỏ đôi · 2',juice_duo_pot_trial_levels:'Giỏ đôi · Mẫu',
 juice_frozen_pot_levels:'Giỏ băng',juice_frozen_pot_trial_levels:'Giỏ băng · Mẫu',juice_gem_unlock_levels:'Khóa ngọc',
 juice_key_lock_levels:'Chìa khóa',juice_linked_flower_levels:'Cặp liên kết',juice_sunlight_levels:'Ánh nắng',juice_sunlight_pot_recipes:'Công thức mặt trời',juice_supply_pot_levels:'Giỏ tiếp tế'
}
for(let [key,name] of Object.entries(names)){
 const file=key+(key==='special_challenge_levels'?'.jsonl':'.json'),p=base+'game/'+file
 let arr
 try{arr=json(p)}catch{arr=fs.readFileSync(p,'utf8').trim().split(/\r?\n/).map(x=>JSON.parse(x))}
 let preview=groups.length>=8
 let levels=(arr.levels||arr).map((row,i)=>{
  let raw=row.raw||row.source_raw||row,uid=row.level_unique_id||raw.uid||key+'-'+(i+1)
  function cols(field){return raw[field].map((c,j)=>{
   let [h,t='']=c.column.split('|'),tokens=t?t.split(','):[],info=c.columnInfo||{}
   return {Capacity:raw.columnCaps?.[field]?.[j]??raw.capacity,Target:h==='-'||h==='x'?-1:+h,Retire:h==='x',
    Flowers:tokens.map(x=>Number(x.match(/\d+$/)[0])),Covered:tokens.flatMap((x,j)=>x.startsWith('?')?[j]:[]),
    Condition:({collect_count:2,collect_type:1})[info.condition]||0,Threshold:info.count||1,LockValue:info.typeId,type:c.columnType!=='default'?c.columnType:undefined}
  })}
  let board={Goal:raw.targetCups,Ropes:cols('initial'),Queue:cols('incoming')}
  let id=key+'_'+i
  if(boards.has(uid)){
   register(uid)
   const orig=initial(board),saved=initial(db[uid].board)
   if(signatureOf(orig)===signatureOf(saved))db[id]=db[uid]
  }
  if(!db[id])db[id]={board}
  if(preview)db[id].raw=raw
  let state=initial(board),counts=Array(10).fill(0)
  for(let r of [...state.cols,...state.queue])if(r){for(let v of r.items)counts[v<0?~v:v]++;if(r.target>=0)counts[r.target]-=r.cap}
  return [{uid,id,tag:'default',diff:row.difficulty_type,preview:preview||counts.some(Boolean)}]
 })
 console.log(name,levels.length,levels.filter(x=>!x[0].preview).length)
 groups.push({name,file,levels,preview})
}
function signatureOf(s){return JSON.stringify([...s.cols,...s.queue.filter(Boolean)].map(r=>r&&[r.target,r.cap,r.items]))}
const art='Assets/Resources/FruitSwipeArt/Sprites/'
function add(id,p){img[id]='data:image/png;base64,'+fs.readFileSync(art+p+'.png').toString('base64')}
for(let i=0;i<10;i++){
 const n=['2_blue','1_yellow','3_green','7_pink','4_purple','5_orange','6_cyan','0_red','8_lavender','9_cream'][i]
 add('f'+i,'Fruits/fruit_'+n);add('b'+i,'Baskets/basket_'+n)
}
add('b-1','Baskets/basket_park');add('gift','Mechanics/mystery_gift_pink');add('lock','Mechanics/gold_padlock')
let html=read('index.tpl').replace('/*RULES*/',()=>read('rules.js')).replace('/*UI*/',()=>read('ui.js')).replace('/*DATA*/',()=>JSON.stringify({groups,db,img}).replaceAll('<','\\u003c'))
fs.writeFileSync('Exports/FlowerStreak-LevelLab.html',html)
console.log('Validated guides:',Object.values(db).filter(x=>x.guide).length)

