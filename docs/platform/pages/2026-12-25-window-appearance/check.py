import os
from pathlib import Path
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parent
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH'),headless=True,args=['--disable-background-networking','--disable-component-update','--no-first-run'])
    page=browser.new_page(viewport={'width':1100,'height':760},device_scale_factor=1.25)
    page.set_default_timeout(4000)
    errors=[]
    page.on('pageerror',lambda e:errors.append(str(e)))
    page.route("http://**",lambda r:r.abort())
    page.route("https://**",lambda r:r.abort())
    page.goto((root/'index.html').as_uri())
    assert not errors,errors
    assert page.locator('dialog').is_visible()
    def shot(name):
        if os.getenv('CAPTURE_DIR'):
            page.screenshot(path=str(Path(os.environ['CAPTURE_DIR'])/(name+'.png')))
    shot('general')
    assert page.locator('nav button').count()==12
    assert 'mbi-mint' not in page.locator('nav').inner_text().lower()
    assert 'mbi-clay' not in page.locator('nav').inner_text().lower()
    assert page.locator('#access .switch').count()==3
    page.locator('#accessibility').evaluate('(el)=>el.scrollIntoView()')
    shot('accessibility')
    page.locator('main').evaluate('el=>el.scrollTop=el.scrollHeight')
    shot('code')
    def pick(side):return page.locator('#'+side+' .pick')
    def palette(side):return page.locator('#'+side+' .diff').evaluate('el=>getComputedStyle(el).backgroundColor')
    def selected(side):return pick(side).inner_text()
    left,right=palette('light'),palette('dark')
    assert selected('light')=='mbi-clay Light' and selected('dark')=='mbi-clay Dark'
    pick('light').click()
    menu=page.locator('#themes')
    find=menu.locator('input')
    assert menu.is_visible()
    assert menu.bounding_box()['y']+menu.bounding_box()['height']<pick('light').bounding_box()['y']
    assert menu.locator('[role=option][aria-selected=true]').inner_text()=='mbi-clay Light'
    shot('theme-picker')
    find.fill('MBI mint')
    assert menu.locator('[role=option]').count()==1
    page.keyboard.press('Enter')
    assert selected('light')=='mbi-mint Light' and palette('light')!=left
    assert palette('dark')==right and selected('dark')=='mbi-clay Dark'
    assert page.locator('html').get_attribute('data-dark')=='false'
    shot('code-mixed')
    pick('dark').click()
    find.fill('missing')
    assert menu.locator('#noThemes').is_visible()
    page.keyboard.press('Escape')
    assert not menu.is_visible() and page.locator('dialog').is_visible()
    pick('dark').click()
    page.keyboard.press('ArrowDown')
    page.keyboard.press('Enter')
    assert selected('dark')=='mbi-mint Dark' and palette('dark')!=right
    assert selected('light')=='mbi-mint Light'
    pick('light').click()
    menu.get_by_text('mbi-clay Light',exact=True).click()
    assert selected('light')=='mbi-clay Light' and selected('dark')=='mbi-mint Dark'
    pick('dark').click()
    assert menu.locator('[aria-selected=true]').inner_text()=='mbi-mint Dark'
    shot('theme-picker-dark')
    page.click('header h1')
    assert not menu.is_visible()
    page.locator('#codeFont').fill('Consolas')
    page.select_option('#codeSize select',label='16 px')
    assert page.locator('.diff').first.evaluate('el=>getComputedStyle(el).fontSize')=='16px'
    page.locator('#access .switch').first.click()
    assert page.locator('#access .switch').first.get_attribute('aria-checked')=='false'
    page.click('[data-page="Appearance"]')
    page.click('[data-theme=Dark]')
    assert page.locator('html').get_attribute('data-dark')=='true'
    assert selected('light')=='mbi-clay Light' and selected('dark')=='mbi-mint Dark'
    page.locator('main').evaluate('el=>el.scrollTop=el.scrollHeight')
    shot('mint-dark')
    page.fill('#search','mbi-mint')
    assert page.locator('.samples').is_visible()
    assert page.locator('nav button:visible').count()==0
    page.fill('#search','zoom')
    assert page.locator('main .row:visible').count()==1
    page.press('#search','Escape')
    assert page.locator('dialog').is_visible()
    page.fill('#search','noSuchOption')
    assert page.locator('#empty').is_visible()
    page.press('#search','Escape')
    def drag(step):
        b=page.locator('.grip').bounding_box()
        start=b['x']+3
        page.mouse.move(start,140)
        page.mouse.down()
        page.mouse.move(start+step,140,steps=8)
        page.mouse.up()
    def side():return page.locator('aside').evaluate('el=>el.offsetWidth')
    drag(380)
    assert side()==480,side()
    drag(-140)
    assert side()==340,side()
    drag(-220)
    assert side()==0,side()
    page.click('#phone')
    assert side()==340,side()
    page.click('[data-page="Code"]')
    assert page.locator('#code').is_visible() and not page.locator('#accessibility').is_visible()
    pick('light').click()
    assert menu.bounding_box()['y']>pick('light').bounding_box()['y']
    page.keyboard.press('Escape')
    page.click('[data-page="Desktop app"]')
    assert page.locator('#desktop').is_visible()
    page.click('#close')
    page.click('.reopen')
    page.click('[data-page=Appearance]')
    for width,height in [(780,520),(610,440),(410,730)]:
        page.set_viewport_size({'width':width,'height':height})
        assert page.locator("main").evaluate("el=>el.scrollWidth<=el.clientWidth+1")
    page.click('#phone')
    page.click('[data-page="Appearance"]')
    assert page.locator('main').is_visible()
    page.locator('main').evaluate('el=>el.scrollTop=el.scrollHeight')
    pick('dark').click()
    assert menu.bounding_box()['x']+menu.bounding_box()['width']<410
    find.fill('clay')
    page.keyboard.press('Enter')
    assert selected('dark')=='mbi-clay Dark'
    page.goto((root/'index.html').as_uri()+'#code')
    page.reload()
    page.wait_for_function('document.querySelector("#light .pick").getBoundingClientRect().bottom<innerHeight')
    assert page.locator('nav [aria-current=page]').inner_text()=='Appearance'
    assert not errors,errors
    print("PASS: Independent code themes, search, keyboard, popup placement, close, #code, resize, collapse, restore, mobile")
    browser.close()
