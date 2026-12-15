import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import os from 'node:os';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const project = fileURLToPath(new URL('../', import.meta.url));
const source = fs.readFileSync(path.join(project, '..', 'index.html'), 'utf8');
const output = path.join(project, 'Assets', 'Resources', 'Original');
const scratch = fs.mkdtempSync(path.join(os.tmpdir(), 'outpost-art-'));
fs.mkdirSync(output, {recursive:true});
function art(name, encoded) {
  const dest = path.join(output, name + '.png');
  const bytes = Buffer.from(encoded, 'base64');
  if (bytes.subarray(1, 4).toString() === 'PNG') fs.writeFileSync(dest, bytes);
  else {
    const input = path.join(scratch, 'sheet.webp');
    fs.writeFileSync(input, bytes);
    execFileSync('ffmpeg', ['-v','error','-y','-i',input,'-frames:v','1','-update','1',dest]);
  }
}
function line(name) {
  return source.split(/\r?\n/).find(s => s.startsWith('const ' + name + ' '));
}
function images(name) {
  return [...line(name).matchAll(/'(?:(?:data:image\/webp;base64,)?)([A-Za-z0-9+/=]{100,})'/g)].map(m=>m[1]);
}
try {
  const sheets = [...source.matchAll(/img: sheetImg\('([^']+)'\), fw: (\d+), fh: (\d+), frames: (\d+), fps: (\d+)/g)];
  sheets.forEach((m,i)=>art('player'+i,m[1]));
  for (const [key,name] of Object.entries({OBJ_IMG:'objects', ICON_URL:'icons', PORT2_URL:'portraits', ZOMBIE_IMG:'zombies', BLD_IMG:'buildings', FX_IMG:'effects'})) art(name, images(key)[0]);
  for (const [key,name] of Object.entries({GROUND_IMG:'ground', CUTIN:'cutin'})) images(key).forEach((im,i)=>art(name+i,im));
  const constants = ['ROMAN','NREG','REGION','OBJ_ORDER','OBJ_RECT','ICON_MAP','ZRECT','BMETA','BDRAW','FX_META'].map(line).join('\n');
  const dialogue = source.slice(source.indexOf('const DLG ='), source.indexOf('const questTxt'));
  const sheetData = sheets.map(m=>({frameWidth:+m[2],frameHeight:+m[3],frames:+m[4],fps:+m[5]}));
  const tables = source.slice(source.indexOf('const IT ='), source.indexOf('let G;'));
  const data = vm.runInNewContext(constants+'\n'+tables+'\n'+dialogue+`
    const entries = o => Object.entries(o || {}).map(([id,count])=>({id,count}));
    const named = o => Object.entries(o).map(([id,v])=>({id,...v}));
    const rects = o => Object.entries(o).map(([id,rect])=>({id,rect}));
    JSON.stringify({
      regionSize:REGION, items:named(IT), nodes:named(OBJ).map((o,i)=>({...o,home:HOME[o.id],
        loot:o.drop.map(([id,min,max])=>({id,min,max})),
        art:OBJ_RECT.slice(i*2,i*2+2).map(rect=>({rect}))})),
      enemies:named(ZT).map(z=>({...z,art:ZRECT[z.id]})),
      regions:REG_NAME.slice(1).map((n,i)=>({n, nodes:entries(OBJ_W[i+1]), enemies:entries(ZT_W[i+1])})),
      characters:CHAR.map((c,i)=>({...c,...${JSON.stringify(sheetData)}[i],attackInterval:c.int,dialogue:DLG[i],skills:[SKN[i][0],i===3?"렌치 회전":SKX[i],SKN[i][1],i===3?"렌치 난타":SKN[i][2]],
        cooldowns:[SKD[i].Q.cd,SKD[i].X.cd,SKD[i].E.cd,0]})),
      recipes:RECIPES.map(r=>({...r,cost:entries(r.cost),outItems:entries(r.out)})),
      buildings:named(BLD).map(b=>({...b, art:BMETA[b.id].r, width:BDRAW[b.id],
        upgrades:(TURRET_UP[b.id]||[]).map(c=>({cost:entries(c)}))})),
      coreArt:BMETA.core.r, structureArt:Object.entries(BMETA).map(([id,m])=>({id,rect:m.r,pivot:m.piv,originalWidth:m.ow,originalHeight:m.oh})), icons:rects(ICON_MAP), effects:rects(FX_META), upgrades:UPG.map(u=>({...u,only:u.only??-1})),
      materials:MATS.map(m=>({...m,cost:entries(m.cost),acost:entries(m.acost)})),
      bagCosts:BAG_EXP.map(cost=>({cost:entries(cost)}))
    }, null, 2)
  `);
  fs.writeFileSync(path.join(output, 'catalog.json'), data+'\n');
} finally {fs.rmSync(scratch,{recursive:true,force:true});}
