import { rubles } from './icons.js';
import { $, icon, escapeText as esc } from './icons.js';
import { locationName, shownBlock, shownStair } from './levels.js';
import { clamp } from './math.js';

const formatName=m=>m.goal==='sorting'?'Сортировочная':m.goal==='relay'?'Контрольная смена':'Подвижный рубеж';
export const task=m=>m.goal==='sorting'?'Запустите три линии во дворе и на заводе. Настроить их можно на месте или с базы.':m.goal==='relay'?'Закройте синие мишени на стойках. Остерегайтесь соперников в оранжевой форме.':'Выведите из игры соперников в оранжевой форме. Перед выстрелом они поднимают оружие.';
export const place=id=>id===-17?'Двор 17':id===0?'База':id<0?'Полигон':'Вылазка №'+id;
const bar=(value,cap,cls='')=>`<div class="track ${cls}"><div style="width:${clamp(value/cap*100,0,100)}%"></div></div>`;
export const action=(act,text,css='muted-button',id=0,disabled=false)=>
  `<button data-action="${act}" data-id="${id}" class="${css}" ${disabled?'disabled':''}>${text}</button>`;

export const controls=`<dl>
  <dt>W A S D</dt><dd>Движение</dd>
  <dt>Мышь / стрелки</dt><dd>Обзор</dd>
  <dt>ЛКМ / пробел</dt><dd>Выстрел</dd>
  <dt>R</dt><dd>Перезарядка</dd>
  <dt>Shift</dt><dd>Бег</dd>
  <dt>F</dt><dd>Действие рядом или помощь</dd>
  <dt>Tab</dt><dd>Полевой рюкзак</dd>
  <dt>H</dt><dd>Аптечка или подъём</dd>
  <dt>M / Q</dt><dd>Карта / смена этажа</dd>
  <dt>E</dt><dd>Эвакуация в зелёном круге</dd>
  <dt>X</dt><dd>Отмена действия</dd>
  <dt>Esc</dt><dd>Меню без паузы мира</dd>
</dl>`;

export function catalog(config,images){
  const summary={spark:'Ремонт',echo:'Защита груза',flux:'Скорость',cell:'Радиус сбора',tide:'Качество ремонта',shell:'Броня',arc:'Доставка',stasis:'Броня'};
  $('modules').innerHTML=config.modules.map(m=>`<button class="mod" data-action="add" data-key="${m.key}" title="${m.hint}" aria-label="Добавить предмет ${m.name}">
    <img alt="" draggable="false" src="${images[m.key]}"><span>${m.name}<small>${summary[m.key]}</small></span>${icon('plus')}
    </button>`).join('');
}

export function selection(bench){
  const p=bench.current();
  $('tools').hidden=!p;
  if(!p)return;
  $('tools').innerHTML=p.id===0?'Основа рюкзака закреплена на столе':`
    <b>${bench.config.modules.find(m=>m.key===p.kind).name}</b>
    <button class="icon flip" title="Повернуть на 15°" aria-label="Повернуть влево" data-action="rotate" data-id="15">${icon('rotate')}</button>
    <button title="Сменить ось поворота" data-action="axis">${{angle:'Z',turn:'Y',tilt:'X'}[bench.axis]} ${p[bench.axis]}° ${icon('down')}</button>
    <button class="icon" title="Повернуть на −15°" aria-label="Повернуть вправо" data-action="rotate" data-id="-15">${icon('rotate')}</button>
    <span class="divider"></span>
    <button class="icon" title="Отдалить" aria-label="Уменьшить глубину" data-action="depth" data-id="-.15">${icon('minus')}</button>
    <span>Глубина ${p.z.toFixed(2)}</span>
    <button class="icon" title="Приблизить" aria-label="Увеличить глубину" data-action="depth" data-id=".15">${icon('plus')}</button>
    <span class="divider"></span>
    <button class="icon danger" title="Убрать предмет (Delete)" aria-label="Убрать предмет" data-action="remove">${icon('trash')}</button>`;
}

