// Temporary game sounds. The renderer and the offline checks use the same mono waveforms.
export const sampleRate=32000;
export const footfalls=['concrete','metal','earth','grass'].flatMap(s=>['a','b'].map(v=>'step-'+s+'-'+v));
const duration={
  'ks-m':.54,'ks-k':.42,'ks-d':.81,cloth:.39,
  hit:.34,burst:.58,step:.24,shift:.34,latch:.24,edit:.21,ui:.06,bad:.38,ok:.25,room:4,
  gate:.95,rollers:.63
};

export function synthesize(name){
  const foot=footfalls.includes(name);
  const sr=sampleRate, seconds=foot?.24:duration[name];
  if(!seconds)throw new Error('Unknown effect: '+name);
  const out=new Float32Array(Math.round(seconds*sr));
  let seed=3819;
  for(const c of name)seed=31*seed+c.charCodeAt(0);
  const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/2147483648-1;};
  const tau=Math.PI*2;
  const filter=hz=>1-Math.exp(-tau*hz/sr);
  // A pair of one-pole filters gives each layer its own band of noise.
  function noise(at,length,amplitude,low,high,decay=6,attack=.00065){
    const from=Math.round(at*sr),n=Math.min(out.length-from,Math.round(length*sr));
    const a=filter(high),b=filter(low);
    let hp=0,lp=0,env=amplitude;
    const fall=Math.exp(-decay/n);
    for(let i=0;i<n;i++){
      lp+=(random()-lp)*a;hp+=(lp-hp)*b;
      out[from+i]+=(lp-hp)*env*Math.min(1,i/(sr*attack));
      env*=fall;
    }
  }
  function ring(at,length,amplitude,hz,drop=0){
    const from=Math.round(at*sr),n=Math.min(out.length-from,Math.round(length*sr));
    let phi=0,env=amplitude;
    const fall=Math.exp(-6/n);
    for(let i=0;i<n;i++){
      phi+=tau*(hz+drop*Math.exp(-10*i/n))/sr;
      out[from+i]+=Math.sin(phi)*env*Math.min(1,i/18);
      env*=fall;
    }
  }
  function click(at,volume){
    noise(at,.028,.56*volume,1300,12300);
    noise(at+.006,.04,.45*volume,340,3500);
    ring(at,.047,.12*volume,1840,53);ring(at+.002,.065,.09*volume,2824);
    ring(at+.007,.054,.11*volume,511);
  }
  const profiles={
    'ks-m':[.124,124,.95,.18],
    'ks-k':[.082,176,.84,.12],
    'ks-d':[.221,82,1.12,.29]
  };
  if(profiles[name]){
    const [tail,bass,level,mix]=profiles[name];
    noise(0,.026,1.12,1250,13800,4,.00018);
    noise(.001,tail,.96*level,290,5400);
    noise(.002,tail*1.35,2.1*level,50,bass*5);
    ring(.001,tail*.76,.23*level,bass,33);
    noise(.003,tail*.91,.84,91,806);
    noise(.022,tail*.92,.57,160,2700);
    click(tail*.54,.42);
    // Short, diffuse indoor reflections, different for each platform.
    for(const [t,g] of [[.031,.54],[.061,.33],[.093,.26],[.151,.12]]){
      noise(t,tail,g*level,160,2600,5,.002);
    }
    noise(.042,seconds-.05,mix*2.9,74,1280,5.5,.018);
    noise(.053,seconds-.06,mix*.69,670,5500,6,.034);
  }else if(name==='room'){
    let low=0,high=0;
    for(let i=0;i<out.length;i++){
      const t=i/sr;
      low+=.032*(random()-low);high+=.17*(random()-high);
      const edge=Math.min(1,t*20,(seconds-t)*20);
      out[i]=(.044*low+.012*high)*edge+.0015*Math.sin(t*tau*92);
    }
    return out;
  }else if(name==='gate'){
    click(.002,.56);
    noise(.014,.617,.32,84,940,.54,.041);
    for(let i=0;i<12;i++){
      const t=.044+i*.049;
      noise(t,.077,.23,325,3420,4,.004);
      ring(t,.117,.037,216+i*3,27);
    }
    noise(.623,.256,.89,41,474);ring(.626,.312,.13,103,23);
    click(.64,.42);
  }else if(name==='rollers'){
    noise(.003,.54,.23,76,794,1.8,.051);
    for(let i=0;i<6;i++){
      const t=.016+i*.082;
      noise(t,.095,.16,220,1378,4,.005);
      ring(t,.093,.027,142+i*7);
    }
    noise(.449,.177,.34,65,652);
  }else if(name==='cloth'){
    noise(0,.177,.33,380,3600,3,.035);
    noise(.092,.223,.48,130,1480,4,.041);
    noise(.104,.182,.067,1750,8400,5,.013);
    click(.218,.39);
  }else if(foot){
    // Soft heel and toe impacts. Surface noise is below the shoe, never a click.
    const side=name.endsWith('-b'), surface=name.split('-')[1];
    const toe=side?.089:.076;
    noise(.002,.159,.39,43,630,5,.009);
    noise(toe,.133,.216,72,970,5,.012);
    if(surface==='metal'){
      ring(.007,.201,.037,side?219:208,12);
      ring(.010,.146,.018,side?406:394,9);
      noise(.012,.139,.109,445,2490,4,.013);
      noise(toe,.09,.078,313,1840,5,.009);
    }else if(surface==='grass'){
      noise(0,.204,.167,304,2580,2.1,.042);
      noise(toe+.021,.135,.117,650,3960,2.8,.031);
      for(let i=0;i<8;i++)noise(.034+.148*Math.abs(random()),.035,.051,780,3290,4,.008);
    }else if(surface==='earth'){
      noise(.004,.184,.324,47,359,3,.019);
      noise(.048,.146,.174,224,1321,3.8,.027);
      for(let i=0;i<6;i++)noise(.029+.093*Math.abs(random()),.048,.075,631,2392,4,.006);
    }else{
      ring(.007,.102,.040,side?116:108,17);
      noise(.014,.107,.099,299,2190,5,.012);
      noise(toe,.129,.124,507,2920,4,.017);
    }
  }else if(name==='step'){
    noise(0,.143,.43,35,670,6,.005);
    ring(.003,.101,.063,93,26);
    noise(.029,.132,.093,550,7500,5,.015);
    noise(.073,.159,.17,100,1720,6,.008);
  }else if(name==='shift'){
    noise(.002,.176,.26,550,7800,4,.032);
    click(.043,.58);noise(.145,.141,.35,195,1730);click(.211,.36);
  }else if(name==='latch'||name==='edit'){
    click(.002,.72);click(name==='edit'? .055:.083,1);
    noise(.057,.138,.72,90,980);ring(.059,.122,.11,175,69);
  }else if(name==='hit'){
    noise(0,.051,.77,490,8500);
    noise(.005,.162,.72,90,1160);
    for(const hz of [267,627,1283])ring(.002,.126,.055,hz);
    noise(.025,.265,.29,110,2900);
  }else if(name==='burst'){
    click(.008,.53);noise(.014,.194,.44,175,2700);
    noise(.137,.224,.89,49,887);
    click(.146,.71);click(.208,.35);click(.259,.19);
    ring(.148,.381,.06,381);noise(.16,.403,.26,81,2100);
  }else if(name==='bad'){
    noise(0,.33,1.14,50,960);ring(.001,.225,.21,89,29);
    noise(.077,.27,.54,68,580);
  }else if(name==='ok'){
    click(0,.42);click(.092,.58);ring(.096,.147,.05,783);
  }else click(0,.265);
  for(let i=0;i<out.length;i++)out[i]=.93*Math.tanh(out[i])*Math.min(1,(out.length-1-i)/90);
  if(foot){
    // Match the reference step's RMS and cap peaks before the separate -12 dB bus.
    const rms=Math.sqrt(out.reduce((s,x)=>s+x*x,0)/out.length);
    const peak=out.reduce((p,x)=>Math.max(p,Math.abs(x)),0);
    const gain=Math.min(.01616/rms,.144/peak);
    for(let i=0;i<out.length;i++)out[i]*=gain;
  }
  return out;
}
