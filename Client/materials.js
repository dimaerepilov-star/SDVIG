// All lettering is rendered locally into a single atlas. Only the ink is drawn.
const words=['01','02','03','04','05','06','07','08','09','17','ТИР  /  17','ВЫХОД',
  'СКЛАД','ЦЕХ','СЕКТОР','ПРИЁМКА','№ 17','СДВИГ','ПРОМЗОНА','ХРУПКО','М  ·  17','К  ·  04','ПР  ·  Д','СТАРТ',
  'МАТЕРИАЛЫ','ИНВЕНТАРЬ','ГРУЗ','ЛИНИЯ  1','ЛИНИЯ  2','ДОСТАВКА','ЛИНИЯ  3','Б',
  '10','11','12','13','14','15','16','ВОРОТА','ПУСК','ОБХОД','НАСОСНАЯ','СБОРКА','ДИСПЕТЧЕРСКАЯ',
  'СОРТИРОВКА','ВЫДАЧА','ПРОЕЗД','ПОСТ','СКЛАД  /  17','МАСТЕРСКАЯ','ГРУЗ  /  2 Т','ПЛАН','ЦЕХ  /  17',
  'ЗАПАД','ВОСТОК','ТУПИК','ЗАВОД','ЛИТЕЙНАЯ','СБОРОЧНЫЙ','ОТГРУЗКА','ПРОХОДНАЯ','ВХОД','КПП',
  'ДЕПО','ПОДВАЛ','НА КРЫШУ','ЭТАЖ  2','МОСТ','ГАЛЕРЕЯ','К ЗАВОДУ','ПОДЪЁМ','К ВЫХОДУ',
  'ПУТЬ  1','ПУТЬ  2','К  НАСОСНОЙ','ПЕРЕХОД','ЯРУС  2','ВОДА','ЗАПАС','ПРОХОД','СПУСК','ЗАКРЫТО','СРОЧНЫЙ ГРУЗ','ПЛОЩАДКА','ПУЛЬТ КПП','ЛИНИЯ'];
export const ink=word=>16+words.indexOf(word);
export function createMaterials(gl,program){
  function tile(id,name){
    gl.activeTexture(gl.TEXTURE0+id);
    gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());
    gl.uniform1i(gl.getUniformLocation(program,name),id);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR_MIPMAP_LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
  }
  tile(2,'lettering');
  const sheet=document.createElement('canvas');
  sheet.width=2048;sheet.height=4096;
  const c=sheet.getContext('2d');
  c.font='900 126px Arial, sans-serif';
  c.fillStyle='#fff';
  for(let i=0;i<words.length;i++){
    const word=words[i],m=c.measureText(word);
    c.save();
    c.translate(i%4*512+19,Math.floor(i/4)*128+11);
    c.scale(474/m.width,106/(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent));
    c.fillText(word,0,m.actualBoundingBoxAscent);
    c.restore();
  }
  gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,sheet);
  gl.generateMipmap(gl.TEXTURE_2D);

  // Seamless noise at several scales for stained concrete, paint and wood.
  tile(3,'weather');
  const n=512,values=new Float32Array(n*n),pixels=new Uint8Array(n*n);
  let seed=812;
  const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296-.5;};
  for(let cells=4;cells<=n;cells*=2){
    const noise=Float32Array.from({length:cells*cells},random);
    for(let i=0;i<n;i++){
      const y=i*cells/n,p=Math.floor(y)*cells,q=(p+cells)%(cells*cells),v=y%1;
      for(let j=0;j<n;j++){
        const x=j*cells/n,a=Math.floor(x),b=(a+1)%cells,u=x%1;
        values[i*n+j]+=((noise[p+a]*(1-u)+noise[p+b]*u)*(1-v)+(noise[q+a]*(1-u)+noise[q+b]*u)*v)*.19;
      }
    }
  }
  for(let i=0;i<pixels.length;i++)pixels[i]=Math.max(0,Math.min(255,(values[i]+.5)*255));
  gl.texImage2D(gl.TEXTURE_2D,0,gl.R8,n,n,0,gl.RED,gl.UNSIGNED_BYTE,pixels);
  gl.generateMipmap(gl.TEXTURE_2D);
}
