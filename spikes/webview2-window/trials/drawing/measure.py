import http.server, subprocess, sys, threading, os, tempfile, shutil
got=threading.Event(); out=[]
class H(http.server.SimpleHTTPRequestHandler):
    def do_POST(self): out.append(self.rfile.read(int(self.headers['Content-Length'])).decode()); self.send_response(204); self.end_headers(); got.set()
    def log_message(self,*a): pass
srv=http.server.ThreadingHTTPServer(('127.0.0.1',0),H); threading.Thread(target=srv.serve_forever,daemon=True).start()
for name,extra in (('gpu',[]),('no gpu',['--disable-gpu'])):
    got.clear(); prof=tempfile.mkdtemp(); p=subprocess.Popen([r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe','--headless=new','--window-size=1200,900','--no-first-run','--user-data-dir='+prof,*extra,'http://127.0.0.1:%d/%s'%(srv.server_port,sys.argv[1])],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    print(name,'|',out.pop() if got.wait(40) else 'no answer'); subprocess.run(['taskkill','/PID',str(p.pid),'/T','/F'],capture_output=True); shutil.rmtree(prof,ignore_errors=True)
