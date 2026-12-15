import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createReadStream, existsSync} from 'node:fs';
import {mkdir, mkdtemp, readFile, stat, writeFile} from 'node:fs/promises';
import {createServer} from 'node:http';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const project = fileURLToPath(new URL('../', import.meta.url));
const edge = process.env.OUTPOST_EDGE || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const results = path.join(project, 'Builds', 'Verification');
const contentTypes = {'.html':'text/html','.js':'text/javascript','.wasm':'application/wasm','.css':'text/css',
  '.png':'image/png','.data':'application/octet-stream','.json':'application/json'};
const webRoot = process.argv.includes('--pages') ? path.resolve(project, '..', 'docs') : path.join(project, 'Builds', 'Web');
const sitePath = '/OutpostZero/';
const original = path.resolve(project, '..', 'index.html');
await mkdir(results,{recursive:true});

const server = createServer(async (request, response) => {
  const url = new URL(request.url, 'http://localhost');
  const relativeUrl = url.pathname.slice(sitePath.length);
  if (url.pathname !== '/original' && !url.pathname.startsWith(sitePath)) { response.writeHead(404).end(); return; }
  const file = url.pathname === '/original' ? original : path.resolve(webRoot, relativeUrl || 'index.html');
  const relative = path.relative(webRoot,file);
  if (file !== original && (relative.startsWith('..') || path.isAbsolute(relative))) { response.writeHead(404).end(); return; }
  try {
    const details = await stat(file);
    if (!details.isFile()) { response.writeHead(404).end(); return; }
    response.writeHead(200, {'Content-Type':contentTypes[path.extname(file)] || 'application/octet-stream', 'Content-Length':details.size});
    createReadStream(file).pipe(response);
  } catch { response.writeHead(404).end(); }
});
await new Promise(resolve => server.listen(0,'127.0.0.1',resolve));
const base = 'http://127.0.0.1:' + server.address().port;
const profile = await mkdtemp(path.join(tmpdir(),'outpost-smoke-'));
let browser, ws;
const delay = ms => new Promise(resolve => setTimeout(resolve,ms));
async function until(operation, limit = 25000) {
  const deadline = Date.now() + limit;
  while (Date.now() < deadline) {
    try { const value = await operation(); if (value) return value; } catch {}
    await delay(250);
  }
  throw new Error('Browser check timed out');
}

