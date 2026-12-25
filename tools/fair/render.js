// Draws art.html into Resources/Atlases/Kermis.png. Needs Playwright with Chromium, and these
// OFL fonts from npm: @fontsource/rye, bangers, lobster and chango.
// node render.js <node_modules with the fonts>
const {chromium}=require('playwright'),fs=require('fs'),path=require('path');
(async()=>{
  const fonts=path.join(__dirname,'fonts');
  fs.mkdirSync(fonts,{recursive:true});
  for(const f of ['rye','bangers','lobster','chango'])
    fs.copyFileSync(path.join(process.argv[2],`@fontsource/${f}/files/${f}-latin-400-normal.woff2`),path.join(fonts,f+'.woff2'));
  const browser=await chromium.launch(),page=await browser.newPage({viewport:{width:2048,height:2048}});
  await page.goto('file://'+path.join(__dirname,'art.html'));
  await page.evaluate(()=>document.fonts.ready);
  await page.waitForTimeout(500);
  await page.screenshot({path:path.join(__dirname,'../../Game/Assets/Oploo/Resources/Atlases/Kermis.png')});
  await browser.close();
  fs.rmSync(fonts,{recursive:true});
})();
