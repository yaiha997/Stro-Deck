const {chromium} = require('playwright');
const assert = require('node:assert/strict');
const http = require('node:http');
const fs = require('node:fs');
const html = fs.readFileSync('deck.html','utf8');
const state = {v:'test',title:'STRO-DECK',bg:'',bgpos:'center',clock:'bold',clockfmt:'24',cols:4,rows:3,pages:2,videoMode:'off',videoId:'',videoOnly:false,buttons:Array.from({length:24},(_,i)=>({id:String(i),label:'Tile '+i,icon:'*',color:'#83E4D4'}))};
const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost');
  const send=(status,data,headers={})=>{res.writeHead(status,{'Content-Type':'application/json','Cache-Control':'no-store',...headers});res.end(JSON.stringify(data));};
  if(url.pathname==='/'){res.writeHead(200,{'Content-Type':'text/html; charset=utf-8'});return res.end(html);}
  if(url.pathname==='/api/state')return send(200,state);
  if(url.pathname==='/api/now')return send(200,{on:0});
  if(url.pathname==='/api/monitor'){
    if(!(req.headers.cookie||'').includes('testsession=1'))return send(403,{msg:'Pair this browser'});
    return send(200,{cpu:23,memory:45,gpu:10,disk:30,receive:0,transmit:0,cpuTemp:55,gpuTemp:null,vram:256,gpuPower:null});
  }
  if(url.pathname==='/api/pair'){
    let body='';req.on('data',d=>body+=d);req.on('end',()=>{
      if(JSON.parse(body).code!=='0123')return send(403,{ok:false,msg:'Incorrect code'});
      send(200,{ok:true},{'Set-Cookie':'testsession=1; HttpOnly; SameSite=Strict; Path=/'});
    });return;
  }
  send(404,{});
});
(async()=>{
  await new Promise(r=>server.listen(0,'127.0.0.1',r));
  const base='http://127.0.0.1:'+server.address().port+'/';
  const browser=await chromium.launch({channel:'chrome',headless:true});
  try{
    const context=await browser.newContext({viewport:{width:1024,height:600},hasTouch:true});
    const errors=[];
    async function page(url){let p=await context.newPage();p.on('pageerror',e=>errors.push(String(e)));await p.goto(base+url);await p.locator('.page .tile').first().waitFor({state:'attached'});return p;}
    const a=await page('?profile=A&cols=3&rows=2&theme=ocean');
    assert.equal(await a.locator('.page').count(),4);
    assert.equal(await a.locator('.page').first().locator('.tile').count(),6);
    assert.equal(await a.locator('body').evaluate(e=>e.classList.contains('profile-ocean')),true);
    await a.locator('#profileButton').tap();await a.locator('#profileCols').tap();await a.locator('[data-pref="cols"][data-value="4"]').tap();
    assert.equal(await a.locator('.page').first().locator('.tile').count(),8);
    await a.locator('#profileClose').tap();await a.reload();await a.locator('.page .tile').first().waitFor();
    assert.equal(await a.locator('.page').first().locator('.tile').count(),8);
    const b=await page('?profile=B&cols=2&rows=2&theme=warm');
    assert.equal(await b.locator('.page').first().locator('.tile').count(),4);
    assert.equal(await b.locator('body').evaluate(e=>e.classList.contains('profile-warm')),true);
    assert.equal(await a.locator('.page').first().locator('.tile').count(),8);
    await b.locator('#profileButton').tap();await b.locator('[data-view="monitor"]').tap();
    await b.locator('#pairPanel').waitFor({state:'visible'});
    for(const n of '01239')await b.locator('[data-key="'+n+'"]').tap();
    assert.equal(await b.locator('#pairCode').inputValue(),'0123');
    await b.locator('#pairSubmit').tap();
    await b.locator('#pairPanel').waitFor({state:'hidden'});
    await b.waitForFunction(()=>document.querySelector('#metric-cpu').textContent==='23.0%');
    assert.equal(await b.locator('#monitorGrid img').count(),16);
    await b.waitForFunction(()=>Array.from(document.querySelectorAll('#monitorGrid img')).every(i=>i.complete&&i.naturalWidth===96));
    assert.equal(await b.locator('#metric-cpuTemp').textContent(),'55.0 \u00b0C');
    assert.equal(await b.locator('#metric-gpuTemp').textContent(),'Unavailable');
    assert.deepEqual(errors,[]);
    console.log('Browser profile persistence, independent layout, touch pairing and sensor display passed.');
  }finally{await browser.close();server.close();}
})().catch(e=>{console.error(e);server.close();process.exitCode=1;});
