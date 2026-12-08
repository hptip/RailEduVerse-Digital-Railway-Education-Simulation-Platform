// Run using Node with Playwright on NODE_PATH, or set PLAYWRIGHT_MODULE.
const {chromium}=require(process.env.PLAYWRIGHT_MODULE || 'playwright')
const path=require('node:path'), fs=require('node:fs'), {pathToFileURL}=require('node:url')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true})
 try {
 const page=await browser.newPage(), log=[], errors=[]
 page.on('pageerror',e=>errors.push(String(e)))
 const base=pathToFileURL(path.resolve(__dirname,'../Wireframes/index.html')).href
 for(const [width,height] of [[1366,768],[1920,1080]]){
  await page.setViewportSize({width,height})
  for(let i=1;i<=25;i++){
   const id=String(i).padStart(2,'0');await page.goto(base+'#'+id);await page.waitForFunction(id=>document.querySelector('nav a[aria-current=true]')?.hash==='#'+id,id)
   const label=await page.locator('h1').innerText();if(!label||await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Layout '+id)
   log.push({width,height,id,label})
  }
 }
 await page.goto(base+'#17');await page.locator('#decode').fill('TSW');await page.locator('#lookup').click()
 if(!await page.locator('#result').innerText().then(s=>s.includes('Chưa xác minh')))throw Error('Unknown token')
 await page.goto(base+'#24');await page.getByRole('button',{name:'Chọn đề xuất'}).click()
 await page.waitForFunction(()=>document.querySelector('nav a[aria-current=true]')?.hash==='#23'&&document.getElementById('work').textContent.includes('Chọn đề xuất'))
 for(const [width,height,route] of [[1366,768,'05'],[1920,1080,'23']]){
 await page.setViewportSize({width,height});await page.goto(base+'#'+route)
 await page.screenshot({path:path.join(__dirname,'UI'+route+'_'+width+'.png')})}
 if(errors.length)throw Error(errors.join('\n'))
 fs.writeFileSync(path.join(__dirname,'wireframe_checks.json'),JSON.stringify({environment:'Chrome headless · offline prototype',pages:log,errors,unknownToken:true,conflictNavigation:true},null,2))
 console.log(log.length+' viewport/route checks')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
