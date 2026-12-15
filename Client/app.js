import { rubles } from './icons.js';
import { Renderer } from './render.js';
import { Bench, thumbnails } from './bench.js';
import { Armory } from './armory.js';
import { isRig } from './kaskad.js';
import { sound } from './audio.js';
import { $, icon, escapeText as esc } from './icons.js';
import { place, controls, action, catalog, selection, benchView, board, skills, telemetry } from './views.js';
import { Field } from './field.js';
import { SortingDesk } from './sorting.js';

const dialog=$('dialog');
let socket, config, state, renderer, bench, field, armory, desk;
let tab='rig',editor='rig', stopped=false, connected=false, retry=0, dialogKey='',dialogRevision=0;
const prefix=document.documentElement.hasAttribute('data-yard')?'sdvig.yard.':'sdvig.';
const store=Object.fromEntries(['player','profiles','guest','access','world'].map(k=>[k,prefix+k]));
let profile=sessionStorage.getItem(store.player)||localStorage.getItem(store.player)||'';
let crewData=[];
const profiles=()=>JSON.parse(localStorage.getItem(store.profiles)||'[]');

function remember(name){
  const saved=profiles();
  const entry=saved.find(item=>item.token===profile);
  if(entry?.name===name)return;
  if(entry)entry.name=name;
  else saved.push({token:profile,name});
  localStorage.setItem(store.profiles,JSON.stringify(saved));
}

function profileButtons(){
  return profiles().map((entry,i)=>entry.token===profile?'':action('switch',esc(entry.name),'muted-button',i)).join('');
}
let access=location.hash.slice(1)||sessionStorage.getItem(store.access)||'';
if(location.hash){
  sessionStorage.setItem(store.access,access);
  history.replaceState(null,'',location.pathname);
}

function loading(title,body,button=''){
  $('loading').hidden=false;
  $('loading').innerHTML='<img src="/logo.svg" alt=""><h1>'+esc(title)+'</h1><p>'+esc(body)+'</p>'+button;
}

function notice(message,tone='info'){
  const item=document.createElement('div');
  item.className='notice '+tone;
  item.textContent=message;
  const host=$('sort-alerts')??(dialog.open?dialog:$('notices'));
  if(host.querySelectorAll('.notice').length>=3)host.querySelector('.notice').remove();
  host.append(item);
  if(tone==='ok'||tone==='bad')sound.play(tone);
  setTimeout(()=>item.remove(),3200);
}

function send(type,values={}) {
  if(!connected || socket?.readyState!==WebSocket.OPEN)return false;
  socket.send(JSON.stringify({type,rev:state?.revision,...values}));
  return true;
}

