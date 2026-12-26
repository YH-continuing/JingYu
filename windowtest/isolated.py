import ctypes as c
from ctypes import wintypes as wt
import pathlib
import uuid
import sys
import tempfile
import time

class StartupInfo(c.Structure):
    _fields_ = [('size', wt.DWORD), ('reserved', wt.LPWSTR), ('desktop', wt.LPWSTR),
                ('title', wt.LPWSTR), ('coords', wt.DWORD * 8), ('show', wt.WORD),
                ('size2', wt.WORD), ('reserved2', wt.LPVOID), ('io', wt.HANDLE * 3)]

class ProcessInfo(c.Structure):
    _fields_ = [('process', wt.HANDLE), ('thread', wt.HANDLE), ('pid', wt.DWORD), ('tid', wt.DWORD)]

u = c.WinDLL('user32', use_last_error=True)
k = c.WinDLL('kernel32', use_last_error=True)
u.CreateDesktopW.restype = wt.HANDLE
u.CreateDesktopW.argtypes = (wt.LPCWSTR, wt.LPCWSTR, wt.LPVOID, wt.DWORD, wt.DWORD, wt.LPVOID)
k.CreateProcessW.argtypes = (wt.LPCWSTR,wt.LPWSTR,wt.LPVOID,wt.LPVOID,wt.BOOL,wt.DWORD,wt.LPVOID,
                              wt.LPCWSTR,c.POINTER(StartupInfo),c.POINTER(ProcessInfo))
root = pathlib.Path(__file__).resolve().parent
desktop = 'JingYuTest' + uuid.uuid4().hex
# No desktop switch and no keyboard or mouse events. Restrict the desktop to test processes.
desk = u.CreateDesktopW(desktop, None, None, 0, 0x00c3, None)
if not desk:
    raise c.WinError(c.get_last_error())
children = []

def create(program, working, number):
    si, pi = StartupInfo(), ProcessInfo()
    si.size = c.sizeof(si)
    si.desktop = desktop
    executable = str(root / program)
    cmd = c.create_unicode_buffer('"' + executable + '" ' + desktop + ' ' + str(number))
    if not k.CreateProcessW(executable, cmd, None, None, False, 0, None, str(working), c.byref(si), c.byref(pi)):
        raise c.WinError(c.get_last_error())
    k.CloseHandle(wt.HANDLE(pi.thread))
    children.append(wt.HANDLE(pi.process))
    return children[-1]

def run():
    with tempfile.TemporaryDirectory(prefix='isolated_', dir=root) as temp:
        working = pathlib.Path(temp)
        try:
            for n in range(4):
                create('StudyWindow%d.exe' % n, working, n)
            for i in range(200):
                if len(list(working.glob('ready*.txt'))) == 4:
                    break
                time.sleep(.05)
            else:
                raise RuntimeError('Isolated mock windows not ready')
            test = create('WindowTest.exe', working, 4)
            if k.WaitForSingleObject(test,24000) != 0:
                raise RuntimeError('Window test timed out')
            rc = wt.DWORD()
            if not k.GetExitCodeProcess(test,c.byref(rc)):
                raise c.WinError(c.get_last_error())
            return rc.value
        finally:
            (working / 'done').touch()
            for proc in children:
                k.WaitForSingleObject(proc, 1500)
                k.CloseHandle(proc)
try:
    sys.exit(run())
finally:
    u.CloseDesktop(wt.HANDLE(desk))
