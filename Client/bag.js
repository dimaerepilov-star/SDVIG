import { $, icon } from './icons.js';
import { sound } from './audio.js';

const items={
  aid:['Аптечка','Восстанавливает 45 здоровья за 1,6 с. Если вы упали, можно подняться за 3 с.'],
  material:['Материалы','До 8 единиц в ячейке. Доставьте их на базу через любой открытый выход.'],
  parcel:['Срочный груз','Занимает две ячейки. Доставьте груз на базу, чтобы получить 112 000 ₽.']
};

// The colours, straps and latches match the pickups in the yard.
function cargoIcon(kind){
  const aid=kind==='aid',parcel=kind==='parcel';
  const [lid,body,shade]=aid?['#8ab39a','#507e66','#345648']:parcel?
    ['#88acbc','#436883','#2c4657']:['#f5bb6e','#cc8036','#8c5225'];
  const strap=parcel?'#f2b459':'#454b47';
  return `<svg viewBox="0 0 96 76" aria-hidden="true">
    <ellipse cx="46" cy="67" rx="39" ry="5" fill="#141613" opacity=".8"/>
    <path d="M5 25 25 12 90 19 70 33Z" fill="${lid}"/>
    <path d="M5 25 70 33V68L5 60Z" fill="${body}"/>
    <path d="M70 33 90 19V54L70 68Z" fill="${shade}"/>
    <path d="M5 34 70 42 90 28" stroke="#252921" fill="none" stroke-width="3"/>
    <path d="M33 21V13L39 9 57 11V19" fill="none" stroke="#131714" stroke-width="6" stroke-linejoin="round"/>
    <path d="M14 61V26L33 13 M61 67V32L80 18" fill="none" stroke="${strap}" stroke-width="6"/>
    <path d="M14 33V41 M61 39V47" stroke="#bcbcaf" stroke-width="5"/>
    <g transform="translate(38 48) skewY(7)">
    ${aid?'<path d="M-10 0H10 M0 -10V10" stroke="#f0f3e7" stroke-width="6"/>':
      parcel?'<path d="M-10 0 0-10 10 0 0 10Z" fill="#ffc360"/><path d="M0 -5V2 M0 4V6" stroke="#322e28" stroke-width="3"/>':
        '<rect x="-13" y="-6" width="26" height="13" fill="#f3ddb0"/><path d="M-9 -2H9 M-9 2H4" stroke="#62533c" stroke-width="2"/>'}
    </g></svg>`;
}

export class Bag {
  constructor(field){
    this.field=field;
    this.el=$('bag');
    this.el.addEventListener('cancel',e=>{e.preventDefault();this.close();});
    this.el.addEventListener('click',e=>{
      const btn=e.target.closest('button');
      if(!btn||btn.disabled)return;
      const {slot,bag}=btn.dataset;
      if(slot!==undefined){
        this.index=Number(slot);this.count=this.stacks[this.index].count;
      }else if(bag==='close'){this.close();return;}
      else if(bag==='heal'){this.heal();return;}
      else if(bag==='drop'){
        const {kind}=this.stacks[this.index];
        field.send('drop',{id:field.scene.id,rev:this.revision,text:kind,tile:this.count});
        this.close();return;
      }else if(bag==='less')this.count--;
      else if(bag==='more')this.count++;
      sound.play('ui',.55);
      this.draw();
      this.el.querySelector(slot!==undefined?'[data-slot="'+slot+'"]':'[data-bag="'+bag+'"]')?.focus({preventScroll:true});
    });
  }
  show(){
    const f=this.field;
    if(f.current.down||f.current.action||this.el.open)return;
    f.pause();$('pause').hidden=true;
    this.index=0;this.revision=null;
    this.update(f.current);
    this.el.showModal();
    sound.play('cloth');
  }
  close(resume=true){
    if(!this.el.open)return;
    this.el.close();
    if(resume){this.field.play();sound.play('cloth',.65);}
  }
  heal(){
    if(!this.player.kits||this.player.health>=100)return;
    this.field.send('heal',{id:this.field.scene.id});
    this.close();
  }
  update(p){
    if(this.revision===p.bagRevision&&this.player?.health===p.health)return;
    this.player=p;
    this.revision=p.bagRevision;
    const stacks=[];
    if(p.parcel)stacks.push({kind:'parcel',count:1});
    for(let i=0;i<p.kits;i++)stacks.push({kind:'aid',count:1});
    for(let i=p.cargo;i>0;i-=8)stacks.push({kind:'material',count:Math.min(8,i)});
    this.stacks=stacks;
    this.index=Math.max(0,Math.min(this.index,stacks.length-1));
    this.count=stacks[this.index]?.count??0;
    this.draw();
  }
  draw(){
    const p=this.player,slot=this.stacks[this.index],kind=slot?.kind;
    const capacity=p.slots;
    const cells=this.stacks.map(({kind,count},i)=>`
      <button class="bag-cell ${kind}" data-slot="${i}" aria-pressed="${i===this.index}" aria-label="${items[kind][0]} × ${count}">
        ${cargoIcon(kind)}<span>${kind==='material'?'× '+count:kind==='parcel'?'2 яч.':'+'}</span>
      </button>`).join('');
    const empty=Array.from({length:Math.max(0,capacity-p.used)},(_,i)=>`<div class="bag-cell empty">0${p.used+i+1}</div>`).join('');
    const help=kind==='material'?`<div class="bag-count row"><span>Выложить</span>
      <button data-bag="less" aria-label="Уменьшить" ${this.count===1?'disabled':''}>−</button>
      <strong>${this.count}</strong>
      <button data-bag="more" aria-label="Увеличить" ${this.count===slot.count?'disabled':''}>+</button></div>`:'';
    this.el.innerHTML=`
      <div class="row heading"><h2 id="bag-title" class="row">${icon('bag')}Полевой рюкзак</h2>
        <button data-bag="close" aria-label="Закрыть рюкзак">Tab ${icon('close')}</button></div>
      <div class="bag-layout">
        <section>
          <div class="row bag-cap"><span>Занято ${p.used} из ${capacity}</span><b class="row">${icon('health')}Здоровье ${p.health}</b></div>
          <div class="bag-grid" style="--columns:${capacity===6?3:4}">${cells}${empty}</div>
          <div class="bag-pocket row">${icon('plans')} Отдельный карман <b>${p.sample?(p.sample==='arc'?'Сумка':'Накладки'):'Пусто'}</b></div>
        </section>
        <section class="bag-detail">
          <h3>${slot?items[kind][0]:'Рюкзак пуст'}</h3>
          <p>${slot?items[kind][1]:'Материалы собираются при приближении. У аптечки или оставленных вещей нажмите F.'}</p>
          <div class="fill"></div>
          ${help}
          ${kind==='aid'?`<button data-bag="heal" class="primary" ${p.health>=100?'disabled':''}>${p.health>=100?'Здоровье полное':'H　Применить'}</button>`:''}
          ${slot&&this.field.frame.outing?`<button data-bag="drop" class="muted-button">Оставить на земле ${kind==='material'?'× '+this.count:''}</button>`:''}
        </section>
      </div>
      <div class="bag-note">Вещи на земле может подобрать напарник по F. Смена продолжается.</div>`;
  }
}
