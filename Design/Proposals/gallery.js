const get = id => document.getElementById(id);
const word = (str,y,size,width,paint='ivory',font='Narrow',spacing=0) =>
  `<text x="200" y="${y}" text-anchor="middle" fill="${paint}" font-family="${font}" font-size="${size}" letter-spacing="${spacing}" textLength="${width}" lengthAdjust="spacingAndGlyphs">${str}</text>`;
const logo = (body) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 205" aria-label="Call of Oploo Zombies" role="img">${body}</svg>`;
// Hand-drawn, split stencil lettering for Lockdown.
const splitO=x=>`<path transform="translate(${x} 0)" fill-rule="evenodd" d="M0 48L12 36H66V132L54 144H0ZM21 55V124H45V55Z"/>`;
const designs = [
 ['Breach',logo(`
   ${word('CALL OF',26,24,132,'ivory','Narrow',5)}
   <g fill="#f3ebdd">${splitO(9)}${splitO(249)}${splitO(325)}
    <path fill-rule="evenodd" d="M85 36H153V94L141 106H107V144H85ZM107 55V86H132V55Z"/>
    <path d="M164 36H187V124H238L226 144H164Z"/>
   </g>
   <path fill="#ed3328" d="M152 197L213 35L197 108L230 39L194 182L202 105Z"/>
   ${word('ZOM',191,46,130,'#ff4838','Narrow',6).replace('x="200"','x="83"')}
   ${word('BIES',191,46,166,'#ff4838','Narrow',6).replace('x="200"','x="302"')}`)],
 ['The crypt',logo(`
   <path fill="#171526" stroke="#c7c5e1" stroke-width="3" d="M13 24L200 5L387 24V137L200 202L13 137Z"/>
   <path fill="none" stroke="#9e8cae" stroke-width="2" d="M24 50V32L106 24M376 50V32L294 24M31 131L200 190L369 131"/>
   ${word('CALL OF',42,24,153,'#e1d6f1','Georgia',4)}
   <g stroke="#dddcec" stroke-width="1.7">${word('OPLOO',120,93,354,'#efeff7','Georgia')}</g>
   ${word('ZOMBIES',151,24,179,'#f1cbba','Narrow',7)}
   <path fill="#ff6755" d="M200 156L205 168L225 169L205 173L200 196L195 173L175 169L195 168Z"/>`)],
 ['Bell tower',logo(`
   <path fill="#d53a2d" d="M142 115V66H160V53H174L182 34L186 51L200 5L214 51L218 34L226 53H240V66H258V115Z"/>
   <path fill="#150e10" d="M192 60V47Q196 36 198 47V60ZM202 60V47Q206 36 208 47V60Z"/>
   ${word('CALL OF',58,25,109,'#f2dfc8','Narrow',5).replace('x="200"','x="68"')}
   <path d="M271 53H385" stroke="#f2dfc8" stroke-width="3"/>
   ${word('OPLOO',150,114,386,'#f9efdd')}
   ${word('ZOMBIES',196,42,379,'#ff4534','Narrow',13)}
   <path fill="#221313" d="M15 102L118 96L72 101ZM246 132L377 126L325 131ZM120 180L188 176L163 180Z"/>`)],
 ['Black sails',logo(`
   <circle cx="200" cy="102" r="95" fill="#170f10" stroke="#efcb98" stroke-width="2"/>
   <circle cx="200" cy="102" r="87" fill="none" stroke="#b48b60" stroke-width="6" stroke-dasharray="1 6"/>
   <g transform="translate(200 102) rotate(34)" fill="#c33d29">
    ${[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M-2 0V-116H16V-38H2V0ZM2-110V-96H12V-110ZM2-92V-78H12V-92ZM2-74V-60H12V-74ZM2-56V-42H12V-56Z" fill-rule="evenodd"/>`).join('')}
   </g>
   <path d="M4 62L200 50L396 62L387 147L200 157L13 147Z" fill="#191619" stroke="#dfae79" stroke-width="3"/>
   ${word('CALL OF',46,21,92,'#fff0c5','Narrow',2)}
   ${word('OPLOO',135,93,345,'#ffedcd','Georgia')}
   ${word('ZOMBIES',179,23,126,'#ffb981','Narrow',3)}`)],
 ['Requiem',logo(`
   <g fill="none" stroke="#b5c5ce" stroke-width="2">
    ${[0,9,18].map(i=>`<path d="M${82+i} 148V92 Q${82+i} 41 200 ${3+i} Q${318-i} 41 ${318-i} 92V148"/>`).join('')}
    <path d="M8 68H392M8 148H392M32 159H94M306 159H368"/>
   </g>
   <path fill="#111722" d="M10 72H390V144H10Z"/>
   ${word('CALL OF',58,23,129,'#dde4ec','Georgia',4)}
   ${word('OPLOO',135,85,365,'#fcf7ed','Georgia',2)}
   ${word('ZOMBIES',177,26,191,'#ff846b','Georgia',5)}
   <path fill="#ff6958" d="M200 182Q186 203 200 203Q214 203 200 182Z"/>`)],
 ['Red zone',logo(`
   <g transform="translate(197 104) rotate(-4) translate(-197 -104)">
    <path fill="#c22322" d="M12 32H392L380 146H5Z"/>
    <path fill="#201718" d="M22 29H139V60H22Z"/>
    ${word('CALL OF',52,24,98,'#ffecd3','Narrow',4).replace('x="200"','x="81"')}
    ${word('OPLOO',137,108,346,'#fff0d9','Narrow')}
    ${word('ZOMBIES',183,43,346,'#ffe9cc','Narrow',11)}
    <path fill="#27171a" d="M4 87L216 80L4 94ZM385 121L158 128L385 115Z"/>
    <path stroke="#f9d5a5" stroke-width="9" stroke-dasharray="4 5" d="M256 46H370"/>
   </g>`)],
 ['Blackthorn',logo(`
   <path fill="#8d1931" d="M200 1L209 38L244 29L224 58L275 45L249 73L200 199L151 73L125 45L176 58L156 29L191 38Z"/>
   <path stroke="#e9b69f" fill="none" stroke-width="2" d="M7 67L77 46L115 54L81 35L141 49M393 67L323 46L285 54L319 35L259 49M8 138L139 152L88 158L161 162M392 138L261 152L312 158L239 162"/>
   ${word('CALL OF',53,19,100,'#fff0dc','Georgia',3)}
   ${word('OPLOO',131,90,390,'#fff0dc','Georgia',1)}
   ${word('ZOMBIES',182,26,226,'#ffccaf','Narrow',9)}
   <path fill="#fff0dc" d="M32 69L18 48L23 80ZM368 69L382 48L377 80Z"/>`)]
];
const ids=[6,10,11,12,13,14,15];
const styles=[
 ['Lockdown',0,'#ce291e'],['Vespers',0,'#9b6684'],['Curfew',0,'#f14c37'],
 ['Embers',1,'#edb372'],['Chapel',0,'#b7cee7'],['Quarantine',1,'#c22322'],['Elegy',2,'#d88787']
];
const places=[['Church','ChurchTower','SINT MATTHIAS'],['Windmill','Windmill','DE KORENBLOEM'],['Watermill','Watermill','WATERMOLEN']];
const scene=get('scene');
// Existing links use zero-based proposal numbers.
let [oldLogo,oldMenu,background]=location.hash.slice(1).split('-').map(Number);
let l=ids.indexOf(oldLogo+1),m=ids.indexOf(oldMenu+1);
if(l<0 || m<0) l=m=2;
let place=places[background]?background:styles[m][1];
function select(side,id){
 if(side==='logos') l=id;
 if(side==='menus') m=id;
 if(side==='places') place=id;
 draw();
}
function draw(){
 scene.className='style'+(ids[m]-1);
 scene.style.setProperty('--shot','url('+places[place][1]+'.jpg)');
 scene.querySelector('.location').textContent=places[place][2]+'   /   OPLOO';
 get('brand').innerHTML=designs[l][1];
 get('pair').textContent=`L${ids[l]}   ${designs[l][0]}    /    M${ids[m]}   ${styles[m][0]}`;
 for(const [side,id] of [['logos',l],['menus',m],['places',place]]){
   [...get(side).children].forEach((el,i)=>el.setAttribute('aria-pressed',i===id));
 }
 location.replace('#'+(ids[l]-1)+'-'+(ids[m]-1)+'-'+place);
}
for(const [side,items] of [['logos',designs],['menus',styles],['places',places]]){
 items.forEach(([name,asset,colour],i)=>{
    const b=document.createElement('button');
    b.setAttribute('aria-label',name);
    if(side==='places') b.innerHTML=`<img src="${asset}.jpg" alt="">${name}`;
    else {
      const sample=side==='logos'?asset:`<i style="background:${colour}"></i>`;
      b.innerHTML=sample+'<span><small>'+(side==='logos'?'L':'M')+ids[i]+'</small>'+name+'</span>';
    }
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
