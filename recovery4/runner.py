import ctypes as c
from ctypes import wintypes as t
import json, os, pathlib, shutil, sys, uuid
u=c.WinDLL("user32",use_last_error=True)
k=c.WinDLL("kernel32",use_last_error=True)
class Startup(c.Structure):
    _fields_=[("size",t.DWORD),("res",t.LPWSTR),("desktop",t.LPWSTR),("title",t.LPWSTR),("coords",t.DWORD*8),("show",t.WORD),("size2",t.WORD),("reserved",t.LPVOID),("io",t.HANDLE*3)]
class Proc(c.Structure):
    _fields_=[("process",t.HANDLE),("thread",t.HANDLE),("pid",t.DWORD),("tid",t.DWORD)]
u.CreateDesktopW.restype=t.HANDLE

base=pathlib.Path(__file__).resolve().parent
test=base / ("case-"+uuid.uuid4().hex)
test.mkdir()
exe=base / "Recover.exe"
def run(stage,expected=0):
    name="JingYuRecoveryTest"+uuid.uuid4().hex
    desk=u.CreateDesktopW(name,None,None,0,0x00c3,None)
    if not desk:raise c.WinError(c.get_last_error())
    si=Startup();pi=Proc()
    si.size=c.sizeof(si);si.desktop=name
    cmd=c.create_unicode_buffer('"'+str(exe)+'" '+stage)
    try:
        if not k.CreateProcessW(str(exe),cmd,None,None,False,0,None,str(test),c.byref(si),c.byref(pi)):
            raise c.WinError(c.get_last_error())
        process=t.HANDLE(pi.process)
        try:
            if k.WaitForSingleObject(process,38000)!=0: raise Exception('Timeout waiting for '+stage)
            code=t.DWORD()
            if not k.GetExitCodeProcess(process,c.byref(code)):raise c.WinError(c.get_last_error())
            if code.value!=expected:raise RuntimeError((stage,code.value,"expected",expected))
        finally:
            k.CloseHandle(process)
            k.CloseHandle(t.HANDLE(pi.thread))
    finally:
        u.CloseDesktop(t.HANDLE(desk))

def read(path):
    with path.open(encoding="utf-8-sig") as file:
        return json.load(file)
def verify(stage):
    run(stage)
    records=read(test/"studio-v4.json")["Log"]
    backup=read(test/"studio-v4.backup.json")
    assert len(records)==1,records
    item=records[0]
    assert item["Kind"]=="partial" and 0 < item["Seconds"] <= 10,item
    assert backup["Log"] == records
    assert not list(test.glob("pending-*.json"))
    print("PASS",stage,item,"backup size",len(backup["Log"]),flush=True)
    return item

print(test,flush=True)
run("start",77)
pending,=test.glob("pending-*.json")
checkpoint=pending.read_bytes()
print("Checkpoint",read(pending),flush=True)
original=verify("recover")
assert original==verify("repeat")
if "--replay" in sys.argv:
    pending.write_bytes(checkpoint)
    assert original==verify("replay")
print("PASS, no duplicate log entries",flush=True)
if "--corrupt" in sys.argv:
    main=test/"studio-v4.json"
    backup=test/"studio-v4.backup.json"
    main.write_text("{broken-test-history",encoding="utf-8")
    assert original==verify("repeat")
    preserved=list(test.glob("studio-v4.json.bad-*"))
    assert len(preserved)==1 and preserved[0].read_text(encoding="utf-8")=="{broken-test-history"
    print("PASS, restored from backup and preserved broken profile",flush=True)
    main.write_text("{broken-main",encoding="utf-8")
    backup.write_text("{broken-backup",encoding="utf-8")
    run("repeat")
    assert main.read_text(encoding="utf-8")=="{broken-main"
    assert backup.read_text(encoding="utf-8")=="{broken-backup"
    print("PASS, unreadable main+backup remain protected",flush=True)
