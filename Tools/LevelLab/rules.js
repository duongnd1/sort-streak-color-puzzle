function initial(b){
 const rope=c=>!c||c.Retire?null:{cap:c.Capacity,target:c.Target,items:c.Flowers.map((v,i)=>c.Covered?.includes(i)?~v:v),lock:c.Condition||0,key:c.LockValue,need:c.Threshold,type:c.type}
 return {cols:b.Ropes.map(rope),queue:b.Queue.map(rope),got:[],goal:b.Goal}
}
function legal(s,a,k,b){
 let src=s.cols[a],dst=s.cols[b]
 return a!==b&&src&&dst&&!src.lock&&!dst.lock&&k>=0&&k<src.items.length&&
  src.items.length-k+dst.items.length<=dst.cap&&(!dst.items.length||src.items[k]>=0&&src.items[k]===dst.items.at(-1))
}
function apply(s,a,k,b){
 if(!legal(s,a,k,b))return false
 s.cols[b].items.push(...s.cols[a].items.splice(k))
 let changed
 do{
  changed=false
  s.cols.forEach((r,i)=>{
   if(!r||r.lock||r.target<0||r.items.length!==r.cap||!r.items.every(x=>x===r.target))return
   s.got.push(r.target);s.cols[i]=s.queue.shift()||null;changed=true
  })
 }while(changed)
 for(let r of s.cols)if(r){
  if(r.lock===1&&s.got.filter(x=>x===r.key).length>=r.need||r.lock===2&&s.got.length>=r.need)r.lock=0
  let i=r.items.length-1
  if(r.items[i]<0)r.items[i]=~r.items[i]
 }
 return true
}
function signature(s){return JSON.stringify(s.cols.map(r=>r&&[r.items,r.lock]))+'|'+s.got.length}
if(typeof module!=='undefined')module.exports={initial,apply,signature}
