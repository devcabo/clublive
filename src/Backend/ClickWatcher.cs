using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClubLive.Backend
{
    /// <summary>
    /// Escuta cliques do mouse (hook de baixo nivel). So informa a posicao;
    /// quem decide se foi no botao do Discord e o TrayApp.
    /// </summary>
    public sealed class ClickWatcher : IDisposable
    {
        public event Action<Point> Clicked;
        IntPtr hook = IntPtr.Zero;
        Native.LowLevelMouseProc proc;   // referencia guardada para o GC nao coletar

        public void Start()
        {
            proc = HookProc;
            hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Logger.Info("Não consegui escutar os cliques do mouse.");
        }

        IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && (int)wParam == Native.WM_LBUTTONUP)
            {
                var d = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                if ((d.flags & Native.LLMHF_INJECTED) == 0)   // ignora cliques feitos pelo proprio app
                {
                    Action<Point> h = Clicked;
                    if (h != null) { try { h(new Point(d.x, d.y)); } catch { } }
                }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        }
    }
}