function connect(){
  if(stopped)return;
  socket=new WebSocket('ws://'+location.host+'/play');
  socket.onopen=()=>socket.send(JSON.stringify({token:profile,access}));
  socket.onmessage=event=>{
    const data=JSON.parse(event.data);
    switch(data.type) {
      case 'refused':
        stopped=true;
        if(data.reason==='busy')loading('Профиль уже в игре','Для второго игрока в этом браузере можно создать отдельный профиль.',
          profileButtons()+action('guest','Создать профиль','primary')+action('retry','Повторить подключение'));
        else if(data.reason==='full')loading('В смене четыре игрока','Дождитесь свободного места.',action('retry','Повторить'));
        else loading('Нужна ссылка-приглашение','Откройте полную ссылку из окна сервера, включая код после решётки.');
        break;
      case 'hello':
        config=data;
        field.setYard(data.yard==='yard17-v1');
        // A reset world at the same address must not offer the old roster in the profile menu.
        if(localStorage.getItem(store.world)!==data.worldId){
          if(!profile||profile!==data.token){
            localStorage.removeItem(store.profiles);
            localStorage.removeItem(store.player);
            sessionStorage.removeItem(store.guest);
          }
          localStorage.setItem(store.world,data.worldId);
        }
        profile=data.token;
        sessionStorage.setItem(store.player,profile);
        if(!localStorage.getItem(store.player)||!sessionStorage.getItem(store.guest))
          localStorage.setItem(store.player,profile);
        connected=true; retry=0;
        break;
      case 'state':
        $('loading').hidden=true;
        if(state&&data.me.zone===0){
          if(state.revision!==data.revision)sound.play('cloth');
          else if(state.rackRevision!==data.rackRevision)sound.play('edit');
        }
        state=data;
        remember(state.me.name);
        if(field.yard){
          render();
          if(desk.el.open)desk.sync(state,crewData);
          break;
        }
        bench.sync(state,config);
        armory.sync(state,config);
        render();
        desk.sync(state,crewData);
        break;
      case 'lines':{
        if(field.yard)break;
        const m=state.missions.find(m=>m.id===data.id);
        if(m){m.lines=data.lines;desk.sync(state,crewData);}
        break;
      }
      case 'scene': field.enter(data);break;
      case 'frame':
        field.update(data);
        if(field.yard){
          if(desk.el.open)desk.locate(crewData);
          break;
        }
        if(desk.el.open&&desk.local&&performance.now()>(desk.nextMapUpdate??0)){
          desk.locate(crewData);desk.nextMapUpdate=performance.now()+240;
        }
        break;
      case 'crew': crewData=data.active;if(!field.yard){telemetry(crewData,state);desk.locate(crewData);}break;
      case 'preview':
        if(!field.yard&&tab==='bench'&&state)bench.observe(state.team.find(p=>p.id===data.id)?.name,data.part,data.id);
        break;
      case 'notice':notice(data.message,data.tone);break;
    }
  };
  socket.onclose=()=>{
    connected=false;
    desk.close(false);
    crewData=[];
    field.leave();
    bench.cancel();
    bench.invalid=true;
    dialog.close();
    if(stopped)return;
    loading('Связь прервана','Пытаемся вернуться в смену. Проверьте, что сервер запущен.');
    setTimeout(connect,Math.min(5000,700*++retry));
  };
}

function render(){
  const playing=Boolean(field.yard)||state.me.zone!==0;
  $('station').hidden=playing;
  $('field').hidden=!playing;
  if(playing){
    dialog.close();
    field.sync(state);
    return;
  }
  if(field.scene)bench.invalid=true;
  field.leave();
  $('name').textContent=state.me.name;
  $('points').textContent=state.me.progress.points||'';
  $('crew-count').textContent='Смена  '+state.team.length+'/4';
  $('crew-label').textContent=state.team.filter(p=>p.id!==state.me.id).map(p=>p.name+' · '+place(p.zone)).join('    ');
  $('alloy').textContent=rubles(state.balance);
  $('base-level').textContent='База · ур. '+state.baseLevel;
  document.querySelectorAll('nav button').forEach(el=>{
    el.classList.toggle('active',el.dataset.tab===tab);
    el.setAttribute('aria-current',el.dataset.tab===tab?'page':'false');
  });
  document.querySelectorAll('.view').forEach(el=>el.hidden=el.id!==tab);
  if(tab==='rig'){
    editor='rig';
    if($('surface').parentNode!==$('rig-stage'))$('rig-stage').prepend($('surface'));
    armory.view();
  }
  if(tab==='bench'){
    editor='bench';
    if($('surface').parentNode!==$('stage'))$('stage').prepend($('surface'));
    if(!$('modules').children.length)catalog(config,thumbnails(renderer,config.modules));
    benchView(state,bench);bench.draw();
  }
  if(tab==='jobs'){board(state);telemetry(crewData,state);}
  if(tab==='skills')skills(state,config);
  if(dialog.open && ['base','library','crew'].includes(dialogKey))modal(dialogKey);
}

