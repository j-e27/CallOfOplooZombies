const get = id => document.getElementById(id);
const word = (str,y,size,width,paint='ivory',font='Narrow',spacing=0) =>
  `<text x="200" y="${y}" text-anchor="middle" fill="${paint}" font-family="${font}" font-size="${size}" letter-spacing="${spacing}" textLength="${width}" lengthAdjust="spacingAndGlyphs">${str}</text>`;
const logo = (body) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 205" aria-label="Call of Oploo Zombies" role="img">${body}</svg>`;
// Hand-drawn, split stencil lettering for the door scene.
const splitO=x=>`<path transform="translate(${x} 0)" fill-rule="evenodd" d="M0 48L12 36H66V132L54 144H0ZM21 55V124H45V55Z"/>`;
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
    ${word('ZOMBIES',192,27,365,'ivory','monospace',16)}`)],
 ['Breach',logo(`
   ${word('CALL OF',26,24,132,'ivory','Narrow',5)}
   <g fill="#f3ebdd">${splitO(9)}${splitO(249)}${splitO(325)}
    <path fill-rule="evenodd" d="M85 36H153V94L141 106H107V144H85ZM107 55V86H132V55Z"/>
    <path d="M164 36H187V124H238L226 144H164Z"/>
   </g>
   <path fill="#ed3328" d="M152 197L213 35L197 108L230 39L194 182L202 105Z"/>
   ${word('ZOM',191,46,130,'#ff4838','Narrow',6).replace('x="200"','x="83"')}
   ${word('BIES',191,46,166,'#ff4838','Narrow',6).replace('x="200"','x="302"')}`)],
 ['Pulse',logo(`
   <g transform="translate(6 10) rotate(-4 190 96)">
    ${word('CALL OF',31,24,161,'#74f3fa','Sans',7)}
    <g fill="none" stroke="#ff5899" stroke-width="2">${word('OPLOO',132,123,378,'none','Sans')}</g>
    ${word('OPLOO',124,123,378,'#fef4ff','Sans')}
    <path stroke="#74f3fa" fill="none" stroke-width="4" d="M6 156H35L43 147L53 166L64 128L75 174L84 156H94M306 156H310L323 156L334 133L346 172L357 148L367 156H390"/>
    ${word('ZOMBIES',170,33,190,'#ff679e','Sans',4)}
   </g>`)],
 ['Mill country',logo(`
   <path fill="#eaa95b" d="M131 76A69 69 0 0 1 269 76Z"/>
   <path fill="#143533" d="M110 76Q156 60 180 69L188 36L201 25L215 36L222 67Q256 61 290 76Z"/>
   <g fill="#143533" transform="translate(201 36) rotate(26)">
    ${[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M-1 0V-39H8V-12H2V0Z"/>`).join('')}
   </g>
   ${word('CALL',66,29,100,'#f7efd9','Georgia',4).replace('x="200"','x="66"')}
   ${word('OF',66,29,57,'#f7efd9','Georgia',4).replace('x="200"','x="333"')}
   ${word('OPLOO',153,96,378,'#fff2d6','Georgia')}
   <path stroke="#eaa95b" stroke-width="3" d="M15 183H85M315 183H385"/>
   ${word('ZOMBIES',192,28,193,'#ffc177','Narrow',7)}`)],
 ['Night service',logo(`
   <rect x="4" y="12" width="392" height="181" rx="14" fill="#121619" stroke="#ced4cf" stroke-width="4"/>
   <path fill="#ef4934" d="M6 25Q6 14 18 14H113V60H6Z"/>
   ${word('CALL OF',46,28,86,'white').replace('x="200"','x="60"')}
   <path d="M126 37H374" stroke="#ffac46" stroke-dasharray="4 5" stroke-width="6"/>
   <g stroke="#ffbd58" stroke-width="9" stroke-linecap="round" fill="none">
    ${['01110/10001/10001/10001/10001/10001/01110','11110/10001/10001/11110/10000/10000/10000','10000/10000/10000/10000/10000/10000/11111','01110/10001/10001/10001/10001/10001/01110','01110/10001/10001/10001/10001/10001/01110'].map((letter,i)=>`<path d="${[...letter].map((bit,j)=>bit==='1'?'M'+(32+72*i+12*(j%6))+' '+(71+11*Math.floor(j/6))+'h.01':'').join('')}"/>`).join('')}
   </g>
   ${word('ZOMBIES',178,28,338,'white','Sans',13)}`)],
 ['The crypt',logo(`
   <path fill="#171526" stroke="#c7c5e1" stroke-width="3" d="M13 24L200 5L387 24V137L200 202L13 137Z"/>
   <path fill="none" stroke="#9e8cae" stroke-width="2" d="M24 50V32L106 24M376 50V32L294 24M31 131L200 190L369 131"/>
   ${word('CALL OF',42,24,153,'#e1d6f1','Georgia',4)}
   <g stroke="#dddcec" stroke-width="1.7">${word('OPLOO',120,93,354,'#efeff7','Georgia')}</g>
   ${word('ZOMBIES',151,24,179,'#f1cbba','Narrow',7)}
   <path fill="#ff6755" d="M200 156L205 168L225 169L205 173L200 196L195 173L175 169L195 168Z"/>`)]
];
const styles=[
 ['After dusk','Dusk','OPLOO   /   NOORD-BRABANT','A quiet street at night'],
 ['Blockade','BusBoarding','23   /   EVACUATION','Last bus out'],
 ['Wayfinding','Windmill','OPLOO   ·   GEMEENTE LAND VAN CUIJK','The windmill'],
 ['Vigil','ChurchTower','SINT MATTHIAS    ✦    OPLOO','The church'],
 ['Flood watch','Watermill','WATERMOLEN    /    OPLOO','The watermill'],
 ['Lockdown','HouseDoorDusk','OPLOO    /    00:17'],
 ['Night radio','GardenRain','FM   87.6     •     OPLOO'],
 ['Field journal','Footbridge','NOORD-BRABANT     /     OPLOO'],
 ['Last departure','BusWaiting','23    HELMOND'],
 ['Vespers','ChurchStatue','SINT MATTHIAS    ✧    OPLOO']
];
const scene=get('scene');
let [l,m]=location.hash.slice(1).split('-').map(Number);
if(!designs[l] || !styles[m]) l=m=5;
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
