import {spawn} from "node:child_process";
import {mkdir,readFile,writeFile} from "node:fs/promises";
import {resolve} from "node:path";

const folder=resolve("Temp/AIM2_CP04_Chrome");
const out=resolve("Documentation/AIM2_Rebuild/CP04");
const command=process.argv[2]||"start";
const wait=ms=>new Promise(done=>setTimeout(done,ms));

async function browser(){
    let url;
    for(let i=0;i<70&&!url;i++){
        try {url=(await(await fetch("http://127.0.0.1:19204/json/list")).json()).find(p=>p.type==="page")?.webSocketDebuggerUrl;}
        catch {}
        if(!url)await wait(400);
    }
    if(!url)throw Error("Chrome DevTools unavailable.");
    const ws=new WebSocket(url);
    await new Promise((ok,fail)=>{
        ws.addEventListener("open",ok,{once:true});ws.addEventListener("error",fail,{once:true});
    });
    let seq=0;
    const pending=new Map(), events=[];
    ws.addEventListener("message",e=>{
        const m=JSON.parse(e.data);
        if(m.id){pending.get(m.id)?.(m);pending.delete(m.id);}
        else events.push(m);
    });
    const send=(method,params={})=>new Promise((ok,fail)=>{
        const id=++seq;
        pending.set(id,m=>m.error?fail(Error(m.error.message)):ok(m.result));
        ws.send(JSON.stringify({id,method,params}));
    });
    return {send,events,close:()=>ws.close()};
}
async function idbState(){
    const rows=[];
    const get=request=>new Promise((ok,fail)=>{request.onsuccess=()=>ok(request.result);request.onerror=()=>fail(request.error);});
    for(const entry of await indexedDB.databases()){
        const db=await get(indexedDB.open(entry.name));
        if(db.objectStoreNames.contains("FILE_DATA")){
            const keys=await get(db.transaction("FILE_DATA").objectStore("FILE_DATA").getAllKeys());
            for(const key of keys.filter(k=>String(k).includes("AIM2_Working_v4.sqlite"))){
                const value=await get(db.transaction("FILE_DATA").objectStore("FILE_DATA").get(key));
                const b=new Uint8Array(value.contents);
                rows.push({key,bytes:b.length,schema:b.length>63?new DataView(b.buffer,b.byteOffset,b.byteLength).getUint32(60):null});
            }
        }
        db.close();
    }
    return rows;
}
async function inspect(cdp,name){
    const r=await cdp.send("Runtime.evaluate",{expression:"("+idbState.toString()+")()",returnByValue:true,awaitPromise:true});
    const state=r.exceptionDetails?{error:r.exceptionDetails.text}:r.result.value;
    const image=(await cdp.send("Page.captureScreenshot",{format:"png"})).data;
    await writeFile(resolve(out,name+".png"),Buffer.from(image,"base64"));
    const requests=cdp.events.filter(e=>e.method==="Network.responseReceived"&&e.params.response.url.includes("StreamingAssets"))
        .map(e=>({url:e.params.response.url,status:e.params.response.status}));
    const logs=cdp.events.filter(e=>e.method==="Runtime.consoleAPICalled"||e.method==="Runtime.exceptionThrown")
        .map(e=>e.params.args?.map(a=>a.value??a.description).join(" ")??e.params.exceptionDetails?.text).slice(-65);
    const result={indexedDb:state,requests,logs};
    await writeFile(resolve(out,name+".json"),JSON.stringify(result,null,2));
    console.log(JSON.stringify({indexedDb:state,requests,logs:logs.slice(-12)}));
}

if(command==="start"){
    await mkdir(folder,{recursive:true});
    const server=spawn(process.execPath,["Documentation/PlatformCompatibility/WebTests/serve.mjs","Builds/AIM2_CP04/WebGL","8894"],
        {windowsHide:true,stdio:"ignore"});
    const chrome=spawn("C:/Program Files/Google/Chrome/Application/chrome.exe",[
        "--remote-debugging-port=19204","--user-data-dir="+folder,"--headless=new","--enable-unsafe-swiftshader",
        "--use-angle=swiftshader","--no-first-run","--no-default-browser-check","about:blank"
    ],{windowsHide:true,stdio:"ignore"});
    try{
        const cdp=await browser();
        await cdp.send("Page.enable");await cdp.send("Network.enable");await cdp.send("Runtime.enable");
        await cdp.send("Emulation.setDeviceMetricsOverride",{width:1280,height:720,deviceScaleFactor:1,mobile:false});
        await cdp.send("Page.navigate",{url:"http://127.0.0.1:8894/?offline=1&aim2=preview"});
        for(let i=0;i<190;i++){
            if(cdp.events.some(e=>e.method==="Network.responseReceived"&&e.params.response.url.endsWith(".seed"))){
                await wait(10000);break;
            }
            await wait(750);
        }
        await inspect(cdp,"WEB_INITIAL");
        cdp.close();
        for(let i=0;i<30;i++){
            await wait(10000);
            try {await readFile(resolve(folder,"stop"));break;}catch{}
        }
    } finally {chrome.kill();server.kill();}
} else if(command==="stop") {
    await writeFile(resolve(folder,"stop"),"stop");
} else {
    const cdp=await browser();
    try{
        if(command==="click"){
            const [x,y]=process.argv.slice(3).map(Number);
            for(const type of ["mousePressed","mouseReleased"])
                await cdp.send("Input.dispatchMouseEvent",{type,x,y,button:"left",clickCount:1});
        }
        if(command==="reload"){await cdp.send("Page.reload");await wait(26000);}
        else await wait(1000);
        await inspect(cdp,"WEB_"+command.toUpperCase());
    }finally{cdp.close();}
}