function modal(key,id) {
  const s=state;
  dialogKey=key;
  dialogRevision=editor==='rig'?s.rackRevision:s.revision;
  let title='',body='';
  switch(key) {
    case 'help':
      title='Как играть';
      body=`<p>В оружейной выберите слот или метку на модели. Выберите вариант для примерки. «Применить» меняет общую сборку. «Взять сборку» выдаёт вам личную копию.</p>
      <p>На вкладке «Рюкзак» перетаскивайте снаряжение и соединяйте его стропами. Рюкзак и оружие можно менять независимо.</p>
      <p>Испытайте сборку в тире промзоны № 17. Пустой магазин меняется автоматически. Нажмите R, чтобы сменить его раньше.</p>
      <p>Примите вылазку вместе со сменой. Каждый принявший получит очко, даже если выйдет из игры. В оранжевом кейсе лежат материалы, в синем — комплект снаряжения. Доставьте их к зелёному кругу и нажмите E. Оставайтесь в круге 3 секунды. Попадание прерывает эвакуацию.</p>
      <p>Tab открывает полевой рюкзак. Материалы складываются по восемь. Комплект лежит отдельно. Вещи на земле и аптечки подбираются по F. Соперники в оранжевом получают копию сборки первого игрока в секторе.</p>
      <p>Когда кончится броня, вы начнёте терять здоровье. Нажмите H для лечения. При падении есть 24 секунды на аптечку или помощь напарника по F.</p>
      <p>На карте M ищите синий пульт «П». Нажмите F рядом с ним, чтобы открыть запасной выход «E» для всей смены. Срочный груз отмечен знаком «!». Он занимает две ячейки и даёт 14 материалов при доставке.</p>
      <p>В «Сортировочной» примите контракт и откройте «Пульт». На нём видны напарники и все три линии. Поворачивайте секции от входа к выходу. Запускать линии нужно на месте, во дворе и внутри завода. В одиночку можно настроить каждую прямо на месте.</p>${controls}`;
      break;
    case 'profile':case 'save':{
      const rename=key==='profile';
      title=rename?'Профиль':'Сохранить чертёж';
      body=`<form data-cmd="${rename?'rename':'save'}"><label for="entry">${rename?'Позывной':'Название для общей библиотеки'}</label>
      <input id="entry" autocomplete="off" required maxlength="${rename?16:24}" value="${rename?esc(s.me.name):''}" autofocus>
      <button class="primary" type="submit">Сохранить</button></form>`;
      if(rename)body+=`<p>Выполнено контрактов · ${s.me.progress.wins}<br>Кошелёк · ${rubles(s.me.wallet)}<br>Доход от доставок · ${rubles(s.me.delivered)}</p><small>Профили этого браузера хранятся отдельно для каждого адреса сервера.</small>`+profileButtons();
      break;
    }
    case 'bonds':{
      title='Комплекты снаряжения';
      const name=key=>config.modules.find(m=>m.key===key).name;
      body='<p>Сблизьте предметы из одной пары. В режиме «Связи» линия станет золотистой, и рюкзак получит бонус. Каждая пара срабатывает один раз.</p><div class="dialog-list">'+
        config.pairs.map((pair,i)=>{
          const active=s.bonds.some(b=>b.rule===i);
          return '<div class="row"><div><b>'+name(pair.first)+' + '+name(pair.second)+'</b><br><small>'+pair.effect+'</small></div><div class="fill"></div>'+(active?'<span class="reward">'+icon('check')+'Есть</span>':'<small>Нет связи</small>')+'</div>';
        }).join('')+'</div>'+action('showWires','Показать связи','primary');
      break;
    }
    case 'sample':{
      const m=config.modules.find(item=>item.key===id);
      title=m.name;
      body='<p>'+m.hint+'</p><p>Найдите синий кейс в вылазке «'+m.source+'». Подойдите к нему и вернитесь к выходу с добычей. Предмет и вариант крепления станут доступны всей смене.</p>'+action('find','К вылазкам','primary');
      break;
    }
    case 'crew':
      title='Смена';
      body='<div class="dialog-list">'+s.team.map(p=>`<div class="row"><span class="online"></span><b>${esc(p.name)}</b><div class="fill"></div><span>${place(p.zone)}</span></div>`).join('')+
        '</div><p>Для игры на одном ПК откройте ссылку во второй вкладке. Для игры по локальной сети перезапустите сервер через LAN.cmd и передайте другу ссылку из окна сервера.</p>';
      break;
    case 'base':
      title='База · ур. '+s.baseLevel;
      body=`<p>Касса базы · ${rubles(s.balance)}　Кошелёк · ${rubles(s.me.wallet)}</p><p>Если броня повреждена, через пять секунд без попаданий расходуется один ремнабор. Он восстанавливает до ${s.me.kit.repair+4*s.baseLevel} ед. брони. Запас на вылазку — ${s.me.maxRepairs}. Улучшение прибавит 4 ед. за ремонт всей смене.</p>
        ${action('upgrade',s.baseLevel===5?'Достигнут предел':'Улучшить за '+rubles(s.upgradeCost),'primary',0,s.baseLevel===5||s.balance<s.upgradeCost)}
        <h3>Журнал смены</h3>${s.log.length?s.log.map(l=>'<p>'+esc(l)+'</p>').join(''):'<p>Здесь появятся записи о добыче, чертежах и контрактах.</p>'}`;
      break;
    case 'library':
      title='Общие чертежи';
      body=(s.library.length?'<div class="dialog-list">'+s.library.map(p=>`<div class="row">
        <div><b>${esc(p.title)}</b><br><small>${esc(p.author)} · ${isRig(p.parts)?'Оружейная':'Рюкзак'}</small></div>
        <div class="fill"></div>${action('load','Загрузить','muted-button',p.id)}${action('confirm',icon('trash'),'icon danger',p.id)}</div>`).join('')+'</div>':
        '<p>Здесь хранятся сборки оружия и рюкзаков смены.</p>')+action('save','Сохранить текущую сборку','primary');
      break;
    case 'confirm':
      title='Удалить общий чертёж?';
      body='<p>Снаряжение и общие сборки сохранятся.</p>'+action('removePlan','Удалить чертёж','muted-button danger',id);
      break;
  }
  dialog.innerHTML='<div class="row heading"><h2>'+title+'</h2><button class="icon" data-action="close" aria-label="Закрыть">'+icon('close')+'</button></div>'+body;
  if(!dialog.open)dialog.showModal();
  $('entry')?.select();
}

