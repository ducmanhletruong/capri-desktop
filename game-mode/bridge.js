// Loaded once by the isolated WebView2 host. No OS input, sockets or desktop capture.
(function () {
  "use strict";
  const send = (type,data={})=>chrome.webview.postMessage({type,...data});
  const api=window.gameAPI, now=()=>performance.now(), errors=[];
  window.addEventListener("error",e=>errors.push(String(e.message).slice(0,160)));
  window.addEventListener("unhandledrejection",e=>errors.push(String(e.reason).slice(0,160)));
  if (!api || !["getState","startGame","sendAction"].every(k=>typeof api[k]==="function")) {
    canvasTutor(send); return;
  }
  const schema=s=>s && s.player && Number.isFinite(s.arenaRadius) && s.arenaRadius>0 &&
    ["hp","maxHp","x","z","radius","stamina","dodgeCost","dodgeCooldown","attackCooldown","skillCooldown","skillRadius"]
    .every(k=>Number.isFinite(s.player[k])) && ["enemies","items","projectiles"].every(k=>Array.isArray(s[k])) &&
    Number.isFinite(s.time) && Number.isFinite(s.wave);
  let running=false, brain, saved={}, strategy="adapt", run, last, lastUI, prevAt, watched, previousId;
  let pendingFrame, event, previousWave, generation=0;
  const pair=(v)=>Math.round(v*100)/100;
  function stats(values) {
    const a=values.slice().sort((x,y)=>x-y), n=a.length;
    const q=p=>n?pair(a[Math.ceil(n*p)-1]):null;
    return {n,p50:q(.5),p95:q(.95),max:q(1),over:a.filter(x=>x>=150).length};
  }
  function stop(reason,release=true) {
    if (!running) return;
    running=false; generation++;
    if(release)api.sendAction({});
    send("stopped",{reason});
  }
  function fail(err) {
    try {stop("error");}catch(_){}
    send("error",{message:String(err).slice(0,170)});
  }
  // An event is a new prioritized danger (keyed by hazard and ID), not every frame
  // spent in the same danger. Acknowledgement requires an observed game state change.
  function acknowledge(s,t) {
    if (!event) return;
    const p=s.player, o=event.origin, a=event.a;
    const distance=(p.x-o.x)*a.moveX+(p.z-o.z)*a.moveZ;
    const dodge=a.dodge && p.dodgeCooldown>o.dodgeCooldown && p.invulnerable;
    const skill=a.skill && p.skillCooldown>o.skillCooldown;
    if (dodge || skill || distance>.012) {
      run.events.push({kind:event.kind,id:event.id,wave:event.wave,at:pair(event.time),
        input:pair(event.sent-event.t),observed:pair(t-event.t),upper:pair(t-event.before),
        proof:dodge?"dash":skill?"skill":"motion"});
      event=null;
    } else if(t-event.t>250 || s.status==="GAMEOVER") {
      run.unconfirmed.push({kind:event.kind,id:event.id,at:pair(event.time)}); event=null;
    }
  }
  function finish(s,t) {
    running=false;
    brain.observe(s);
    saved=brain.profile;
    const metrics={elapsedMs:pair(t-run.started),gameSeconds:pair(s.time),score:s.score,wave:s.wave,
      cleared:s.wavesCleared,kills:s.kills,hp:s.player.hp,damage:s.damageDealt,result:s.result,
      strategy,autoEver:run.autoEver,rejected:run.rejected,errors:errors.slice(0,12),
      decisionMs:stats(run.cost),nextStepMs:stats(run.frames),threatMs:stats(run.events.map(e=>e.observed)),
      conservativeMs:stats(run.events.map(e=>e.upper)),bossMs:stats(run.events.filter(e=>e.kind==="BOSS").map(e=>e.observed)),
      unconfirmed:run.unconfirmed,events:run.events,initial:run.initial,profile:saved};
    metrics.pass=metrics.result==="VICTORY" && !metrics.autoEver && !metrics.errors.length && !metrics.rejected &&
      !metrics.unconfirmed.length && metrics.bossMs.n>0 && metrics.threatMs.n>=5 && metrics.threatMs.max<150 &&
      metrics.nextStepMs.p95<150;
    send("result",metrics);
  }
  function frame(id) {
    if (!running || generation!==id) return;
    try {
      const t=now(), s=api.getState();
      if(s.ai?.enabled) {run.autoEver=true;stop("Bot của game đang bật",false);return;}
      if(s.paused || s.status==="MENU") {stop("Game tạm dừng");return;}
      if(!schema(s)) throw Error("Cấu trúc trạng thái không tương thích với Arena v1.");
      if(last && last.time===s.time && s.status==="PLAYING") {requestAnimationFrame(()=>frame(id));return;}
      if(pendingFrame && s.time>pendingFrame.gameTime) run.frames.push(t-pendingFrame.at);
      acknowledge(s,t);
      if(s.status==="GAMEOVER") {finish(s,t); return;}
      const d=brain.tick(s);
      if(!api.sendAction(d.action)) {run.rejected++;throw Error("Game từ chối lệnh.");}
      const sent=now(); run.cost.push(sent-t);
      pendingFrame={at:t,gameTime:s.time};
      const key=d.threat==null?null:d.state+":"+d.threat;
      if(key && previousId!==key) {
        if(event) run.unconfirmed.push({kind:event.kind,id:event.id,at:pair(event.time)});
        event={kind:d.state,id:d.threat,t,sent,before:prevAt,origin:s.player,a:d.action,time:s.time,wave:s.wave};
      }
      previousId=key;
      if(t-lastUI>350 || previousWave!==s.wave || watched!==d.state && t-lastUI>100) {
        const n=run.events.length;
        send("live",{wave:s.wave,hp:s.player.hp,kills:s.kills,state:d.state,target:d.target||0,events:n,
          lastMs:n?run.events[n-1].observed:-1,learned:brain.profile.waves,mode:strategy,loss:d.loss});
        lastUI=t; watched=d.state;
      }
      previousWave=s.wave; prevAt=t; last=s;
      requestAnimationFrame(()=>frame(id));
    } catch(e) {fail(e);}
  }
  function start() {
    if(running) return;
    let s=api.getState();
    if(s.status!=="PLAYING") {api.startGame();s=api.getState();}
    if(s.status!=="PLAYING" || s.paused) throw Error("Hãy tiếp tục trận đấu trước.");
    if(s.ai?.enabled) api.setAutoPlay(false);
    if(!schema(api.getState())) throw Error("Cần gameAPI tương thích Arena v1.");
    running=true; brain=CapriPilot(saved,strategy);
    run={started:now(),frames:[],cost:[],events:[],unconfirmed:[],autoEver:false,rejected:0,initial:{...brain.profile}};
    last=pendingFrame=previousId=event=watched=null;
    prevAt=run.started;lastUI=previousWave=-1;
    frame(++generation);
  }
  document.addEventListener("keydown",e=>{
    if(running && ["Escape","KeyP","KeyA","KeyD","KeyS","KeyW","Space","KeyE"].includes(e.code)) stop("Điều khiển tay");
  },true);
  document.addEventListener("visibilitychange",()=>{if(document.hidden)stop("Cửa sổ bị ẩn");});
  chrome.webview.addEventListener("message",({data})=>{
    try {
      switch(data.op) {
        case "init": saved=data.profile||{}; strategy=data.plan||"adapt"; if(data.start) start(); break;
        case "start": start(); break;
        case "stop": stop("Bạn điều khiển"); break;
        case "plan": strategy=data.plan; if(brain) brain.setPlan(strategy); break;
        case "forget": if(!running) saved={}; break;
      }
    } catch(e){fail(e);}
  });
  send("ready");
})();
