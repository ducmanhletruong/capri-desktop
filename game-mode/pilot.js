// Runs inside the game renderer. Only the public observation and action format is used.
// One controller per match. Persisted data consists of bounded numbers, never prompts.
function CapriPilot(prior = {}, plan = "adapt") {
  const {hypot, min, max, abs, cos, sin} = Math;
  const clip = (x, lo, hi) => min(hi, max(lo, x));
  const learned = (x,d,l,h) => Number.isFinite(x) ? clip(x,l,h) : d;
  const profile = {
    waves: learned(prior.waves,0,0,1e6), wins: learned(prior.wins,0,0,1e6),
    caution: learned(prior.caution,0.4,0,1), speed: learned(prior.speed,5.6,1,20),
    range: learned(prior.range,2.06,1,3), samples: learned(prior.samples,0,0,1e6)
  };
  let prev, previous, wave=0, damage=0, target, steps=0, loss=0;
  function observe(s) {
    const p=s.player;
    if (prev) {
      const dt=s.time-prev.time, o=prev.player;
      loss+=max(0,o.hp-p.hp);
      damage+=max(0,o.hp-p.hp);
      if (dt>0 && dt<.12 && previous && !p.dashing && !o.dashing && !previous.dodge) {
        const v=hypot(p.x-o.x,p.z-o.z)/dt;
        if (v>1 && v<18 && hypot(previous.moveX,previous.moveZ)>.98) {
          profile.speed=.96*profile.speed+.04*v;
          profile.samples++;
        }
        if (previous.attack && !previous.skill && !o.attackCooldown && p.attackCooldown>0) {
          const victim=prev.enemies.find(e=>e.id===target);
          if (victim && victim.distance>profile.range+victim.radius-.15) {
            const after=s.enemies.find(e=>e.id===target);
            const hit=!after || after.hp<victim.hp;
            profile.range=clip(profile.range+(hit?.012:-.046),1,3);
          }
        }
      }
    }
    if (wave && (s.wave!==wave || s.status==="GAMEOVER")) {
      profile.caution=clip(profile.caution*.70+.30*min(1,damage/(p.maxHp*.28)),0,1);
      profile.waves++; damage=0;
      if (s.result==="VICTORY") profile.wins++;
    }
    wave=s.wave; prev=s; steps++;
  }
  function tick(s) {
    observe(s);
    const p=s.player, es=s.enemies, arena=s.arenaRadius-p.radius;
    const risk=plan==="guard"?1:plan==="rush"?0:profile.caution;
    const range=profile.range, ready=p.stamina>=p.dodgeCost && !p.dodgeCooldown && !p.dashing;
    const inward=hypot(p.x,p.z);
    const best=(list,cost) => {
      let winner, val=Infinity;
      for (const obj of list) { const k=cost(obj); if(k<val) {winner=obj;val=k;} }
      return winner;
    };
    const near=best(es,e=>e.distance-e.radius);
    const foe=best(es,e=>e.distance-e.radius-(e.id===target?.55:0)-(e.recovery>0?.42:0)
      -(e.type==="ranged"?.45:0)-(e.hp<=28?.35:0));
    target=foe?.id;
    const a={moveX:0,moveZ:0,lookAtX:(near||p).x,lookAtZ:(near||p).z,attack:false,dodge:false,skill:false};
    function move(dx,dz) {
      const len=hypot(dx,dz)||1;
      a.moveX=dx/len; a.moveZ=dz/len;
    }
    function done(state,threat=null) {
      previous=a;
      return {action:a,state,threat,target,loss,steps};
    }
    const blast=best(es.filter(e=>e.type==="boss"&&e.isCharging),e=>e.distance-e.attackRadius);
    const radius=blast && blast.attackRadius+p.radius+.23;
    const mob=es.filter(e=>e.distance<=p.skillRadius+e.radius);
    a.skill=!p.skillCooldown && !p.dashing && (mob.length>=3 || (mob.length>=2 && p.hp<50) ||
      (mob.length===1 && near.type==="boss" && near.recovery>0));
    a.attack=!!near && near.distance<=range+near.radius && !p.dashing;
    // Choose an exit accounting for the arena boundary and predicted projectile paths.
    function exit(dx,dz,source,step) {
      let high=-Infinity;
      for(let i=0;i<24;i++) {
        const x=cos(i*Math.PI/12), z=sin(i*Math.PI/12);
        const u=p.x+step*x,v=p.z+step*z,r=hypot(u,v),f=min(1,arena/(r||1));
        let score=(dx*x+dz*z)/(hypot(dx,dz)||1) + (inward-r)*.12 - max(0,r-arena)*1.6;
        if(source) score+=1.65*hypot(u*f-source.x,v*f-source.z);
        if(blast) score-=max(0,radius-hypot(u*f-blast.x,v*f-blast.z))*3;
        for(const e of es) if(e!==source) score-=max(0,2.1-hypot(u*f-e.x,v*f-e.z))*.8;
        if(score>high) {high=score;a.moveX=x;a.moveZ=z;}
      }
    }
    if (blast && blast.distance<radius) {
      const gap=radius-blast.distance;
      const walkBudget=profile.speed*max(0,blast.chargeRemaining-.22);
      a.dodge=ready && (gap>min(1.8,walkBudget) || blast.chargeRemaining<.38);
      exit(p.x-blast.x,p.z-blast.z,blast,a.dodge?3.14:min(2,gap+.4));
      if (a.dodge) a.skill=false;
      return done("BOSS",blast.id);
    }
    const incoming=[];
    for(const b of s.projectiles) {
      const x=p.x-b.x,z=p.z-b.z,v=hypot(b.vx,b.vz);
      if(!v) continue;
      const sec=(x*b.vx+z*b.vz)/(v*v), side=(x*b.vz-z*b.vx)/v;
      if(sec>=0 && sec<.33+risk*.14 && abs(side)<b.radius+p.radius+.16)
        incoming.push({b,sec,side});
    }
    const danger=best(incoming,i=>i.sec);
    const melee=best(es.filter(e=>e.type==="melee"&&e.isCharging&&e.distance<e.attackRadius+.18),e=>e.chargeRemaining);
    if (danger && !p.invulnerable && !a.skill) {
      const {b,sec,side}=danger,sign=side<0?-1:1;
      a.dodge=ready && sec<.19;
      exit(sign*b.vz,-sign*b.vx,null,a.dodge?3.14:1.4);
      return done("ORB",b.id);
    }
    if (melee && !p.invulnerable && !a.skill) {
      a.dodge=ready && melee.chargeRemaining<.19 && melee.distance<1.75;
      exit(p.x-melee.x,p.z-melee.z,melee,a.dodge?3.14:1.3);
      return done("EVADE",melee.id);
    }
    const heal=best(s.items.filter(i=>i.type==="health" && (!blast || hypot(i.x-blast.x,i.z-blast.z)>radius)),i=>i.distance);
    const low=p.hp/p.maxHp<.40+.24*risk;
    let goal=heal && (low || !foe && p.hp<p.maxHp || p.hp<p.maxHp*.75 && heal.distance<2.5) ? heal : foe;
    let state=goal===heal && heal?"HEAL":a.skill?"NOVA":a.attack?"COMBO":foe?"HUNT":"RESET";
    if (!goal) goal={x:0,z:0};
    let dx=goal.x-p.x,dz=goal.z-p.z;
    if(goal===foe && foe && foe.type!=="ranged" && !foe.stun && !foe.recovery && foe.distance<range+foe.radius-.17) {
      dx=-dx;dz=-dz;
    }
    if(hypot(dx,dz)>.11) move(dx,dz);
    if(blast && hypot(p.x+a.moveX*.8-blast.x,p.z+a.moveZ*.8-blast.z)<radius) {
      exit(p.x-blast.x,p.z-blast.z,blast,1);
      state="ZONE";
    }
    return done(state);
  }
  return {tick,observe,profile,setPlan(value){plan=value}};
}
if (typeof module==="object" && module.exports) module.exports=CapriPilot;
