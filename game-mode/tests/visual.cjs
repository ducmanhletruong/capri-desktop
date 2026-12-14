// node game-mode/tests/visual.cjs (playwright-core + CHROME or Chrome on Windows)
const {chromium}=require("playwright-core"),{readFileSync}=require("fs");
const {resolve}=require("path"), {pathToFileURL}=require("url"), assert=require("node:assert/strict");
const root=resolve(__dirname,"..");
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME||"C:/Program Files/Google/Chrome/Application/chrome.exe",headless:true});
 try {
  const tab=await browser.newPage(),errors=[];
  tab.on("pageerror",e=>errors.push(e.message));
  const src=["pilot","imitation","bridge"].map(n=>readFileSync(resolve(root,n+".js"),"utf8")).join("\n");
  async function boot(){
    await tab.goto(pathToFileURL(resolve(root,"examples/Signal.html")).href);
    await tab.evaluate(()=>{
      window.chrome.webview=new EventTarget();
      window.reports=[];
      chrome.webview.postMessage=message=>window.reports.push(message);
      window.op=op=>chrome.webview.dispatchEvent(new MessageEvent("message",{data:{op}}));
    });
    await tab.addScriptTag({content:"(()=>{"+src+"\n})()"});
    assert.equal(await tab.evaluate(()=>typeof window.gameAPI),"undefined");
  }
  await boot();
  await tab.evaluate(()=>op("teach"));
  let held="";
  const begin=Date.now();
  // Teacher reads the same left/right cues as a human for the first few turns.
  while(Date.now()-begin<6500){
    const label=await tab.locator("canvas").getAttribute("aria-label");
    const key=label==="Phải"?"ArrowRight":label==="Trái"?"ArrowLeft":"";
    if(key!==held){
      if(held)await tab.keyboard.up(held);
      if(key)await tab.keyboard.down(key);
      held=key;
    }
    await tab.waitForTimeout(50);
  }
  if(held)await tab.keyboard.up(held);
  await tab.evaluate(()=>op("stop"));
  await boot();
  const samples=await tab.evaluate(()=>reports[0].count);
  assert(samples>=12);
  await tab.evaluate(()=>op("start"));
  // No keyboard input from the test driver during evaluation.
  await tab.waitForFunction(()=>Number(document.querySelector("output").textContent.split("/")[1])>=10,null,{timeout:25000});
  const outcome=await tab.evaluate(()=>{
    op("stop");
    const [hits,n]=document.querySelector("output").textContent.split("/").map(Number);
    const timing=reports.filter(x=>x.type==="vision").map(x=>x.ms).sort((a,b)=>a-b);
    return {hits,n,processingP95:timing[Math.ceil(.95*timing.length)-1],faults:reports.filter(x=>x.type==="error")};
  });
  console.log(JSON.stringify({samples,...outcome,errors}));
  assert.equal(errors.length+outcome.faults.length,0);assert(outcome.hits>=9);
  await tab.evaluate(()=>op("forget"));await boot();
  assert.equal(await tab.evaluate(()=>reports[0].count),0);
 } finally {await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