dialog.addEventListener('submit',e=>{
  e.preventDefault();
  send(e.target.dataset.cmd,{text:$('entry').value.trim(),rev:dialogRevision,modern:editor==='rig'});
  dialog.close();
});
dialog.addEventListener('click',e=>{
  if(e.target!==dialog)return;
  const r=dialog.getBoundingClientRect();
  if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)dialog.close();
});

document.addEventListener('click',e=>{
  const btn=e.target.closest('button');
  if(!btn||btn.disabled)return;
  const {tab:to,action:act,id,key}=btn.dataset;
  if(!act&&!to)return;
  sound.play('ui');
  if(to){tab=to;bench.invalid=true;$('notices').replaceChildren();render();return;}
  switch(act){
    case 'switch':{
      const entry=profiles()[+id];
      if(!entry)break;
      sessionStorage.setItem(store.player,entry.token);
      sessionStorage.setItem(store.guest,'yes');
      location.reload();
      break;
    }
    case 'guest':
      profile='';
      sessionStorage.setItem(store.guest,'yes');
      sessionStorage.removeItem(store.player);
      stopped=false;connect();break;
    case 'retry':stopped=false;connect();break;
    case 'sound':sound.toggle();volumeView();break;
    case 'save':
      if(editor==='rig'&&armory.preview){dialog.close();tab='rig';render();notice('Сначала примените или отмените примерку.');break;}
      modal('save');break;
    case 'bonds':case 'help':case 'profile':case 'library':case 'crew':case 'base':case 'confirm':modal(act,+id);break;
    case 'close':dialog.close();break;
    case 'add':
      if(btn.classList.contains('locked'))modal('sample',key);
      else bench.add(key);
      break;
    case 'find':dialog.close();tab='jobs';render();break;
    case 'console':desk.open(state,crewData,+id);break;
    case 'axis':case 'remove':case 'rotate':case 'depth':case 'undo':bench.adjust(act,+id);break;
    case 'showWires':case 'wires':
      dialog.close();
      bench.wires=act==='showWires'||!bench.wires;
      $('toggle-wires').setAttribute('aria-pressed',String(bench.wires));
      bench.invalid=true;
      break;
    case 'view':bench.resetView();break;
    case 'perk':case 'skill':send(act,{text:id});break;
    case 'load':{
      const plan=state.library.find(p=>p.id===+id);
      if(!plan)break;
      const modern=isRig(plan.parts);
      dialog.close();armory.preview=null;armory.slot=null;
      tab=modern?'rig':'bench';bench.invalid=true;render();
      send(act,{id:+id,modern,rev:modern?state.rackRevision:state.revision});break;
    }
    case 'removePlan':dialog.close();send(act,{id:+id});break;
    case 'deploy':case 'range':
      if(editor==='rig'&&armory.preview){
        tab='rig';render();notice('Примените или отмените примерку.');break;
      }
      if(editor==='rig'?!armory.equipped:!bench.isEquipped){
        const pack=editor==='bench';
        dialog.innerHTML=pack?'<h2>Какой рюкзак взять?</h2><p>Содержимое общего рюкзака отличается от вашего. Оружие останется прежним.</p>':
          '<h2>Какую сборку взять?</h2><p>Оружие в мастерской отличается от вашего. Рюкзак останется прежним.</p>';
        dialog.innerHTML+=action('equipGo',pack?'Взять общий рюкзак':'Взять общую сборку','primary',+id||0)+
          action('keepGo',pack?'Оставить свой рюкзак':'Оставить свою сборку','muted-button',+id||0)+action('close','Отмена','');
        dialogKey='deploy';
        dialogRevision=editor==='rig'?state.rackRevision:state.revision;
        dialog.showModal();
        return;
      }
      send(act,{id:+id||0});break;
    case 'equipGo':case 'keepGo':
      dialog.close();
      send(+id?'deploy':'range',{id:+id,take:act==='equipGo',rev:dialogRevision,modern:editor==='rig'});
      break;
    case 'play':field.play();break;
    case 'return':send('return');break;
    default:send(act,{id:+id||0});
  }
});

