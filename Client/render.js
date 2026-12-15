import { matrix, translate, scale, link, look, perspective, identity } from './math.js';
import { shapes } from './shapes.js';
import { createMaterials } from './materials.js';
import { groupInstances } from './visibility.js';

const vertex = `#version 300 es
layout(location=0) in vec3 position;
layout(location=1) in vec3 normal;
layout(location=2) in mat4 model;
layout(location=6) in vec4 paint;
uniform mat4 vp;
out vec3 world, norm, local;
flat out vec4 surface;
void main(){
  vec4 p=model*vec4(position,1.);
  world=p.xyz;
  local=position;
  mat3 basis=mat3(model);
  norm=normalize(basis*(normal/vec3(dot(basis[0],basis[0]),dot(basis[1],basis[1]),dot(basis[2],basis[2]))));
  surface=paint;
  gl_Position=vp*p;
}`;

const fragment = `#version 300 es
precision highp float;
in vec3 world,norm,local;
flat in vec4 surface;
uniform vec3 eye, fog;
uniform int mode;
uniform bool outdoors;
uniform highp sampler2DShadow depthMap;
uniform sampler2D floorLight, lettering, weather;
uniform vec2 mapSize;
uniform mat4 lightVP;
out vec4 outColor;
float grain(vec2 p){
  return fract(52.982 * fract(dot(p,vec2(.06711056,.00583715))));
}
float shade(vec3 n){
  vec4 q=lightVP*vec4(world,1.);
  vec3 proj=q.xyz/q.w*.5+.5;
  float bias=.00045+.0012*(1.-abs(n.y));
  proj.z-=bias;
  vec2 stepSize=vec2(1./1536.);
  float s=0.;
  for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
    s+=texture(depthMap,proj+vec3(vec2(i,j)*stepSize,0.));
  }
  return mix(.28,1.,s/9.);
}
void main(){
  vec3 n=normalize(norm), v=normalize(eye-world);
  vec3 l=normalize(vec3(-.44,.85,.58));
  vec3 h=normalize(l+v);
  float lighting=mode==0?shade(n):1.;
  float nl=max(0.,dot(n,l))*lighting;
  float nv=clamp(dot(n,v),0.,1.);
  float shine=max(0.,dot(n,h));
  float rim=pow(1.-nv,3.);
  vec3 base=surface.rgb;
  float paint=surface.a;
  float noise=grain(gl_FragCoord.xy)-.5;
  if(paint==14.){
    vec2 p=local.xy*2.;
    float a=atan(p.y,p.x);
    float flame=.49+.17*sin(a*4.+.72*sin(a*3.))+.11*cos(a*7.)+.07*sin(a*13.);
    float r=length(p)/(flame+.075*cos(23.*a)+noise*.16);
    if(r>1.)discard;
    outColor=vec4(mix(vec3(1.,.992,.862),vec3(1.,.457,.114),smoothstep(.41,1.,r+noise*.17)),1.);
    return;
  }
  float side=max(0.,dot(n,normalize(vec3(.45,.6,-.85))));
  vec3 ambient=mix(vec3(.21,.245,.31),vec3(.58,.65,.7),.5+.5*n.y);
  vec3 key=vec3(.89,.84,.73)*nl;
  vec3 edge=vec3(.49,.74,.91)*side;
  vec3 spec=(vec3(.14)*pow(shine,12.)+vec3(.42)*pow(shine,95.))*lighting;
  spec+=vec3(.39,.55,.69)*pow(side,7.)*(.25+rim);
  vec3 color=base*(ambient+key+edge*.35)+spec*(paint==1.?1.:.48);
  color+=vec3(.29,.36,.41)*rim*(.28+side+.28*n.y);
  if(paint>=16.){
    float index=paint-16.;
    vec2 uv=vec2(mod(index,4.),floor(index/4.))+vec2(local.x+.5,.5-local.y);
    float mask=texture(lettering,uv/vec2(4.,32.)).a;
    if(mask<.45)discard;
    color=base*(.79+.18*nl);
  }
  if(paint>=4.&&paint<8.){
    float grainA=grain(floor(vec2(local.x*476.+local.z*253.,local.y*211.-local.z*103.)))-.5;
    float grainB=grain(floor(vec2(local.x*79.+local.z*160.,local.y*90.)))-.5;
    float satin=pow(max(0.,dot(n,normalize(vec3(.65,.66,.28)))),12.);
    color=base*(ambient*.84+key*.94+edge*.28);
    color+=spec*(paint==4. ? .63 : .26)+vec3(.25,.32,.4)*(rim*.47+side*.115);
    color+=vec3(.08,.095,.105)*satin+grainA*.03+grainB*.013;
    if(paint==6.){
      vec2 thread=vec2(local.x+local.z,local.y+local.z)*vec2(109.,133.);
      float fade=1.-smoothstep(.24,1.,max(fwidth(thread.x),fwidth(thread.y)));
      color*=.946+.054*fade*sin(thread.x*6.28)*sin(thread.y*6.28)+.067*grainA;
    }
    if(paint==7.){
      color+=vec3(.17,.33,.41)*pow(abs(dot(n,v)),8.)+vec3(.1,.26,.4)*rim;
    }
  }
  if(mode!=1){
    // Roll off bright highlights on the ceramic shells without clipping their contours.
    vec3 peak=max(color-.76,vec3(0.));
    color=min(color,vec3(.76))+.24*(1.-exp(-peak*4.16));
  }
  if(paint>=2. && paint<3.) color=base*(1.12+.32*nv);
  if(mode==1){
    float d=distance(eye,world);
    if(paint!=2. && paint<16.){
      vec4 floorInfo=texture(floorLight,world.xz/mapSize);
      vec3 illumination=floorInfo.rgb;
      float pool=illumination.g;
      vec2 uv=abs(n.y)>.62?world.xz:vec2(abs(n.x)>.62?world.z:world.x,world.y);
      float stain=texture(weather,uv*.195).r-.5;
      float fleck=texture(weather,uv*.773).r-.5;
      vec3 bounce=vec3(.23,.222,.21)+fog*.19;
      float light=.48+.17*nl+.11*max(0.,dot(n,normalize(vec3(.4,.1,-.8))))+.25*pool;
      vec3 shadeColor=mix(vec3(.76,.795,.847),vec3(1.13,1.072,.933),.4+.42*pool);
      if(paint==3.){
        vec2 grid=uv*.33333;
        vec2 edgeDistance=abs(fract(grid+.5)-.5)/max(fwidth(grid),vec2(.0001));
        float seam=min(edgeDistance.x,edgeDistance.y);
        float scuff=texture(weather,world.xz*vec2(.56,.054)).r;
        color=base*shadeColor*(.73+.26*pool+.29*stain+.18*fleck+.22*scuff);
        color*=mix(.67,1.,smoothstep(0.,1.32,seam));
        color+=vec3(.167,.166,.142)*pool*pow(1.-nv,3.);
        color*=.37+.63*illumination.r;
      }else if(paint>=8.){
        color=base*light*shadeColor;
        if(paint==8.){
          float runs=texture(weather,uv*vec2(.82,.09)).r;
          color*=1.+.39*stain+.16*fleck-.3*max(0.,.61-runs);
        }else if(paint==9.){
          float grain=texture(weather,uv*vec2(.34,3.8)).r;
          color*=.83+.39*grain+.21*stain;
        }else if(paint==10.){
          vec2 b=uv*vec2(2.35,5.75);
          b.x+=.5*mod(floor(b.y),2.);
          vec2 dist=abs(fract(b+.5)-.5);
          float seam=1.-smoothstep(.0,.075,min(dist.y,dist.x*2.35));
          color*=.91+.2*grain(floor(b))+.27*stain+.19*fleck;
          color=mix(color,vec3(.54,.51,.46)*light,.46*seam);
        }else if(paint==11.){
          float stripe=fract(uv.y*6.);
          float grainDetail=(.91+.19*smoothstep(.03,.38,stripe))*(.55+.45*smoothstep(.0,.1,stripe));
          color*=mix(grainDetail,1.027,smoothstep(.07,.55,fwidth(uv.y)*6.))+.27*stain;
        }else if(paint==12.){
          vec2 sq=abs(fract(uv*vec2(2.,2.8)+.5)-.5);
          float mesh=.58+.52*smoothstep(.0,.045,min(sq.x,sq.y));
          vec2 spacing=fwidth(uv)*vec2(2.,2.8);
          color*=mix(mesh,1.046,smoothstep(.05,.42,max(spacing.x,spacing.y)))+.21*stain;
        }else if(paint==13.){
          color=base*(.86+.25*local.y+.22*stain)+.14;
        }else if(paint==15.){
          float moss=texture(weather,uv*.071).r;
          color=base*(.69+.38*stain+.44*fleck+.41*moss+.24*(grain(floor(uv*86.))-.5));
          color*=.62+.38*illumination.r;
        }
      }else if(paint<2.){
        color=base*(bounce+vec3(.426,.398,.384)*nl+.27*pool+.07)+spec*.32+.042*stain;
      }
      color*=.57+.43*smoothstep(0.,.58,world.y);
      if((paint==3.&&n.y>0.)||world.y<.051)color*=1.53;
      color+=fog*.13*exp(-abs(world.y-4.1)*2.);
      if(outdoors){
        float outside=max(floorInfo.a,smoothstep(4.95,5.25,world.y))*smoothstep(-.55,0.,world.y);
        vec3 proj=(lightVP*vec4(world,1.)).xyz*.5+.5;
        proj.z-=.00051+.00089*(1.-nl);
        float sun=texture(depthMap,proj);
        if(any(greaterThan(abs(proj.xy-.5),vec2(.5))))sun=1.;
        vec3 skylight=vec3(.69,.77,.89)+vec3(.67,.58,.41)*sun;
        if(paint==13.)skylight=mix(skylight,vec3(.97),.65);
        color*=mix(vec3(1.),skylight,outside);
        color+=vec3(.031,.041,.046)*outside*max(0.,n.y);
      }
    }
    if(outdoors){
      float tunnel=1.-smoothstep(-1.6,0.,min(eye.y,world.y));
      color=mix(color,mix(vec3(.75,.793,.806),vec3(.21,.23,.235),tunnel),1.-exp(-d*d*mix(.000134,.0006,tunnel)));
    }
    else color=mix(color,fog,.69*(1.-exp(-d*d*.00089)));
  }
  color+=noise*.021;
  outColor=vec4(color,1.);
}`;

