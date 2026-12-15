import assert from 'node:assert/strict';
import {readFileSync, writeFileSync} from 'node:fs';

const [input, output] = process.argv.slice(2);
if (!input || !output) {
  console.error('Usage: node UnityPort/Tools/migrate-save.mjs browser-save.json unity-save.json');
  process.exit(2);
}
const catalog = JSON.parse(readFileSync(new URL('../Assets/Resources/Original/catalog.json',import.meta.url),'utf8'));
const source = JSON.parse(readFileSync(input,'utf8'));
assert.ok(source.ver === 2 && Number.isInteger(source.seed), 'Expected an OutpostZero browser version 2 export. Import Ashholders v3 directly in Unity.');
const items = new Set(catalog.items.map(item => item.id));
const validBuildings = new Set(catalog.buildings.map(item => item.id));
const legacy = {wood:'wood1', cu:'cu1', fe:'fe1', steel:'steel1'};
const material = id => catalog.materials.findIndex(m => m.k === (legacy[id] || id));
const position = ({x,y}) => {
  assert.ok(Number.isFinite(x) && Number.isFinite(y), 'Invalid position');
  return {x,y};
};
function integer(value, fallback=0) { return Number.isSafeInteger(value) && value >= 0 ? value : fallback; }
function packs(entries) {
  const slots = [];
  for (const [id,count] of entries) {
    if (!items.has(id)) continue;
    let remaining = integer(count);
    assert.ok(remaining < 1e7, 'Item count is too large');
    while (remaining > 0) {
      const size = Math.min(99,remaining);
      slots.push({id,count:size});
      remaining -= size;
    }
  }
  return {slots};
}

const party = Array.isArray(source.party) && source.party.length === 2 && new Set(source.party).size === 2 &&
  source.party.every(i=>Number.isInteger(i) && i>=0 && i<4) ? source.party : [0,1];
const bag = Array.isArray(source.bag) ? source.bag.filter(Boolean) : [];
const stash = Object.entries(source.storage || {});
const counters = {bandage:integer(source.bandage),portal:integer(source.portal)};
for (const slot of bag)
  if (slot.id in counters) counters[slot.id] += integer(slot.c);
const activePortal = [...(source.portals || [])].reverse().find(p=>p.a && p.b && integer(p.uses)<2);
const save = {
  version:1, seed:source.seed, active:party.includes(source.active) ? source.active : party[0], party,
  bagExpansion:Math.min(catalog.bagCosts.length,integer(source.bagExp)),
  bandages:counters.bandage, scrolls:counters.portal, difficulty:['none','half','all'].includes(source.difficulty) ? source.difficulty : 'half',
  savedAt:integer(source.time,Date.now()), position:position({x:source.px,y:source.py}),
  portal:activePortal ? position(activePortal.a) : {x:0,y:0},
  portalUses:activePortal ? 1 : 0,
  characters:catalog.characters.slice(0,4).map((hero,index)=>{
    const char = source.chars?.[index] || {};
    const allowed = new Set(catalog.upgrades.filter(u=>u.only === -1 || u.only === index).map(u=>u.k));
    return {
      hp:Number.isFinite(char.hp) ? Math.max(0,char.hp) : hero.hp,
      ult:Math.min(100,Math.max(0,Number(char.ult)||0)),
      gauge:Math.min(100,Math.max(0,Number(char.gauge)||0)),
      level:Math.max(1,integer(char.lv)),experience:integer(char.exp),pending:0,
      weapon:Math.max(0,material(char.weapon?.mat)),armor:material(char.armor?.mat),
      magazine:integer(char.mag,hero.mag || 0),
      passives:Object.entries(char.up || {}).filter(([key])=>allowed.has(key)).map(([id,count])=>({id,count:integer(count)})),
      cooldown:['Q','X','E'].map(key=>Math.max(0,Number(char.sk?.[key]?.cd)||0))
    };
  }),
  bag:packs(bag.filter(slot=>slot.id && !Object.hasOwn(counters,slot.id)).map(slot=>[slot.id,slot.c])),
  storage:packs(stash),
  buildings:(source.blds || []).filter(b=>validBuildings.has(b.t)).map(b=>({
    id:b.t,position:position(b),hp:Number(b.hp)||0,level:Math.min(5,Math.max(1,integer(b.lv))),production:0
  })),
  waypoints:(source.waypoints || []).map(position),
  depleted:Object.entries(source.destroyed || {}).filter(([,until])=>Number.isFinite(until)).map(([id,until])=>({id,until}))
};
const overflow = save.bag.slots.splice(24 + save.bagExpansion*6);
save.storage.slots.push(...overflow);
writeFileSync(output,JSON.stringify(save,null,2)+'\n',{flag:'wx'});
console.log('Converted browser progress. Paste the output into the Unity save menu. Item stacks, equipped tiers, passives, living structures and waypoints transfer. Equipment options, loose gear, free storage, debris and additional portals are omitted. Overflow material stacks move to shared storage.');