addEventListener('keydown',e=>{
  if(!dialog.open&&state?.me.zone===0&&tab==='rig'){
    if(e.code==='Escape')armory.handle(armory.preview?'cancel':'close');
    if(e.code==='KeyZ'&&e.ctrlKey){e.preventDefault();armory.handle('undo');}
    return;
  }
  if(dialog.open||!state||state.me.zone!==0||tab!=='bench'||e.target.tagName==='INPUT')return;
  if(e.code==='Escape'){bench.cancel();bench.select(null);}
  if(e.code==='Delete')bench.adjust('remove');
  if(e.code==='KeyZ'&&e.ctrlKey){e.preventDefault();bench.adjust('undo');}
});
addEventListener('pagehide',()=>{stopped=true;socket?.close();});
addEventListener('pageshow',e=>{if(e.persisted)location.reload();});
document.querySelectorAll('[data-icon]').forEach(node=>node.outerHTML=icon(node.dataset.icon));
function volumeView(){
  const volume=sound.enabled?sound.volume:0;
  $('sound').innerHTML=icon(sound.enabled?'sound':'muted');
  $('sound').setAttribute('aria-pressed',String(sound.enabled));
  $('volume').value=volume;
  $('volume-value').textContent=volume+'%';
}
$('volume').addEventListener('input',e=>{sound.setVolume(+e.target.value);volumeView();});
$('volume').addEventListener('change',()=>sound.play('edit'));
volumeView();

try{
  renderer=new Renderer($('surface'));
  bench=new Bench(renderer,$('stage'),send,notice,()=>selection(bench));
  armory=new Armory(renderer,send,notice);
  field=new Field(renderer,send,notice,(id,line)=>desk.open(state,crewData,id,line));
  desk=new SortingDesk(field,send);
  $('stage').addEventListener('pointerleave',()=>{bench.hover=null;bench.invalid=true;});
  $('surface').addEventListener('webglcontextlost',e=>{
    e.preventDefault();
    loading('Сбой графики','Перезагрузите страницу для восстановления.',action('reload','Перезагрузить','primary'));
    $('loading').querySelector('button').onclick=()=>location.reload();
  });
  connect();
  function animate(now){
    if(field.yard||state?.me.zone)field.draw(now);
    else if(tab==='rig')armory.draw();
    else if(tab==='bench')bench.draw();
    requestAnimationFrame(animate);
  }
  requestAnimationFrame(animate);
}catch(err){
  console.error(err);
  loading('Не удалось запустить игру',err.message);
}
