"""Private desktop form for the WordDuel Lingolix trial. No credentials on disk."""
import sys, secrets, threading, tkinter as tk
from tkinter import ttk
from queue import Queue,Empty
from speech_bridge import HTTPServer, Bridge, SAMPLES, assess

def run():
    root=tk.Tk()
    root.title("WordDuel | Lingolix Free")
    root.geometry("555x530")
    root.resizable(True,True)
    body=ttk.Frame(root,padding=22)
    body.pack(fill="both",expand=True)
    ttk.Label(body,text="Lingolix   /   Free trial",font=("Segoe UI",17,"bold")).pack(anchor="w")
    def note(text):
        ttk.Label(body,text=text,wraplength=492,justify="left",font=("Segoe UI",10)).pack(anchor="w",pady=5)
    note("Use your €0 non-commercial account. The key stays in memory until you close this window and goes only to the Lingolix API.")
    note("Paste API key here (hidden)")
    key=ttk.Entry(body,show="*",font=("Segoe UI",12))
    key.pack(fill="x")
    key.focus_set()
    note("Starting allows WordDuel to send your recorded practice words, target text and language to Lingolix for scoring until you close this window. Arabic stays offline.")
    note("Optional test uses one built-in recording and one request. Skip is selected by default.")
    choices={"English · rabbit":"en","Spanish · sol":"es","Mandarin · 猫":"zh","Skip sample test":""}
    box=ttk.Combobox(body,state="readonly",values=list(choices))
    box.current(3)
    box.pack(fill="x",pady=4)
    status=tk.StringVar(value="Check Free (€0) in the Lingolix portal before starting.")
    results=Queue()
    listener=None
    def test(srv,code):
        try:
            if code:
                _,word,path=next(row for row in SAMPLES if row[0]==code)
                srv.remaining-=1
                response=assess(None,srv.secret,code,word,path.read_bytes())
                if response["status"]!="rated":
                    results.put((False,{"key":"Key rejected. Check the key and try again.",
                        "quota":"Free quota exhausted. Wait until it resets.",
                        "slow":"Rate limit. Wait and try later."}.get(response["status"],"Sample was not graded. Try another sample.")))
                    return
                msg="Connected · sample score "+str(response["accuracy"])+"/100"
            else:msg="Local bridge ready · key not tested"
            results.put((True,msg))
        except Exception as exc:
            results.put((False,"Connection failed. Check internet and the key. "+str(getattr(exc,"code",""))))
    def poll():
        nonlocal listener
        try:ok,message=results.get_nowait()
        except Empty:
            root.after(150,poll);return
        if ok:
            threading.Thread(target=listener.serve_forever,daemon=True).start()
            status.set(message+"\nKeep open. Word scoring connects automatically in the updated game. Close to stop sharing.")
            button.configure(text="Running · close this window to stop")
            if sys.stdout:print("READY "+message,flush=True)
        else:
            listener.server_close();listener.secret=None;listener=None
            status.set(message);key.configure(state="normal");box.configure(state="readonly")
            button.configure(state="normal")
            if sys.stdout:print("NOT READY "+message,flush=True)
    def start():
        nonlocal listener
        value=key.get().strip()
        if not value or not value.isascii() or not value.isprintable() or " " in value:
            status.set("Please paste only your API key.");return
        try:listener=HTTPServer(("127.0.0.1",8767),Bridge)
        except OSError:
            status.set("Port 8767 busy. Close any other Speech bridge first.");return
        listener.session=secrets.token_hex(16)
        listener.provider="Lingolix";listener.resource=None;listener.auto_words=True
        listener.secret=value;listener.remaining=30;listener.next_call=0
        key.delete(0,"end");key.configure(state="disabled")
        button.configure(state="disabled");box.configure(state="disabled")
        status.set("Checking…")
        threading.Thread(target=test,args=(listener,choices[box.get()]),daemon=True).start()
        root.after(150,poll)
    button=ttk.Button(body,text="Allow automatic word scoring and start",command=start)
    button.pack(fill="x",pady=8,ipady=4)
    ttk.Label(body,textvariable=status,wraplength=492,foreground="#135867",font=("Segoe UI",10,"bold")).pack(anchor="w")
    root.mainloop()

if __name__=="__main__":run()
