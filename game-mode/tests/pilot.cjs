const assert=require("node:assert/strict");
const Pilot=require("../pilot.js");
function fixture() {
  const player={x:9,z:0,stamina:90,hp:100,maxHp:100,skillRadius:4.7,skillCooldown:0,dodgeCooldown:0,
    dodgeCost:28,radius:.44,attackCooldown:0};
  const enemy={type:"melee",id:1,radius:.5,hp:32,x:7,z:0,distance:2,attackRadius:2};
  return {time:0,wave:1,arenaRadius:12,status:"PLAYING",player,enemies:[enemy],items:[],projectiles:[]};
}
let s=fixture();
assert(Pilot().tick(s).action.attack);
s.enemies[0]={...s.enemies[0],type:"boss",attackRadius:4.45,isCharging:true,chargeRemaining:1.2};
const evasion=Pilot().tick(s);
assert.equal(evasion.state,"BOSS");
assert(evasion.action.dodge);
assert(7<9+evasion.action.moveX*3.1);
s=fixture();
s.projectiles=[{x:9,z:-1.2,vz:8,vx:0,id:2,radius:.24}];
assert.equal(Pilot().tick(s).state,"ORB");
s=fixture();s.player.hp=35;s.items=[{x:7,z:4,type:"health",distance:4.47}];
assert.equal(Pilot().tick(s).state,"HEAL");
s=fixture(); s.enemies.push({...s.enemies[0],id:2},{...s.enemies[0],id:3});
assert(Pilot().tick(s).action.skill);
const learner=Pilot();learner.tick(fixture());
s=fixture();s.time=1;s.player.hp=62;learner.tick(s);
s=fixture();s.time=2;s.wave=2;learner.tick(s);
assert.equal(learner.profile.waves,1);
assert(learner.profile.caution>.4);
assert.equal(Pilot(JSON.parse(JSON.stringify(learner.profile))).profile.caution,learner.profile.caution);
console.log("PASS: attack, boss, projectile, heal, skill, adaptation and reload");
