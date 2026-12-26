import ctypes as c, uuid, pathlib, sys
from ctypes import wintypes as t
u=c.WinDLL("user32",use_last_error=True)
k=c.WinDLL("kernel32",use_last_error=True)
class SI(c.Structure):
 _fields_=[("size",t.DWORD),("res",t.LPWSTR),("desktop",t.LPWSTR),("title",t.LPWSTR),("coords",t.DWORD*8),("show",t.WORD),("size2",t.WORD),("reserved",t.LPVOID),("io",t.HANDLE*3)]
class PI(c.Structure):
 _fields_=[("process",t.HANDLE),("thread",t.HANDLE),("pid",t.DWORD),("tid",t.DWORD)]
name="JingYuTest"+uuid.uuid4().hex
u.CreateDesktopW.restype=t.HANDLE
desk=u.CreateDesktopW(name,None,None,0,0x00c3,None)
if not desk:raise c.WinError(c.get_last_error())
si=SI();pi=PI()
si.size=c.sizeof(si);si.desktop=name
if not k.CreateProcessW(str(pathlib.Path('integration.exe').resolve()),None,None,None,False,0,None,None,c.byref(si),c.byref(pi)):raise c.WinError(c.get_last_error())
process=t.HANDLE(pi.process)
if k.WaitForSingleObject(process,85000)!=0: raise Exception('Timeout')
code=t.DWORD()
k.GetExitCodeProcess(process,c.byref(code))
k.CloseHandle(process)
k.CloseHandle(t.HANDLE(pi.thread))
u.CloseDesktop(t.HANDLE(desk))
sys.exit(code.value)