try {
  browser = spawn(edge,['--headless=new','--remote-debugging-port=0','--no-first-run',
    '--enable-unsafe-swiftshader','--window-size=1280,850','--user-data-dir='+profile,'about:blank'],{stdio:'ignore'});
  browser.on('error', error => console.error(error.message));
  const port = await until(async () => (await readFile(path.join(profile,'DevToolsActivePort'),'utf8')).split('\n')[0]);
  const tabs = await (await fetch('http://127.0.0.1:'+port+'/json/list')).json();
  ws = new WebSocket(tabs.find(tab=>tab.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject) => { ws.addEventListener('open',resolve,{once:true}); ws.addEventListener('error',reject,{once:true}); });
  const pending = new Map(), errors = [], consoleLines = [];
  let sequence = 0;
  ws.addEventListener('message', event => {
    const message = JSON.parse(event.data);
    if (message.id) {
      const callback = pending.get(message.id);
      pending.delete(message.id);
      message.error ? callback.reject(message.error) : callback.resolve(message.result);
    }
    if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
    if (message.method === 'Runtime.consoleAPICalled')
      consoleLines.push(message.params.args.map(arg => arg.value ?? arg.description).join(' '));
    if (message.method === 'Page.javascriptDialogOpening') {
      if (message.params.type === 'alert') errors.push(message.params.message);
      void rpc('Page.handleJavaScriptDialog',{accept:message.params.type==='confirm'});
    }
    if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error')
      errors.push(message.params.args.map(arg => arg.value ?? arg.description).join(' '));
  });
  function rpc(method,params={}) {
    return new Promise((resolve,reject) => {
      const id = ++sequence;
      pending.set(id,{resolve,reject});
      ws.send(JSON.stringify({id,method,params}));
    });
  }
  async function evaluate(expression) {
    const result = await rpc('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    return result.result.value;
  }
  async function capture(name) {
    const png = await rpc('Page.captureScreenshot',{format:'png'});
    await writeFile(path.join(results,name+'.png'),Buffer.from(png.data,'base64'));
  }
  await rpc('Runtime.enable');
  await rpc('Page.enable');
  await rpc('Page.navigate',{url:base+'/original'});
  await until(()=>evaluate('typeof G !== "undefined" && G && cv.width > 0'));
  const baseline = await evaluate(`(() => {
    closeModals();
    const originalRandom = Math.random;
    Math.random = () => .95;
    G = newGame();
    Math.random = originalRandom;
    updateChunks();
    const start = [G.px, G.py], wallCount = G.blds.length;
    G.seed = 12345;
    const resourceSample = genChunk(1, 0).map(o => ({id:o.id, x:o.x, y:o.y, type:o.type}));
    keys.d = true;
    update(.02);
    keys.d = false;
    document.dispatchEvent(new KeyboardEvent('keydown',{key:'c',bubbles:true}));
    const opened = document.getElementById('m-craft').classList.contains('on');
    G.recruits[0].met = G.recruits[0].accepted = true;
    G.recruits[0].q.got = 7;
    G.noteFor = 1;
    G.storage.wood = 215;
    G.chars[4].up.snipe = 1;
    save(true);
    const stored = JSON.parse(localStorage.getItem(SAVE_KEY));
    return {start, wallCount, resourceSample, position:[G.px, G.py], opened, savedVersion:stored.ver,
      party:G.party, health:G.chars.map(c=>c.hp), regions:NREG, regionSize:REGION, recruits:G.recruits.length, recipes:RECIPES.length};
  })()`);
  assert.deepEqual(baseline.start,[0,160]);
  assert.deepEqual(baseline.party,[4]);
  assert.equal(baseline.regionSize,9000);
  assert.equal(baseline.recruits,4);
  assert.equal(baseline.wallCount,51);
  assert.ok(baseline.position[0] > 0);
  assert.ok(baseline.opened);
  assert.equal(baseline.savedVersion,3);
  await capture('original-browser');
  if (process.argv.includes('--ui')) {
    await evaluate("closeModals()");
    await delay(150);
    await capture('original-ashholders-hud');
    await evaluate("document.dispatchEvent(new KeyboardEvent('keydown',{key:'i',bubbles:true}))");
    await capture('original-ashholders-inventory');
  }
  await writeFile(path.join(results,'original-save-v3.json'),await evaluate('localStorage.getItem(SAVE_KEY)'));
  if (process.argv.includes('--landing')) {
    const shieldSave = await evaluate(`(() => {
      const fixture = JSON.parse(localStorage.getItem(SAVE_KEY));
      const recruit = fixture.recruits.find(c => c.ci === 2);
      recruit.met = recruit.accepted = recruit.joined = true;
      recruit.q.got = recruit.q.need;
      fixture.chars[2].joined = true;
      fixture.chars[2].ult = 100;
      fixture.party = [2];
      fixture.active = 2;
      return JSON.stringify(fixture);
    })()`);
    await writeFile(path.join(results,'original-save-shield.json'),shieldSave);
  }
  if (process.argv.includes('--ui')) {
    const roster = await evaluate(`(() => {
      const fixture = JSON.parse(localStorage.getItem(SAVE_KEY));
      fixture.chars.forEach(hero => hero.joined = true);
      fixture.recruits.forEach(hero => { hero.joined = hero.met = hero.accepted = true; hero.q.got = hero.q.need; });
      fixture.noteFor = null;
      fixture.party = [4, 3];
      fixture.chars[4].ult = 100;
      return JSON.stringify(fixture);
    })()`);
    await writeFile(path.join(results,'original-save-roster.json'),roster);
  }
  await writeFile(path.join(results,'original-baseline.json'),JSON.stringify(baseline,null,2)+'\n');
  assert.deepEqual(errors,[]);
  console.log('Original browser baseline passed', JSON.stringify(baseline));
  if (!process.argv.includes('--original-only') && existsSync(path.join(webRoot,'index.html'))) {
    await rpc('Page.navigate',{url:base+sitePath});
    await until(()=>evaluate(`document.querySelector('#unity-canvas')?.width > 0 &&
      document.querySelector('#unity-loading-container')?.style.display === 'none'`),120000);
    await delay(2500);
    await capture('unity-web');
    await evaluate("document.querySelector('#unity-canvas').focus()");
    if (process.argv.includes('--effects')) {
      for (const [key, code] of [['e',69],['q',81]]) {
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key,code:'Key'+key.toUpperCase(),windowsVirtualKeyCode:code});
        await delay(65);
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key,code:'Key'+key.toUpperCase(),windowsVirtualKeyCode:code});
      }
      await capture('unity-web-effects');
    }
    await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'c',code:'KeyC',windowsVirtualKeyCode:67});
    await delay(100);
    await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'c',code:'KeyC',windowsVirtualKeyCode:67});
    await delay(700);
    await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'e',code:'KeyE',windowsVirtualKeyCode:69});
    await delay(70);
    await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'e',code:'KeyE',windowsVirtualKeyCode:69});
    await capture('unity-web-crafting');
    if (process.argv.includes('--ui')) {
      await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'i',code:'KeyI',windowsVirtualKeyCode:73});
      await delay(70);
      await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'i',code:'KeyI',windowsVirtualKeyCode:73});
      await capture('unity-web-inventory');
    }
    assert.deepEqual(errors,[]);
    console.log('Unity Web loader finished and accepted a keyboard event without a browser exception');
    if (process.argv.includes('--uhd')) {
      await rpc('Emulation.setDeviceMetricsOverride',{width:3840,height:2160,deviceScaleFactor:1,mobile:false});
      await until(()=>evaluate("document.querySelector('#unity-canvas').width > 3000"));
      await capture('unity-web-4k');
      await rpc('Emulation.clearDeviceMetricsOverride');
      console.log('Unity Web canvas adapts to a 3840×2160 desktop');
    }
    if (process.argv.includes('--landing')) {
      await rpc('DOM.enable');
      const {root} = await rpc('DOM.getDocument');
      const {nodeId} = await rpc('DOM.querySelector',{nodeId:root.nodeId,selector:'#outpost-save-file'});
      assert.ok(nodeId, 'Landing test can import the shield fixture');
      await rpc('DOM.setFileInputFiles',{nodeId,files:[path.join(results,'original-save-shield.json')]});
      await until(()=>consoleLines.some(line=>line.includes('OutpostZero imported save file.')));
      await evaluate("document.querySelector('#unity-canvas').focus()");
      await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'r',code:'KeyR',windowsVirtualKeyCode:82});
      await delay(70);
      await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'r',code:'KeyR',windowsVirtualKeyCode:82});
      const aim = await evaluate(`(() => {
        const r = document.querySelector('#unity-canvas').getBoundingClientRect();
        return {x:Math.floor(r.left + r.width * .66), y:Math.floor(r.top + r.height * .52)};
      })()`);
      await rpc('Input.dispatchMouseEvent',{type:'mouseMoved',...aim});
      await delay(260);
      await capture('unity-web-shield-aim');
      await rpc('Input.dispatchMouseEvent',{type:'mousePressed',button:'left',clickCount:1,...aim});
      await delay(75);
      await rpc('Input.dispatchMouseEvent',{type:'mouseReleased',button:'left',clickCount:1,...aim});
      await delay(200);
      await capture('unity-web-shield-impact');
      assert.deepEqual(errors,[]);
      console.log('Unity Web exercised Sword and Shield pointer aim and click-to-land');
    }
    if (process.argv.includes('--touch')) {
      await rpc('Emulation.setDeviceMetricsOverride',{width:844,height:390,deviceScaleFactor:1,mobile:true,
        screenOrientation:{type:'landscapePrimary',angle:90}});
      await rpc('Emulation.setTouchEmulationEnabled',{enabled:true,maxTouchPoints:1});
      await rpc('Emulation.setUserAgentOverride',{userAgent:'Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 Chrome/131.0.0.0 Mobile Safari/537.36'});
      await rpc('Page.navigate',{url:base+sitePath+'?touch'});
      await until(()=>evaluate(`document.querySelector('#unity-canvas.unity-mobile')?.width > 0 &&
        document.querySelector('#unity-loading-container')?.style.display === 'none'`),120000);
      await delay(1200);
      await rpc('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:100,y:160}]});
      await rpc('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:150,y:160}]});
      await delay(400);
      await rpc('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
      await capture('unity-web-touch');
      assert.deepEqual(errors,[]);
      console.log('Unity Web loaded in landscape touch emulation without a browser exception');
    }
    if (process.argv.includes('--v3')) {
      await rpc('DOM.enable');
      const {root} = await rpc('DOM.getDocument');
      const {nodeId} = await rpc('DOM.querySelector',{nodeId:root.nodeId,selector:'#outpost-save-file'});
      assert.ok(nodeId, 'Browser save file input exists');
      await rpc('DOM.setFileInputFiles',{nodeId,files:[path.join(results,'original-save-v3.json')]});
      await until(()=>consoleLines.some(line=>line.includes('OutpostZero imported save file.')));
      await delay(350);
      await capture('unity-web-v3');
      await evaluate("document.querySelector('#unity-canvas').focus()");
      if (!process.argv.includes('--longbow-rig')) {
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'e',code:'KeyE',windowsVirtualKeyCode:69});
        await delay(100);
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'e',code:'KeyE',windowsVirtualKeyCode:69});
        await capture('unity-web-longbow');
      }
      assert.deepEqual(errors,[]);
      console.log('Unity Web imported the original Ashholders v3 file');
      if (process.argv.includes('--longbow-rig')) {
        for (const [key, name, code] of [['s','KeyS',83],['d','KeyD',68],['w','KeyW',87]]) {
          await rpc('Input.dispatchKeyEvent',{type:'keyDown',key,code:name,windowsVirtualKeyCode:code});
          await delay(170);
          await capture('unity-web-longbow-walk-' + key);
          await rpc('Input.dispatchKeyEvent',{type:'keyUp',key,code:name,windowsVirtualKeyCode:code});
        }
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'d',code:'KeyD',windowsVirtualKeyCode:68});
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'s',code:'KeyS',windowsVirtualKeyCode:83});
        await delay(215);
        await capture('unity-web-longbow-walk-diagonal');
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'d',code:'KeyD',windowsVirtualKeyCode:68});
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'s',code:'KeyS',windowsVirtualKeyCode:83});
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'q',code:'KeyQ',windowsVirtualKeyCode:81});
        await delay(60);
        await capture('unity-web-longbow-release');
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'q',code:'KeyQ',windowsVirtualKeyCode:81});
        assert.deepEqual(errors,[]);
        console.log('Unity Web exercised Longbow front, side, rear, and diagonal walking and the bow release');
      }
      if (process.argv.includes('--ui')) {
        const imported = () => consoleLines.filter(line => line.includes('OutpostZero imported save file.')).length;
        const priorImports = imported();
        await rpc('DOM.setFileInputFiles',{nodeId,files:[path.join(results,'original-save-roster.json')]});
        await until(()=>imported() > priorImports);
        await evaluate("document.querySelector('#unity-canvas').focus()");
        for (const [key, code] of [['i',73],['q',81],['q',81]]) {
          await rpc('Input.dispatchKeyEvent',{type:'keyDown',key,code:'Key'+key.toUpperCase(),windowsVirtualKeyCode:code});
          await delay(80);
          await rpc('Input.dispatchKeyEvent',{type:'keyUp',key,code:'Key'+key.toUpperCase(),windowsVirtualKeyCode:code});
          await delay(80);
        }
        await capture('unity-web-character-roster');
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'c',code:'KeyC',windowsVirtualKeyCode:67});
        await delay(80);
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'c',code:'KeyC',windowsVirtualKeyCode:67});
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'2',code:'Digit2',windowsVirtualKeyCode:50});
        await delay(85);
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'2',code:'Digit2',windowsVirtualKeyCode:50});
        await rpc('Input.dispatchKeyEvent',{type:'keyDown',key:'d',code:'KeyD',windowsVirtualKeyCode:68});
        await delay(200);
        await capture('unity-web-mechanic-running');
        await rpc('Input.dispatchKeyEvent',{type:'keyUp',key:'d',code:'KeyD',windowsVirtualKeyCode:68});
        await delay(120);
        await capture('unity-web-mechanic');
        await delay(1700);
        for (const [key, code] of [['1',49],['r',82]]) {
          await rpc('Input.dispatchKeyEvent',{type:'keyDown',key,code:key==='1'?'Digit1':'KeyR',windowsVirtualKeyCode:code});
          await delay(90);
          await rpc('Input.dispatchKeyEvent',{type:'keyUp',key,code:key==='1'?'Digit1':'KeyR',windowsVirtualKeyCode:code});
        }
        await capture('unity-web-longbow-cutin');
        assert.deepEqual(errors,[]);
      }
    }
    if (process.argv.includes('--reload')) {
      await rpc('Page.navigate',{url:base+sitePath+'?reload-check'});
      await until(()=>evaluate(`document.querySelector('#unity-canvas')?.width > 0 &&
        document.querySelector('#unity-loading-container')?.style.display === 'none'`),120000);
      await delay(4500);
      assert.deepEqual(errors,[]);
      await capture('unity-web-reload');
      console.log('Unity Web restarted with an existing browser save');
    }
  } else if (!process.argv.includes('--original-only')) console.log('Unity Web player was unavailable');
} finally {
  ws?.close();
  browser?.kill();
  server.close();
}
