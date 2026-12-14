// Lightweight imitation for trusted, self-contained canvas games. The browser
// origin is tied to the file hash. Never listens outside the current game.
function canvasTutor(send) {
  const codes=["KeyW","KeyA","KeyS","KeyD","ArrowLeft","ArrowRight","ArrowUp","ArrowDown","Space","KeyJ","KeyE"];
  const keys=["w","a","s","d","ArrowLeft","ArrowRight","ArrowUp","ArrowDown"," ","j","e"];
  const store="capri.visual.v1",w=20,h=12,capacity=800;
  let mode="", memory=[], held=0, output=0, pointer=null, last=0, lastUI=0, index=0;
  let screen, raf, mouseDown=false, aim=null;
  const small=document.createElement("canvas");
  small.width=w; small.height=h;
  const ctx=small.getContext("2d",{willReadFrequently:true});
  function choose(){
    const list=Array.from(document.querySelectorAll("canvas")).filter(c=>c.clientWidth>10 && c.clientHeight>10);
    return list.sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];
  }
  function feature(){
    ctx.drawImage(screen,0,0,w,h);
    const px=ctx.getImageData(0,0,w,h).data;
    const vec=new Uint8Array(w*h);
    for(let i=0,j=0;i<px.length;i+=4,j++)
      vec[j]=(px[i]&224)|((px[i+1]>>3)&28)|(px[i+2]>>6);
    return vec;
  }
  function match(vec){
    let best=Infinity, selected=null;
    for(const entry of memory){
      // Prefer the demonstrated key over the short human reaction gap for
      // otherwise indistinguishable frames. A distinct neutral frame still wins.
      let diff=entry.k===0 && !entry.p?6:0;
      for(let j=0;j<vec.length && diff<best;j++){
        const a=vec[j],b=entry.v[j];
        if(a!==b)diff+=Math.abs((a>>5)-(b>>5))+Math.abs(((a>>2)&7)-((b>>2)&7))+2*Math.abs((a&3)-(b&3));
      }
      if(diff<best){best=diff;selected=entry;}
    }
    return {entry:selected,similarity:Math.max(0,1-best/(w*h*5))};
  }
  function mouse(type,p){
    const rect=screen.getBoundingClientRect();
    screen.dispatchEvent(new MouseEvent(type,{bubbles:true,cancelable:true,clientX:rect.left+p[0]*rect.width,
      clientY:rect.top+p[1]*rect.height,buttons:p[2]?1:0,button:0,view:window}));
  }
  function apply(next,p){
    for(let i=0;i<codes.length;i++)if((next^output)&(1<<i)){
      const down=Boolean(next&(1<<i));
      screen.dispatchEvent(new KeyboardEvent(down?"keydown":"keyup",{code:codes[i],key:keys[i],bubbles:true,cancelable:true}));
    }
    output=next;
    if(p)mouse("mousemove",p);
    const down=Boolean(p && p[2]);
    if(down!==mouseDown)mouse(down?"mousedown":"mouseup",p||[aim[0],aim[1],false]);
    mouseDown=down;aim=p;
  }
  function save(){
    const out=memory.map(({v,k,p})=>[btoa(String.fromCharCode(...v)),k,p]);
    localStorage.setItem(store,JSON.stringify(out));
  }
  try{
    const rows=JSON.parse(localStorage.getItem(store)||"[]");
    for(const [v,k,p] of rows.slice(-capacity))if(typeof v==="string" && v.length===320 &&
      Number.isInteger(k) && k>=0 && k<2048 && (!p || (Array.isArray(p)&&p.length===3&&p[0]>=0&&p[0]<=1&&p[1]>=0&&p[1]<=1)))
        memory.push({v:Uint8Array.from(atob(v),c=>c.charCodeAt(0)),k,p});
  }catch(_){memory=[];}
  function stop(reason="Đã dừng"){
    cancelAnimationFrame(raf);
    if(mode==="teach"){
      try {save();reason="Đã lưu "+memory.length+" mẫu";} catch(_){reason="Không lưu được hồ sơ";}
    }
    if(mode==="play")apply(0,null);
    held=0;pointer=null;mode="";send("stopped",{reason});
  }
  function tick(t){
    if(!mode)return;
    try{
      if(!screen.isConnected || document.hidden){stop();return;}
      if(t-last>=32){
        const start=performance.now(),v=feature();
        let similarity=1;
        if(mode==="teach"){
          const sample={v,k:held,p:pointer};
          if(memory.length<capacity)memory.push(sample);else memory[index++%capacity]=sample;
        }else{
          const m=match(v);similarity=m.similarity;
          const e=similarity>=.87?m.entry:null;
          apply(e?e.k:0,e?e.p:null);
        }
        last=t;
        if(t-lastUI>=180 || !lastUI){
          lastUI=t;send("vision",{teaching:mode==="teach",count:memory.length,confidence:Math.round(100*similarity),
            uncertain:similarity<.87,ms:performance.now()-start});
        }
      }
      raf=requestAnimationFrame(tick);
    }catch(e){stop();send("error",{message:"Không đọc được canvas của trò chơi này."});}
  }
  function key(e){
    if(!mode || !e.isTrusted)return;
    if(e.code==="Escape"){stop();return;}
    const i=codes.indexOf(e.code);
    if(i<0)return;
    if(mode==="play"){stop("Bạn điều khiển");return;}
    if(e.type==="keydown")held|=1<<i;else held&=~(1<<i);
  }
  for(const k of ["keydown","keyup"])window.addEventListener(k,key,true);
  for(const k of ["mousemove","mousedown","mouseup"])window.addEventListener(k,e=>{
    if(!e.isTrusted || !mode)return;
    if(mode==="play" && e.type==="mousedown"){stop("Bạn điều khiển");return;}
    if(mode!=="teach" || (e.target!==screen && e.type!=="mouseup"))return;
    const r=screen.getBoundingClientRect(),clamp=x=>Math.max(0,Math.min(x,1));
    pointer=[clamp((e.clientX-r.left)/r.width),clamp((e.clientY-r.top)/r.height),Boolean(e.buttons&1)];
  },true);
  document.addEventListener("visibilitychange",()=>{if(document.hidden && mode)stop();});
  window.addEventListener("blur",()=>{held=0;pointer=null;});
  chrome.webview.addEventListener("message",({data})=>{
    if(data.op==="stop")return stop();
    if(data.op==="forget" && !mode){memory=[];localStorage.removeItem(store);return;}
    if(!["teach","start"].includes(data.op)||mode)return;
    screen=choose();
    if(!screen)return send("error",{message:"Cần game có canvas hoặc gameAPI."});
    if(data.op==="start" && memory.length<12)return send("error",{message:"Hãy chơi mẫu trước."});
    mode=data.op==="teach"?"teach":"play";lastUI=last=0;raf=requestAnimationFrame(tick);
  });
  send("ready",{vision:true,count:memory.length});
}
