const $=id=>document.getElementById(id),el=$('board'),colors=['#228ce7','#edbc20','#51ba36','#f47598','#9355d9','#ff9522','#21cfc9','#f44049','#cb76ee','#f4cf8a']
const option=(label,val)=>new Option(label,val),pic=id=>'<img draggable="false" alt="" src="'+img[id]+'">'
let g,n,v,data,meta,s,pick,historyList,page,solution,timer,drag,rows,done=new Set
try{done=new Set(JSON.parse(localStorage.getItem('fs.lab.wins')||'[]'))}catch{}
$('brand').src=img.f7;$('prize').src=img.b1
groups.forEach((x,i)=>$('pack').add(option(x.name+' ('+x.levels.length+')'+(x.preview?' · Chỉ xem':''),i)))
function grid(){
 let end=Math.min(page*25+25,g.levels.length)
 $('chapter').textContent=(g.levels.length===125?'Chương '+(page+1)+' · ':'')+(page*25+1)+' – '+end
 $('left').disabled=!page;$('right').disabled=end>=g.levels.length
 $('grid').replaceChildren()
 for(let i=page*25;i<end;i++){
  let b=document.createElement('button'),item=g.levels[i][0]
  b.textContent=i+1;b.className=[i===n?'now':'',done.has(g.file+':'+i)?'done':'',item.diff==='Hard'?'hard':''].join(' ')
  b.onclick=()=>load(i);$('grid').append(b)
 }
}
function stop(){clearInterval(timer);timer=null;$('auto').textContent='▶ Chạy lời giải'}
function load(i,variant=0){
 stop();drag=null;pick=null;historyList=[];g=groups[+$('pack').value]
 n=Math.max(0,Math.min(g.levels.length-1,Math.floor(i)||0));page=Math.floor(n/25)
 let list=g.levels[n];v=variant;meta=list[v];data=db[meta.id||meta.uid];s=initial(data.board)
 $('variant').replaceChildren(...list.map((x,j)=>option((x.tag==='default'?'Mặc định':String(x.tag).replace('user_level_v1:','Nhóm '))+(x.score?' · Độ khó '+x.score:''),j)))
 $('variant').value=v;$('variant').disabled=list.length===1
 $('jump').value=n+1;$('jump').max=g.levels.length;$('total').textContent='/ '+g.levels.length
 $('title').textContent='Màn '+(n+1);$('prev').disabled=!n;$('next').disabled=n===g.levels.length-1
 $('tag').textContent=meta.preview?'Chỉ xem':meta.diff==='Hard'?'Khó':meta.diff==='Normal'?'Thường':'Chơi thử'
 $('tag').className='badge'+(meta.preview||meta.diff==='Hard'?' warn':'')
 $('info').textContent=g.file+' · '+meta.uid
 $('preview').textContent=meta.preview?JSON.stringify(data.raw,null,2):''
 solution=new Map
 if(data.guide){
  let sim=initial(data.board)
  for(let m of data.guide){solution.set(signature(sim),m);apply(sim,...m)}
 }
 grid();draw()
}
function resize(){
 let count=s.cols.filter(Boolean).length||1
 let u=Math.min(98,($('stage').clientWidth-32)/(count*1.065),Math.max(325,innerHeight-360)/(rows*.94+2))
 el.style.setProperty('--u',u+'px')
}
function draw(message=''){
 rows=Math.max(1,...s.cols.map(r=>r?Math.max(r.cap,r.items.length):0))
 resize()
 let won=s.got.length===s.goal
 $('win').hidden=!won
 if(won){
  stop();$('result').textContent='Hoàn thành màn '+(n+1);$('detail').textContent=s.goal+' giỏ · '+historyList.length+' nước đi'
  $('continue').textContent=n===g.levels.length-1?'Về màn 1':'Màn tiếp →'
  done.add(g.file+':'+n);try{localStorage.setItem('fs.lab.wins',JSON.stringify([...done]))}catch{}grid()
 }
 $('moves').textContent=historyList.length+' bước'
 $('tray').innerHTML=Array.from({length:s.goal},(_,i)=>'<span class="slot" style="'+(i<s.got.length?'background:'+colors[s.got[i]]:'')+'"></span>').join('')+'<strong>'+s.got.length+' / '+s.goal+' giỏ</strong>'
 $('undo').disabled=!historyList.length;$('hint').disabled=won||!data.guide||!!timer;$('auto').disabled=won||!data.guide
 $('restart').disabled=meta.preview
 el.replaceChildren()
 let possible=false
 s.cols.forEach((r,i)=>{
  if(!r)return
  let col=document.createElement('div');col.dataset.col=i
  let good=pick&&legal(s,pick[0],pick[1],i)
  col.className='col'+(good?' good':'')+(pick?.[2]===i?' hit':'')
  let html='<div class="cord" style="--color:'+(colors[r.target]||'#e7cba6')+';bottom:calc(var(--u)*'+(.26+.94*Math.max(0,rows-Math.max(r.cap,r.items.length)))+')"></div><div class="pot">'+pic('b'+r.target)+'</div>'
  for(let j=0;j<rows;j++){
   let x=r.items[j]
   html+='<div class="fruit'+(pick?.[0]===i&&j>=pick[1]&&x!==undefined?' pick':'')+'" data-k="'+j+'">'+(x===undefined?'':pic(x<0?'gift':'f'+x))+'</div>'
   if(!possible&&x!==undefined)possible=s.cols.some((_,t)=>legal(s,i,j,t))
  }
  if(r.lock)html+='<div class="lock">'+pic('lock')+(r.lock===1?pic('f'+r.key):r.need-s.got.length)+'</div>'
  col.innerHTML=html+'<span class="idx">'+(i+1)+'</span>';el.append(col)
 })
 $('msg').textContent=meta.preview?'Chỉ xem bố cục cơ bản. Chi tiết cơ chế nằm trong JSON.':message||(won?'Đã thu đủ giỏ!':!possible?'Hết nước đi. Hãy hoàn tác hoặc chơi lại.':pick?'Chọn dây đích được tô xanh.':'Chọn một quả hoặc kéo cả đoạn sang dây khác.')
}
function move(m){
 let old=structuredClone(s)
 if(!apply(s,...m)){stop();draw('Không thể chuyển đoạn này. Kiểm tra loại quả và chỗ trống.');return}
 historyList.push(old);pick=null;draw()
}
function target(e){
 let t=document.elementFromPoint(e.clientX,e.clientY),col=t?.closest('[data-col]')
 return col?[+col.dataset.col,Number(t.closest('[data-k]')?.dataset.k)]:null
}
el.onpointerdown=e=>{
 if(meta.preview||timer||drag||e.button!==0)return
 let p=target(e);if(!p)return
 let [i,k]=p,r=s.cols[i]
 if(r.lock){draw('Hãy mở khóa dây này trước.');return}
 el.setPointerCapture(e.pointerId)
 drag={id:e.pointerId,i,k,x:e.clientX,y:e.clientY,old:pick}
 if(!pick||pick[0]===i){
  if(k>=0&&k<r.items.length){pick=[i,k];draw()}
 }
}
el.onpointermove=e=>{
 if(!drag||drag.id!==e.pointerId||Math.hypot(e.clientX-drag.x,e.clientY-drag.y)<7)return
 drag.moved=true
 if(drag.k>=0&&drag.k<s.cols[drag.i].items.length){
  let dst=target(e)?.[0]
  if(pick?.[0]!==drag.i||pick?.[2]!==dst){pick=[drag.i,drag.k,dst];draw()}
 }
}
el.onpointerup=e=>{
 if(!drag||drag.id!==e.pointerId)return
 let d=drag;drag=null
 let dst=target(e)?.[0]
 if(dst==null){pick=null;draw();return}
 if(pick&&dst!==pick[0])return move([pick[0],pick[1],dst])
 if(!d.moved&&d.old?.[0]===d.i&&d.old[1]===d.k)pick=null
 draw()
}
el.onpointercancel=()=>{drag=pick=null;draw()}
function guided(auto){
 let m=solution.get(signature(s))
 if(!m){stop();draw('Bạn đã đi khác lời giải mẫu. Hoàn tác hoặc chơi lại để xem tiếp.');return}
 if(auto)move(m)
 else{pick=m;draw('Dây '+(m[0]+1)+', quả thứ '+(m[1]+1)+' từ trên xuống → dây '+(m[2]+1)+'.')}
}
$('auto').onclick=()=>{
 if(timer){stop();draw();return}
 $('auto').textContent='Ⅱ Tạm dừng';timer=setInterval(()=>guided(true),520);guided(true)
}
$('hint').onclick=()=>guided(false)
$('undo').onclick=()=>{stop();if(historyList.length)s=historyList.pop();pick=null;draw()}
$('restart').onclick=()=>load(n,v)
$('continue').onclick=()=>load((n+1)%g.levels.length)
$('prev').onclick=()=>load(n-1);$('next').onclick=()=>load(n+1)
$('left').onclick=()=>{page--;grid()};$('right').onclick=()=>{page++;grid()}
$('pack').onchange=()=>load(0);$('variant').onchange=()=>load(n,+$('variant').value)
$('go').onclick=()=>load(+$('jump').value-1)
$('jump').onkeydown=e=>{if(e.key==='Enter')$('go').click()}
$('download').onclick=()=>{
 let a=document.createElement('a')
 let url=URL.createObjectURL(new Blob([JSON.stringify({source:g.file,level:n+1,variant:meta,...data},null,2)],{type:'application/json'}))
 a.href=url;a.download=g.file.split('.')[0]+'-'+(n+1)+'-'+v+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),5000)
}
window.addEventListener('resize',resize);load(0)