export function benchView(s,bench) {
  selection(bench);
  $('slots').textContent=s.bench.length+' / '+bench.config.limit;
  $('plan-count').textContent=s.library.length||'';
  document.querySelectorAll('.mod').forEach(el=>{
    const m=bench.config.modules.find(mod=>mod.key===el.dataset.key);
    const locked=!!m.source&&!s.research.includes(m.key);
    const unique=m.source&&s.bench.some(part=>part.kind===m.key);
    el.classList.toggle('locked',locked);
    el.disabled=!locked&&(s.bench.length>=bench.config.limit||!!unique);
    el.draggable=!locked&&!el.disabled;
    el.title=locked?'Найти в вылазке «'+m.source+'»':m.hint;
    el.setAttribute('aria-label',(locked?'Как открыть ':'Добавить предмет ')+m.name);
    el.querySelector('svg').outerHTML=icon(locked?'help':unique?'check':'plus');
  });
  $('undo').disabled=!bench.undo;
  $('bonds').innerHTML=icon('spark')+'Связки <strong>'+s.bonds.length+' / '+bench.config.pairs.length+'</strong>'+icon('arrow');
  $('stats').innerHTML=[
    ['Бонус брони','armor',60],['Ремнаборы','repairs',5],['Броня за ремонт','repair',60],
    ['К скорости','mobility',12,'%'],['Радиус сбора','pickup',200,' см'],['Защита груза','saved',5],['За доставку','haul',2]
  ].map(([label,key,cap,unit=''])=>{
    const diff=s.specs[key]-s.me.kit[key];
    const extra=key==='repair'?4*s.baseLevel:key==='repairs'?s.me.maxRepairs-s.me.kit.repairs:0;
    const v=s.specs[key]+extra;
    const delta=diff?`<em class="${diff<0?'loss':''}">${diff>0?'+':''}${diff}</em>`:'';
    return `<div class="spec"><div class="row"><span>${label}</span><strong>${delta}${v}${unit}</strong></div>${bar(v,cap)}</div>`;
  }).join('');
  $('equipped').innerHTML=bench.isEquipped?'Личный рюкзак':'Сравнение со своим '+action('reset','Вернуть свой','');
  $('equip').innerHTML=bench.isEquipped?icon('check')+'В снаряжении':icon('check')+'Взять рюкзак';
  $('equip').disabled=bench.isEquipped;
  $('equip').classList.toggle('ready',bench.isEquipped);
  document.querySelector('#bench [data-action="range"]').className=bench.isEquipped?'primary':'muted-button';
}

export const two=n=>String(n).padStart(2,'0');
import { room } from './visibility.js';
export { room };
export const zoneName=id=>(id>10?'Двор ':'Цех ')+two(id);
export const bayName={west:'Запад',east:'Восток',rail:'Тупик',entry:'Выход',compressors:'Насосная',office:'Диспетчерская',freight:'Приёмка',shelves:'Склад',workshop:'Мастерская',conveyor:'Сортировка'};