const screenVert = `#version 300 es
out vec2 uv;
void main(){
  vec2 p=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));
  uv=p;
  gl_Position=vec4(p*2.-1.,0.,1.);
}`;
const skyFrag = `#version 300 es
precision highp float;
in vec2 uv;
uniform vec3 forward, rightAxis, upAxis;
uniform sampler2D clouds;
out vec4 outColor;
void main(){
  vec2 ndc=uv*2.-1.;
  vec3 ray=normalize(forward+rightAxis*ndc.x+upAxis*ndc.y);
  float h=max(.0,ray.y);
  vec3 sky=mix(vec3(.855,.86,.801),vec3(.275,.514,.73),smoothstep(.0,.72,h));
  vec2 cloud=ray.xz/(h+.11)*.082;
  float noise=textureLod(clouds,cloud,2.7).r*.74+textureLod(clouds,cloud*2.7,1.5).r*.26;
  float amount=smoothstep(.453,.664,noise)*smoothstep(.06,.26,h);
  sky=mix(sky,mix(vec3(.696,.727,.749),vec3(.99,.961,.91),noise),amount*.9);
  float sun=max(0.,dot(ray,normalize(vec3(-.44,.85,.58))));
  sky+=vec3(.24,.193,.094)*pow(sun,9.)+vec3(.81,.8,.58)*smoothstep(.99969,.99992,sun);
  outColor=vec4(sky,1.);
}`;

