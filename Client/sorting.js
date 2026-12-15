import { rubles } from './icons.js';
import { $, icon, escapeText as esc } from './icons.js';
import { levelOf, locationName } from './levels.js';
import { mapDiagram, two, room, zoneName } from './views.js';
import { sound } from './audio.js';
import { locateShift, orderMap, yardDiagram } from './yard-orders.js';

const angles={10:0,5:90,12:0,9:90,3:180,6:270};
const ports={10:'слева и справа',5:'сверху и снизу',12:'слева и снизу',9:'слева и сверху',3:'сверху и справа',6:'справа и снизу'};
const status=l=>l.running?'Работает':l.ready?'К запуску':'Настройка';
const code=l=>l.running?'running':l.ready?'ready':'setup';
const colors=['#a5d3e6','#eab5aa','#c3cb93','#c3b4e5'];

// A straight roller bed and a quarter turn share the same 100-unit tile.
function section(mask){
  const straight=mask===10||mask===5;
  const path=straight?'M0 50H100':'M0 50A50 50 0 0 1 50 100';
  const rollers=Array.from({length:straight?8:6},(_,i)=>
    straight?'<path d="M'+(6.25+i*12.5)+' 34v32"/>':'<path d="M0 34v32" transform="rotate('+((i+.5)*15)+' 0 100)"/>').join('');
  return `<svg viewBox="0 0 100 100" aria-hidden="true" fill="none">
    <path d="${path}" stroke="#111512" stroke-width="52"/>
    <path d="${path}" stroke="currentColor" stroke-width="46"/>
    <path d="${path}" stroke="#242926" stroke-width="36"/>
    <g stroke="currentColor" stroke-width="7">${rollers}</g>
    <g stroke="#ffffff" opacity=".23" stroke-width="2" transform="translate(-2 -1)">${rollers}</g>
  </svg>`;
}

// Generation lays one continuous run per column. Show a single useful turn on request.
function hint(panel){
  let row=panel.inlet;
  for(let col=0;col<4;col++){
    const rows=[0,1,2,3].filter(r=>panel.cells[4*r+col]);
    if(row===rows.at(-1))rows.reverse();
    const down=rows.at(-1)>row;
    for(const [i,r] of rows.entries()){
      const target=(i===0?8:down?1:4)|(i===rows.length-1?2:down?4:1);
      const tile=4*r+col;
      let mask=panel.cells[tile];
      if(mask===target)continue;
      for(let turns=1;turns<=3;turns++){
        mask=((mask<<1)&15)|(mask>>3);
        if(mask===target)return {tile,turns};
      }
    }
    row=rows.at(-1);
  }
  return null;
}