export function mapDiagram(m,selected=0){
  const tone=m.theme==='amber'?'#d7a268':'#94adbc';
  const facade=b=>!b.prop||['wall','facade','dispatch','depot','pump'].includes(b.prop);
  const district=m.district,ox=district?.offsetX??0,oz=district?.offsetZ??0;
  const box=(r,fill)=>`<rect x="${r.x1}" y="${r.z1}" width="${r.x2-r.x1}" height="${r.z2-r.z1}" fill="${fill}"/>`;
  const terrain=district?[
    ...district.hills.flatMap(h=>[1,.64,.31].map(r=>`<ellipse cx="${h.x}" cy="${h.z}" rx="${r*h.rx}" ry="${r*h.rz}" fill="#6d8a51" fill-opacity=".23" stroke="#647956" stroke-width=".2"/>`)),
    ...district.roads.map(r=>box(r,'#44483f')),
    ...district.buildings.map(b=>box(b,'#38423e')),
    ...district.stairs.filter(s=>shownStair(s,0)).map(s=>box(s,s.from<0||s.to<0?'#63838a':'#9b8659'))
  ].join(''):'';
  const base=m.bays.length?`<rect width="${m.width}" height="${m.depth}" fill="#252e26"/>
    ${terrain}<path transform="translate(${ox} ${oz})" d="M5 57 H71 M${m.startX-ox} ${district?80:m.depth}V29 M6 6 V57 M70 6 V57" stroke="#42473f" stroke-width="5.8" fill="none"/>
    ${m.bays.filter(b=>b.points.length).map(b=>`<polygon points="${b.points.map(p=>p.x+','+p.z).join(' ')}" fill="#343a38"/>`).join('')}`:'';
  const blocks=m.blocks.filter(b=>shownBlock(b,0)).map(b=>b.prop==='tree'?`<circle cx="${b.x}" cy="${b.z}" r="1.1" fill="#506045"/>`:
    `<rect x="${b.x-b.w/2}" y="${b.z-b.d/2}" width="${b.w}" height="${b.d}" opacity="${b.crate||!facade(b) ? .39 : 1}"
      ${b.angle?'transform="rotate('+b.angle*180/Math.PI+' '+b.x+' '+b.z+')"':''} stroke="currentColor" stroke-width="${facade(b)&&!b.crate ? .24 : 0}"/>`).join('');
  const gates=m.passages.filter(d=>d.release).map(d=>{
    const closed=m.blocks.some(b=>b.gate===d.id);
    const turn=(d.vertical?-90:0)+(d.release===d.a?180:0);
    return `<g data-gate="${d.id}" data-open="${!closed}" transform="translate(${d.x} ${d.z}) rotate(${turn})" fill="${closed?'#e7926b':'#b2d797'}">
      ${closed?'<path d="M-1.6 -.49H1.6V.49H-1.6ZM-1 2.7L0 1L1 2.7Z"/>':'<path d="M-1.6 -.62h.62V.62h-.62zM.98 -.62h.62V.62h-.62z"/>'}
    </g>`;
  }).join('');
  const lines=m.lines.map(l=>`<g transform="translate(${l.x} ${l.z}) scale(${district?1.77:1.34})" class="place-line" data-station="${l.id}">
    ${l.id===selected?'<rect x="-1.85" y="-1.85" width="3.7" height="3.7" fill="none" stroke="#f4ead8" stroke-width=".22"/>':''}
    <rect x="-1.45" y="-1.45" width="2.9" height="2.9" rx=".28" fill="${l.running?'#b4d391':l.ready?'#eec174':'#b4c6cf'}"/>
    <text y=".82" text-anchor="middle" fill="#171917" font-size="2.35" font-weight="800">${l.id}</text></g>`).join('');
  const rooms=selected?m.bays.map(b=>`<text x="${b.x}" y="${b.z+(b.id===13?-2.4:b.id===14?.9:2.27)}" text-anchor="middle" fill="#c6cdc2" font-size="${district?3.13:2.64}" font-weight="600">${two(b.id)}</text>`).join(''):'';
  const pad=selected?1:3;
  return `<svg viewBox="-${pad} -${pad} ${m.width+2*pad} ${m.depth+2*pad}" class="diagram" style="color:${tone}" fill="currentColor" aria-label="Схема сектора">
    ${base}
    <g>${blocks}</g><circle cx="${m.startX}" cy="${m.startZ}" r="${selected?2.1:1.25}" fill="${selected?'none':'#c1cc92'}" stroke="#b3cc87" stroke-width=".25"/>
    ${selected&&district?'<g id="crew-route"></g>':''}${rooms}${gates}${lines}${selected?'<g id="crew-map"></g>':''}</svg>`;
}