const screenFrag = `#version 300 es
precision highp float;
in vec2 uv;
out vec4 outColor;
void main(){
  vec2 p=(uv-.5)*vec2(1.,.83);
  float center=exp(-dot(p,p)*9.);
  float light=exp(-dot(p+vec2(.12,-.14),p+vec2(.12,-.14))*10.);
  float noise=fract(52.982*fract(dot(gl_FragCoord.xy,vec2(.06711056,.00583715))))-.5;
    vec3 color=vec3(.076,.082,.073)+vec3(.078,.087,.07)*center+vec3(.111,.111,.096)*light;
    float weave=sin(gl_FragCoord.x*1.52)*cos(gl_FragCoord.y*1.5);
    outColor=vec4(color+noise*.023+weave*.007,1.);
}`;

function program(gl, vs, fs) {
  function shader(type, source) {
    const s=gl.createShader(type);
    gl.shaderSource(s,source);
    gl.compileShader(s);
    if(!gl.getShaderParameter(s,gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(s));
    return s;
  }
  const prog=gl.createProgram();
  gl.attachShader(prog,shader(gl.VERTEX_SHADER,vs));
  gl.attachShader(prog,shader(gl.FRAGMENT_SHADER,fs));
  gl.linkProgram(prog);
  if(!gl.getProgramParameter(prog,gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(prog));
  return prog;
}

const palette=new Map();
export function rgb(hex) {
  if(!palette.has(hex)){
    const c=parseInt(hex,16);
    palette.set(hex,[(c>>16)/255,(c>>8&255)/255,(c&255)/255]);
  }
  return palette.get(hex);
}

export class Batch {
  data={};
  root=identity;
  part(shape,transform,color,material=0) {
    (this.data[shape]??=[]).push(...(this.root===identity?transform:matrix(this.root,transform)),...rgb(color),material);
  }
  at(shape,x,y,z,w,h,d,color,material=0,rot=null) {
    const t=translate(x,y,z), s=scale(w,h,d);
    this.part(shape,rot?matrix(t,rot,s):matrix(t,s),color,material);
  }
  bar(a,b,width,color,material=0,shape='block') {
    this.part(shape,link(a,b,width),color,material);
  }
  group(transform,draw) {
    const prev=this.root;
    this.root=matrix(prev,transform);
    draw();
    this.root=prev;
  }
}

export class Renderer {
  constructor(canvas) {
    const gl=canvas.getContext('webgl2',{alpha:false,antialias:true,powerPreference:'high-performance'});
    if(!gl) throw Error('Для игры нужен WebGL 2. Включите аппаратное ускорение в браузере или откройте игру в Edge.');
    this.canvas=canvas;
    this.gl=gl;
    this.main=program(gl,vertex,fragment);
    this.sky=program(gl,screenVert,screenFrag);
    this.daylight=program(gl,screenVert,skyFrag);
    gl.useProgram(this.daylight);
    gl.uniform1i(gl.getUniformLocation(this.daylight,'clouds'),3);
    this.depth=program(gl,vertex,'#version 300 es\nprecision highp float;void main(){}');
    this.mesh={};
    this.staticMesh={};
    for(const [name,data] of Object.entries(shapes())){
      const positions=gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER,positions);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(data),gl.STATIC_DRAW);
      this.mesh[name]=this.createMesh(positions,data.length/6);
      this.staticMesh[name]=this.createMesh(positions,data.length/6);
    }
    this.light=gl.createTexture();
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D,this.light);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,1,1,0,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array([255,0,0,255]));
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
    gl.useProgram(this.main);
    gl.uniform1i(gl.getUniformLocation(this.main,'floorLight'),1);
    createMaterials(gl,this.main);
    gl.activeTexture(gl.TEXTURE0);
    this.setupShadow();
  }

  createMesh(positions,count){
      const gl=this.gl;
      const vao=gl.createVertexArray();
      gl.bindVertexArray(vao);
      gl.bindBuffer(gl.ARRAY_BUFFER,positions);
      for(let i=0;i<2;i++){
        gl.enableVertexAttribArray(i);
        gl.vertexAttribPointer(i,3,gl.FLOAT,false,24,i*12);
      }
      const instances=gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER,instances);
      for(let i=0;i<5;i++){
        gl.enableVertexAttribArray(i+2);
        gl.vertexAttribPointer(i+2,4,gl.FLOAT,false,80,i*16);
        gl.vertexAttribDivisor(i+2,1);
      }
      gl.bindVertexArray(null);
      return {vao,instances,count,positions};
  }

  uploadScene(batch,map,light){
    const gl=this.gl;
    this.visible=null;
    this.outdoors=map.bays.length>0||map.goal==='yard';
    const cx=map.width/2,cz=map.depth/2,span=map.district?100:56,k=map.district?1.62:1;
    this.sunVP=matrix([1/span,0,0,0,0,1/span,0,0,0,0,-1/(100*k),0,0,0,-1,1],
      look([cx-44*k,85*k,cz+58*k],[cx,0,cz]));
    if(batch.terrain){
      const land=this.staticMesh.land;
      gl.bindBuffer(gl.ARRAY_BUFFER,land.positions);
      gl.bufferData(gl.ARRAY_BUFFER,batch.terrain,gl.STATIC_DRAW);
      land.count=batch.terrain.length/6;
    }
    if(this.outdoors){
      gl.bindFramebuffer(gl.FRAMEBUFFER,this.fbo);
      gl.viewport(0,0,1536,1536);
      gl.enable(gl.DEPTH_TEST);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      gl.useProgram(this.depth);
      gl.uniformMatrix4fv(gl.getUniformLocation(this.depth,'vp'),false,this.sunVP);
    }
    for(const [name,mesh] of Object.entries(this.staticMesh)){
      const data=batch.data[name];
      mesh.groups=null;
      mesh.buffer=null;
      mesh.amount=data?data.length/20:0;
      if(!data)continue;
      gl.bindBuffer(gl.ARRAY_BUFFER,mesh.instances);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(data),gl.STATIC_DRAW);
      if(this.outdoors){
        // One directional shadow pass for the whole site, including rooms behind closed doors.
        gl.bindVertexArray(mesh.vao);
        gl.drawArraysInstanced(gl.TRIANGLES,0,mesh.count,mesh.amount);
        mesh.groups=groupInstances(data,map);
        mesh.buffer=new Float32Array(data.length);
      }
    }
    gl.bindVertexArray(null);gl.bindFramebuffer(gl.FRAMEBUFFER,null);
    gl.activeTexture(gl.TEXTURE1);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,light.size,light.size,0,gl.RGBA,gl.UNSIGNED_BYTE,light.pixels);
    gl.activeTexture(gl.TEXTURE0);
    gl.useProgram(this.main);
    gl.uniform2f(gl.getUniformLocation(this.main,'mapSize'),map.width,map.depth);
  }

  showRooms(mask){
    if(this.visible===mask)return;
    this.visible=mask;
    const gl=this.gl;
    for(const mesh of Object.values(this.staticMesh)){
      if(!mesh.groups)continue;
      let n=0;
      for(const group of mesh.groups)if(group.mask&mask){
        mesh.buffer.set(group.rows,n);
        n+=group.rows.length;
      }
      mesh.amount=n/20;
      if(!n)continue;
      gl.bindBuffer(gl.ARRAY_BUFFER,mesh.instances);
      gl.bufferData(gl.ARRAY_BUFFER,mesh.buffer,gl.DYNAMIC_DRAW,0,n);
    }
  }

  setupShadow(){
    const gl=this.gl;
    this.shadow=gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D,this.shadow);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.DEPTH_COMPONENT24,1536,1536,0,gl.DEPTH_COMPONENT,gl.UNSIGNED_INT,null);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_COMPARE_MODE,gl.COMPARE_REF_TO_TEXTURE);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
    this.fbo=gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER,this.fbo);
    gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,this.shadow,0);
    gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE);
    gl.bindFramebuffer(gl.FRAMEBUFFER,null);
    this.lightVP=matrix(perspective(1.02,1,6,24),look([-5.28,10.2,6.96],[0,0,0]));
    gl.enable(gl.CULL_FACE);
  }

  resize(w,h,dpr=Math.min(devicePixelRatio,1.6)) {
    const width=Math.max(1,Math.round(w*dpr)), height=Math.max(1,Math.round(h*dpr));
    if(this.canvas.width!==width||this.canvas.height!==height){
      this.canvas.width=width;
      this.canvas.height=height;
    }
  }

  draw(batch,vp,eye,mode=0,fog='213c48') {
    const gl=this.gl, main=this.main;
    for(const [name,values] of Object.entries(batch.data)){
      gl.bindBuffer(gl.ARRAY_BUFFER,this.mesh[name].instances);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(values),gl.DYNAMIC_DRAW);
    }
    const render=(prog,view)=>{
      gl.uniformMatrix4fv(gl.getUniformLocation(prog,'vp'),false,view);
      if(mode===1)for(const mesh of Object.values(this.staticMesh)){
        if(!mesh.amount)continue;
        gl.bindVertexArray(mesh.vao);
        gl.drawArraysInstanced(gl.TRIANGLES,0,mesh.count,mesh.amount);
      }
      for(const [name,values] of Object.entries(batch.data)){
        const mesh=this.mesh[name];
        gl.bindVertexArray(mesh.vao);
        gl.drawArraysInstanced(gl.TRIANGLES,0,mesh.count,values.length/20);
      }
      gl.bindVertexArray(null);
    };
    gl.enable(gl.DEPTH_TEST);
    if(mode===0){
      gl.bindFramebuffer(gl.FRAMEBUFFER,this.fbo);
      gl.viewport(0,0,1536,1536);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      gl.useProgram(this.depth);
      render(this.depth,this.lightVP);
      gl.bindFramebuffer(gl.FRAMEBUFFER,null);
    }
    gl.viewport(0,0,this.canvas.width,this.canvas.height);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    if(mode===0){
      gl.disable(gl.DEPTH_TEST);
      gl.useProgram(this.sky);
      gl.drawArrays(gl.TRIANGLES,0,3);
      gl.enable(gl.DEPTH_TEST);
    }else if(mode===1&&this.outdoors){
      gl.disable(gl.DEPTH_TEST);
      gl.useProgram(this.daylight);
      for(const [name,i] of [['forward',3],['rightAxis',0],['upAxis',1]]){
        const scale=vp[i]**2+vp[i+4]**2+vp[i+8]**2;
        gl.uniform3f(gl.getUniformLocation(this.daylight,name),vp[i]/scale,vp[i+4]/scale,vp[i+8]/scale);
      }
      gl.drawArrays(gl.TRIANGLES,0,3);
      gl.enable(gl.DEPTH_TEST);
    }else if(mode===1||mode===3){
      gl.clearColor(...rgb(fog),1);
      gl.clear(gl.COLOR_BUFFER_BIT);
    }
    gl.useProgram(main);
    gl.uniform3fv(gl.getUniformLocation(main,'eye'),eye);
    gl.uniform3fv(gl.getUniformLocation(main,'fog'),rgb(fog));
    gl.uniform1i(gl.getUniformLocation(main,'mode'),mode);
    gl.uniform1i(gl.getUniformLocation(main,'outdoors'),this.outdoors?1:0);
    gl.uniformMatrix4fv(gl.getUniformLocation(main,'lightVP'),false,mode===1&&this.outdoors?this.sunVP:this.lightVP);
    render(main,vp);
  }
}