export class SortingDesk {
  constructor(field,send){
    this.field=field;
    this.send=send;
    this.el=$('sorting');
    this.el.addEventListener('click',e=>this.click(e));
    this.el.addEventListener('cancel',e=>{e.preventDefault();this.close(this.yard);});
    // Solving the last tile disables it and can move focus to the document body.
    window.addEventListener('keydown',e=>{
      if(!this.el.open || !this.yard || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey)return;
      const key=e.code;
      if(!['KeyE','Escape','Tab','KeyH','Digit1','Digit2','Digit3'].includes(key))return;
      e.stopImmediatePropagation();
      e.preventDefault();
      if(e.repeat)return;
      if(key.startsWith('Digit'))this.el.querySelector('[data-line="'+key.at(-1)+'"]').click();
      else if(key==='KeyH'){if(!$('sort-hint').hidden)$('sort-hint').click();}
      else this.close(true);
    },true);
  }
  open(state,crew,id,local=0){
    this.yard=!!this.field.yard;
    this.el.classList.toggle('yard-sort',this.yard);
    const map=this.yard?orderMap(state.order):state.missions.find(m=>m.id===id);
    if(!map?.lines[0]?.panel)return;
    this.id=id;
    this.local=local;
    this.lineId=(local>0?local:0)||map.lines.find(l=>!l.ready)?.id||map.lines.find(l=>!l.running)?.id||1;
    this.showHint=false;
    if(local||this.yard){
      this.field.pause();
      $('pause').hidden=true;
    }
    this.el.innerHTML=`
      <div class="sort-top">
        <h2 id="sorting-title">Сортировочная</h2>
        <span id="sort-location">${this.yard?'':local?zoneName(map.lines.find(l=>l.id===local).room):'Пульт базы'} · № ${id}</span>
        <button class="icon" data-desk="close" aria-label="Закрыть пульт">${icon('close')}</button>
      </div>
      <div class="sort-body">
        <section class="switchboard">
          <div class="sort-title"><h3 id="line-title"></h3><span id="line-status"></span></div>
          <div class="belt">
            <div class="belt-port" id="inlet">Вход${icon('arrow')}</div>
            <div class="tiles" id="tiles" role="group" aria-label="Секции конвейера"></div>
            <div class="belt-port" id="outlet">${icon('arrow')}Выход</div>
          </div>
          <div class="sort-bottom">
            <p id="sort-guide" aria-live="polite"></p>
            <button class="muted-button" id="sort-hint" data-desk="hint">${icon('help')}Подсказка</button>
            <button class="primary" id="sort-go" data-desk="go" hidden></button>
          </div>
        </section>
        <aside class="dispatch">
          <div class="sort-title"><h3>Линии</h3><span id="line-total"></span></div>
          <div id="line-list">${map.lines.map(l=>`
            <button data-line="${l.id}" ${!this.yard&&local&&local!==l.id?'disabled':''}>
              <b>${two(l.id)}</b><span>${l.name??zoneName(l.room)}</span><strong></strong>
            </button>`).join('')}</div>
          <div class="sort-floor">
            <div id="sort-map"></div>
            <div id="crew-rooms"></div>
          </div>
        </aside>
      </div>
      ${this.yard?'<div class="order-pay"><span id="order-reward"></span><span id="order-bank"></span></div>':''}
      <div id="sort-alerts" role="status"></div>`;
    this.el.showModal();
    this.sync(state,crew);
    this.el.scrollTop=0;
    this.el.querySelector('#tiles button:enabled, #sort-go:not([hidden])')?.focus({preventScroll:true});
  }
  close(resume){
    if(!this.el.open)return;
    this.el.close();
    this.el.replaceChildren();
    if((this.yard||this.local)&&this.field.scene){
      if(resume)this.field.play();
      else this.field.pause(true);
    }else document.querySelector('[data-action=console]')?.focus({preventScroll:true});
  }
  click(e){
    const btn=e.target.closest('button');
    if(!btn||btn.disabled)return;
    const {tile,line,desk}=btn.dataset;
    if(tile!=null){
      this.send(this.yard?'lineTurn':'turn',{id:this.yard?this.map.number:this.id,line:this.lineId,tile:+tile,rev:+btn.dataset.rev});
      sound.play('edit',.69);
      return;
    }
    sound.play('ui');
    if(line){
      this.lineId=+line;
      this.showHint=false;
      this.render();
    }else if(desk==='hint'){
      this.showHint=!this.showHint;
      this.drawTiles();
    }else if(desk==='go'){
      if(this.yard){
        if(this.local===0&&this.map.count===3)this.send('newOrder',{id:this.map.number});
        else if(this.local===this.lineId&&this.current.ready&&!this.current.running)
          this.send('lineStart',{id:this.map.number,line:this.lineId});
        else this.close(true);
      }else if(this.local){
        if(!this.current.running)this.send('startLine',{id:this.id,line:this.lineId});
        this.close(true);
      }else if(this.next){
        this.lineId=this.next.id;
        this.showHint=false;
        this.render();
      }else this.close(false);
    }else if(desk==='close')this.close(true);
  }
  sync(state,crew){
    if(!this.el.open)return;
    const map=this.yard?orderMap(state.order):state.missions.find(m=>m.id===this.id);
    if(!map?.lines[0]?.panel||state.me.zone!==((this.local||this.yard)?this.id:0)){this.close(false);return;}
    if(this.yard && this.map?.number!==map.number){
      this.lineId=this.local>0?this.local:1;
      this.showHint=false;
      delete $('tiles').dataset.currentLine;
    }
    this.state=state;
    this.map=map;
    this.crew=crew;
    this.render();
  }
  render(){
    const m=this.map;
    this.current=m.lines.find(l=>l.id===this.lineId);
    this.next=m.lines.find(l=>!l.ready);
    $('line-total').textContent='Запущено '+m.count+' из '+m.required;
    for(const l of m.lines){
      const button=$('line-list').querySelector('[data-line="'+l.id+'"]');
      button.setAttribute('aria-pressed',String(l.id===this.lineId));
      button.dataset.state=code(l);
      button.querySelector('strong').innerHTML=(l.running?icon('check'):'')+status(l);
    }
    if(this.yard){
      const location=this.local<0?'Карта смены':this.local===0?'Пульт КПП':'Линия '+two(this.local);
      $('sort-location').textContent=location+' · Заказ №'+m.number;
      $('order-reward').textContent=m.count===3?'Заказ выполнен · +96 000 ₽':'За запуск трёх линий · 96 000 ₽';
      $('order-bank').textContent='Касса  '+rubles(this.state.balance)+'     Кошелёк  '+rubles(this.state.me.wallet)+'     Мой зачёт  '+this.state.me.credits;
      $('sort-map').innerHTML=yardDiagram(this.field.scene,m,this.lineId);
    }else $('sort-map').innerHTML=mapDiagram(m,this.lineId);
    this.locate(this.crew);
    this.drawTiles();
  }
  drawTiles(){
    const line=this.current,p=line.panel,grid=$('tiles');
    const changed=+grid.dataset.currentLine!==line.id;
    const readOnly=this.yard && this.local!==0 && this.local!==line.id;
    $('line-title').textContent='Линия '+two(line.id)+' · '+(line.name??zoneName(line.room));
    $('line-status').textContent=status(line);
    $('line-status').dataset.state=code(line);
    if(changed){
      grid.dataset.currentLine=line.id;
      grid.innerHTML=p.cells.map((mask,i)=>mask?
        `<button data-tile="${i}">${section(mask)}</button>`:'<div class="blank"></div>').join('');
      for(const id of ['inlet','outlet'])$(id).style.top=((p[id]+.5)*25)+'%';
    }
    grid.classList.toggle('joined',line.ready);
    $('outlet').classList.toggle('joined',line.ready);
    const step=this.showHint&&!readOnly&&!line.ready?hint(p):null;
    for(const btn of grid.querySelectorAll('button')){
      const i=+btn.dataset.tile,mask=p.cells[i],rev=p.revisions[i];
      if(changed||rev!==+btn.dataset.rev){
        const angle=changed?angles[mask]:+btn.dataset.angle+(rev-Number(btn.dataset.rev))*90;
        btn.dataset.angle=angle;
        btn.dataset.rev=rev;
        btn.dataset.mask=mask;
        btn.firstChild.style.transform='rotate('+angle+'deg)';
      }
      btn.classList.toggle('linked',p.path.includes(i));
      btn.classList.toggle('suggested',i===step?.tile);
      btn.disabled=line.ready||readOnly;
      btn.setAttribute('aria-label',`Ряд ${Math.floor(i/4)+1}, секция ${i%4+1}. Концы ${ports[mask]}. ${line.ready?'Собрано':readOnly?'Только просмотр':'Повернуть вправо'}`);
    }
    const go=$('sort-go');
    go.hidden=!line.ready;
    $('sort-hint').hidden=line.ready;
    $('sort-hint').setAttribute('aria-pressed',String(this.showHint));
    if(this.yard && (line.ready||readOnly)){
      $('sort-hint').hidden=true;
      const complete=this.map.count===3;
      const start=this.local===line.id && line.ready && !line.running;
      const next=this.local===0 && complete;
      go.hidden=!start&&!next;
      go.textContent=next?'Взять новый заказ':'Запустить линию';
      $('sort-guide').textContent=complete?(next?'Все три линии работают.':'Следующий заказ можно взять у КПП.'):
        start?'Путь собран. Можно запускать.':line.running?'Посылки идут по линии.':
        line.ready?'Подойди к линии '+two(line.id)+' и запусти её на месте.':
        'Только просмотр. Настройка доступна у КПП или у линии '+two(line.id)+'.';
      return;
    }
    if(line.ready){
      $('sort-guide').textContent=line.running?'Ящики идут по линии.':this.local?'Путь собран. Можно запускать.':'Путь собран. Нажмите F у линии. '+zoneName(line.room)+'.';
      go.textContent=this.local?(line.running?'Вернуться к линии':'Запустить линию'):this.next?'К линии '+two(this.next.id):'К вылазкам';
    }else{
      $('sort-guide').textContent=step?'Поверните выделенную секцию '+step.turns+(step.turns===1?' раз.':' раза.'):'Щелчок поворачивает секцию конвейера на 90°. Соедините вход с выходом.';
    }
  }
  locate(crew){
    if(!this.el.open)return;
    this.crew=crew;
    if(this.yard){
      const at=this.field.current?.station;
      if(at!=null && this.local!==at){this.local=at;this.showHint=false;this.render();return;}
      locateShift(this.state,this.field.frame);
      return;
    }
    const active=this.local?this.field.frame?.players??[]:crew.filter(p=>p.zone===this.id);
    const positions=active.map(p=>({p,who:this.state.team.find(t=>t.id===p.id&&t.zone===this.id)})).filter(item=>item.who);
    const route=$('crew-route');
    if(route){
      const activeLevels=new Set(positions.map(({p})=>levelOf(p,this.map)));
      const decks=this.map.district.decks.filter(d=>d.kind==='tunnel'&&activeLevels.has(-1)||d.kind==='bridge'&&activeLevels.has(1));
      route.innerHTML=decks.map(d=>`<rect x="${d.x1}" y="${d.z1}" width="${d.x2-d.x1}" height="${d.z2-d.z1}"
        fill="${d.kind==='tunnel'?'#5595a8':'#e6be65'}" fill-opacity=".54"/>`).join('');
    }
    $('crew-map').innerHTML=positions.map(({p,who},i)=>`<g transform="translate(${p.x} ${p.z})" data-player="${p.id}">
      <title>${esc(who.name)} · ${locationName(p,this.map,true)||zoneName(room(p,this.map))}</title>
      <circle r="${this.map.district?2.45:1.91}" fill="${p.down?'#f18d68':colors[i]}" stroke="#111512" stroke-width=".27"/>
      <text y="1.14" text-anchor="middle" fill="#121514" font-size="${this.map.district?3.23:2.76}" font-weight="800">${p.down?'+':'АБВГ'[i]}</text>
    </g>`).join('');
    $('crew-rooms').innerHTML=positions.length?positions.map(({p,who},i)=>`
      <div class="${p.down?'rescue':''}"><b style="background:${p.down?'#f18d68':colors[i]}">${'АБВГ'[i]}</b><span>${esc(who.name)}${p.id===this.state.me.id?' (вы)':''}</span><strong>${p.down?'+ ':p.parcel?'! ':''}${locationName(p,this.map,true)||zoneName(room(p,this.map))}</strong></div>`).join(''):
      '<p>На объекте пока никого нет. Линии можно подготовить заранее.</p>';
  }
}