function result(t){
  if(!t)return '';
  const total=(t.scrapPayment??0)+t.parcel;
  const ok=t.outcome==='delivered';
  const summary=ok?'Эвакуация · '+esc(t.exit):t.outcome==='left'?'Выход без добычи':'Аварийный возврат';
  const time=Math.floor(t.seconds/60)+':'+String(t.seconds%60).padStart(2,'0');
  const facts=['№ '+t.sector+'  ·  '+formatName(t),time,t.complete?'Контракт закрыт':'Контракт в работе'];
  if(t.cargo)facts.push('Груз +'+t.cargo);
  if(t.bonus)facts.push('Бонус +'+t.bonus);
  if(t.saved)facts.push('Сохранено '+t.saved);
  if(t.lost)facts.push('Потеряно '+t.lost);
  if(t.parcel)facts.push('Срочный груз +'+rubles(t.parcel));
  if(t.sample)facts.push((ok?'Доставлен комплект':'Потерян комплект')+' «'+(t.sample==='arc'?'Сумка':'Накладки')+'»');
  if(t.rescues)facts.push('Подъёмов '+t.rescues);
  return `<section class="trip-result ${ok?'delivered':''}" aria-label="Итоги вылазки">
    <div><h3>${summary}</h3><p>${facts.join('　·　')}</p></div>
    <strong>${icon('alloy')} +${rubles(total)}</strong></section>`;
}

export function board(s) {
  const panel=$('jobs'), previous=panel.scrollTop;
  panel.innerHTML=`<div class="page">
    <h1>Вылазки</h1>
    <p>Промзона № 17. Примите контракт, чтобы получить зачёт вместе со сменой. Можно остаться на базе или подключиться позже.</p>
    ${result(s.me.lastTrip)}
    <div class="jobs-list">${s.missions.map(m=>{
      const accepted=s.me.accepted.includes(m.id), active=s.team.filter(t=>t.zone===m.id);
        const sorting=m.goal==='sorting';
        const item=m.goal==='relay'?'Сумка и лёгкая рама':'Накладки и защитная рамка';
        return `<article class="job" data-goal="${m.goal}">
        <div class="map">${mapDiagram(m)}<small>№ ${m.id} &nbsp; / &nbsp; ${m.bays.length?(m.goal==='relay'?'Литейная':m.goal==='drone'?'Сборочный':'Сортировка'):'Склад'} &nbsp; · &nbsp; ${m.district?'4 здания':m.bays.length?'10 цехов и двор':'9 цехов'}</small></div>
        <div class="job-info">
          <div class="row"><h2>${formatName(m)}</h2><div class="fill"></div><span class="reward">${icon('alloy')} +${rubles(m.reward)}</span></div>
            <p>${task(m)}<span class="sample">${sorting?(accepted?'Пульт доступен · F у линии':'Примите контракт, чтобы открыть пульт'):'Синий кейс · '+item}</span></p>
            <div class="row"><span>${sorting?'Запущено':'Цели'}</span><b>${m.count} / ${m.required}</b><div class="fill"></div>${icon('crew')} <span>Приняли ${m.members}</span></div>
          ${bar(m.count,m.required,'energy')}
          <div class="location">${active.length?active.map(t=>'<div class="pilot"><span>'+esc(t.name)+'</span><span id="pilot-'+t.id+'">В секторе</span></div>').join(''):'Сектор свободен'}</div>
            <div class="row job-actions">${sorting&&accepted?action('console',icon('nodes')+'Пульт','muted-button',m.id):action('accept',accepted?icon('check')+'Принято':'Принять','muted-button',m.id,accepted)}
          ${action('deploy',(active.length?'К группе':'В сектор')+icon('arrow'),'primary',m.id)}</div>
            ${active.length&&accepted&&!sorting?action('support',icon('spark')+(m.supported?'Резерв использован':'Пополнить броню и боезапас'),'support',m.id,m.supported):''}
        </div></article>`;
    }).join('')}</div>
    <p class="hint">Вход в сектор автоматически принимает контракт. Для доставки материалов вернитесь к зелёной разметке и нажмите E. M открывает карту, Q меняет этаж. У служебных ворот нажмите F со стороны треугольника.</p>
    <div class="row loadout">${icon('spark')} <b>С собой</b><span>Урон за выстрел ${s.me.stats.volleyDamage} &nbsp; · &nbsp; Броня ${s.me.maxShield} &nbsp; · &nbsp; Магазин ${s.me.maxAmmo}</span>
    <button data-tab="bench">Рюкзак ${icon('arrow')}</button><button data-tab="rig">Оружейная ${icon('arrow')}</button></div>
  </div>`;
  panel.scrollTop=panel.dataset.trip!==JSON.stringify(s.me.lastTrip)?0:previous;
  panel.dataset.trip=JSON.stringify(s.me.lastTrip);
}

