const get = id => document.getElementById(id);
const word = (str,y,size,width,paint='ivory',font='Narrow',spacing=0) =>
  `<text x="200" y="${y}" text-anchor="middle" fill="${paint}" font-family="${font}" font-size="${size}" letter-spacing="${spacing}" textLength="${width}" lengthAdjust="spacingAndGlyphs">${str}</text>`;
const logo = (body) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 205" aria-label="Call of Oploo Zombies" role="img">${body}</svg>`;
const designs = [
 ['Belfry',logo(`
   <path fill="ivory" d="M10 60H95V50L118 41L139 50V60H155V41L180 26L199 41V60H225V33L232 33L241 1L250 33H257V60H288V47L310 29L332 47V60H390V64H10Z"/>
   <path fill="#13191f" d="M232 56V42Q235 34 238 42V56ZM244 56V42Q247 34 250 42V56Z"/>
   ${word('CALL OF',43,21,76,'ivory','Sans',3)}
   ${word('OPLOO',151,112,382)}
   <path fill="#e24f32" d="M10 167H390V201H10Z"/>
   ${word('ZOMBIES',193,25,342,'#190f0c','Sans',10)}`.replace('x="200" y="43"', 'x="55" y="43"'))],
 ['Five strikes',logo(`<g transform="translate(22 3) skewX(-10)">
   <path fill="#ffb745" d="M12 12H157V46H12ZM168 12H382V18H168Z"/>
   ${word('CALL OF',38,25,120,'#14110b','Sans',3).replace('x="200"', 'x="85"')}
   <path stroke="#ffb745" stroke-width="8" d="M304 23V56M323 23V56M342 23V56M361 23V56M289 52L378 24"/>
   ${word('OPLOO',140,122,376)}
   ${word('ZOMBIES',194,55,375,'#ffb745','Narrow',8)}</g>`)],
 ['Village limits',logo(`
   <rect x="7" y="18" width="386" height="163" rx="14" fill="#184e83" stroke="white" stroke-width="6"/>
   <rect x="17" y="28" width="366" height="143" rx="6" fill="none" stroke="#90cfff" stroke-width="2"/>
   ${word('CALL OF',61,26,145,'white','Sans',5)}
   ${word('Oploo',140,97,310,'white','Sans')}
   <g transform="rotate(-6 208 173)"><rect x="65" y="151" width="270" height="40" fill="#ef502e"/>${word('ZOMBIES',182,34,237,'#200f0b','Narrow',8)}</g>`)],
 ['Last rites',logo(`
   <g stroke="#d3b985" stroke-width="2" fill="none">
     <circle cx="200" cy="100" r="92"/><circle cx="200" cy="100" r="83" stroke-dasharray="2 6"/>
     <path d="M0 56H400M0 144H400M200 6V33M192 17H208M12 39L39 49H140M388 39L361 49H260"/>
   </g>
   <path fill="#211915" d="M6 60H394V140H6Z"/>
   ${word('CALL OF',49,18,104,'#ead3a6','Georgia',2)}
   ${word('OPLOO',127,85,382,'#f4dfbb','Georgia',2)}
   ${word('ZOMBIES',173,26,216,'#f0c88d','Georgia',6)}
   <path fill="#dc452c" d="M200 177l6 12-6 15-6-15Z"/>`)],
 ['Dead signal',logo(`
    <path d="M18 45H380M18 159H380" stroke="#c3ff65" stroke-width="3"/>
    ${word('CALL OF',34,26,360,'#c3ff65','monospace',16)}
    <g stroke="ivory" stroke-width="17" fill="none">
     <circle cx="48" cy="102" r="32"/><path d="M104 142V68H133A21 21 0 0 1 133 110H104M177 60V135H218"/>
     <circle cx="260" cy="102" r="32"/><circle cx="352" cy="102" r="32"/>
    </g>
    <path d="M13 138L83 66" stroke="#c3ff65" stroke-width="8"/>
    ${word('ZOMBIES',192,27,365,'ivory','monospace',16)}`)]
];
const styles=[
 ['After dusk','Dusk','OPLOO   /   NOORD-BRABANT','A quiet street at night'],
 ['Blockade','BusBoarding','23   /   EVACUATION','Last bus out'],
 ['Wayfinding','Windmill','OPLOO   ·   GEMEENTE LAND VAN CUIJK','The windmill'],
 ['Vigil','ChurchTower','SINT MATTHIAS    ✦    OPLOO','The church'],
 ['Flood watch','Watermill','WATERMOLEN    /    OPLOO','The watermill']
];
const scene=get('scene');
let [l,m]=location.hash.slice(1).split('-').map(Number);
if(!designs[l] || !styles[m]) l=m=0;
function select(side,id) {
 if(side==='logos') l=id; else m=id;
 draw();
}
function draw(){
 scene.className='style'+m;
 scene.style.setProperty('--shot','url('+styles[m][1]+'.jpg)');
 scene.querySelector('.location').textContent=styles[m][2];
 get('brand').innerHTML=designs[l][1];
 get('pair').textContent='L'+(l+1)+'   '+designs[l][0]+'    /    M'+(m+1)+'   '+styles[m][0];
 for(const [side,id] of [['logos',l],['menus',m]]) {
   [...get(side).children].forEach((el,i)=>el.setAttribute('aria-pressed',i===id));
 }
 location.replace('#'+l+'-'+m);
}
for (const [side,items] of [['logos',designs],['menus',styles]]) {
 items.forEach(([name,asset],i)=>{
    const b=document.createElement('button');
    b.innerHTML=(side==='logos'?asset:'<img src="'+asset+'.jpg" alt="">')+
      '<span><small>'+(side==='logos'?'L':'M')+(i+1)+'</small>'+name+'</span>';
    b.onclick=()=>select(side,i);
    get(side).append(b);
 });
}
const actions=[...scene.querySelectorAll('button')];
function highlight(id){
 actions.forEach((b,j)=>b.classList.toggle('on',j===id));
 get('detail').textContent=['Survive the night on your own','Form a squad or join a match','Explore the village at your own pace','Settings','Stats','Exit to desktop'][id];
}
actions.forEach((b,i)=>{ b.onclick=b.onfocus=b.onmouseenter=()=>highlight(i); });
get('match').onclick=()=>select('logos',m);
get('large').onclick=()=>scene.requestFullscreen();
draw(); highlight(0);