export function telemetry(data,state){
  for(const p of data){
    const node=$('pilot-'+p.id);
    if(!node)continue;
    const site=state?.missions.find(m=>m.id===p.zone);
    node.textContent=p.down?'Нужна помощь · '+(site?locationName(p,site,true)||zoneName(room(p,site)):'Сектор'):site?.goal==='sorting'?(locationName(p,site,true)||zoneName(room(p,site)))+' · Груз '+p.cargo:'Броня '+p.shield+'/'+p.maxShield+' · Патроны '+p.ammo+'/'+p.maxAmmo;
    if(!p.down)node.textContent+=' · Здоровье '+p.health+(p.parcel?' · Срочный груз':'');
    node.classList.toggle('danger',p.down||p.health<40||p.shield<p.maxShield*.45);
  }
}

export function skills(s,config) {
  const p=s.me.progress, panel=$('skills'), previous=panel.scrollTop;
  panel.innerHTML=`<div class="page">
    <div class="row"><h1>Развитие</h1><div class="fill"></div><b class="reward">Свободные очки &nbsp; ${p.points}</b></div>
    <p>Каждый закрытый контракт даёт одно очко. Первые три уровня повышают оба навыка ветки. Затем их можно улучшать по отдельности.</p>
    <div class="branches">${config.branches.map(b=>{
      const common=b.skills.every(a=>(p.ranks[a.key]||0)<config.common);
      return `<article><h3>${b.name}</h3>${b.skills.map(a=>{
        const rank=p.ranks[a.key]||0;
        return `<div class="talent">
          <div class="row"><b>${a.name}</b><div class="fill"></div><span>${rank} / ${config.levels}</span>
          ${common?'':action('skill',icon('plus'),'icon',a.key,!p.points||rank===config.levels)}</div>
          ${bar(rank,config.levels,'energy')}<p>${a.effect} за уровень</p></div>`;
      }).join('')}${common?action('skill',icon('plus')+'Улучшить ветку','muted-button',b.key,!p.points):'<p>Индивидуальные навыки</p>'}</article>`;
    }).join('')}</div>
    <h2>Перки</h2>
    <p>Выполнено контрактов · ${p.wins}. На базе можно бесплатно сменить один активный перк.</p>
    <div class="branches perks">${config.perks.map(perk=>{
      const active=perk.key===p.perk,locked=perk.wins>p.wins;
      return `<article><h3>${perk.name}</h3><p>${perk.effect}</p>
        ${action('perk',active?icon('check')+'Выбран':locked?'Контракты  '+p.wins+' / '+perk.wins:'Выбрать',active?'primary':'muted-button',perk.key,active||locked)}</article>`;
    }).join('')}</div>
    <h2>Мастерство</h2>
    <p>Каждые пять закрытых мишеней дают +3% к скорости перезарядки в этом режиме. Предел +15%.</p>
    <div class="practice">${[['Одиночный выстрел',p.focus],['Дробовик',p.fan]].map(([label,v])=>
      `<div><div class="row"><b>${label}</b><span>${v} целей</span><div class="fill"></div><b>+${Math.min(5,Math.floor(v/5))*3}%</b></div>${bar(v,25)}</div>`).join('')}</div>
  </div>`;
  panel.scrollTop=previous;
}
