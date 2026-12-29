using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace rtsp_camera_viewer
{
    public class WindowsAPI
    {
        Form1 localForm;
        public WindowsAPI(Form1 form)
        {
            localForm = form;
        }


        [DllImport("user32.dll")]
        public static extern int ShowWindow(int hwnd, SW command);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public const int SWP_SHOWWINDOW = 0x0040;
        public static readonly IntPtr HWND_TOP = new IntPtr(0);

        public enum SW
        {
            SW_HIDE = 0,
            SW_SHOW = 5
        }


        // Constants for mouse events
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x200;
        private const int WM_LBUTTONDOWN = 0x201;
        private const int WM_LBUTTONUP = 0x202;
        private const int WM_RBUTTONDOWN = 0x204;
        private const int WM_MOUSEWHEEL = 0x20A;

        // Structure to hold information about the mouse event
        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public Point pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }


        // Delegate for the mouse hook procedure
        private delegate IntPtr MouseHookDelegate(int nCode, IntPtr wParam, IntPtr lParam);

        // Handle for the mouse hook
        private IntPtr mouseHookHandle;

        private bool leftHeld = false;
        private bool movePending = false;

        // Mouse hook procedure
        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                bool isLeftClick = wParam == new IntPtr(WM_LBUTTONDOWN);
                bool isWheel = wParam == new IntPtr(WM_MOUSEWHEEL);

                bool isRightClick = wParam == new IntPtr(WM_RBUTTONDOWN);

                if (wParam == new IntPtr(WM_LBUTTONUP) && leftHeld)
                {
                    // Released anywhere, even outside the form.
                    leftHeld = false;
                    localForm.BeginInvoke(new MethodInvoker(localForm.EndDrag));
                }
                else if (wParam == new IntPtr(WM_MOUSEMOVE) && leftHeld && !movePending)
                {
                    // The cursor has not moved yet at this point, so read it when handled. One queued move is enough.
                    movePending = true;
                    localForm.BeginInvoke(new MethodInvoker(delegate
                    {
                        movePending = false;
                        localForm.MoveDrag(localForm.PointToClient(Cursor.Position));
                    }));
                }

                if ((isLeftClick || isRightClick || isWheel) && GetForegroundWindow() == localForm.Handle)
                {
                    MSLLHOOKSTRUCT mouseStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    int wheelDelta = (short)(mouseStruct.mouseData >> 16); // Signed high word.

                    // The hook's own point ignores display scaling, Cursor.Position matches the form's coordinates.
                    Point clientPoint = localForm.PointToClient(Cursor.Position);

                    if (isLeftClick)
                    {
                        leftHeld = true;
                    }

                    // Windows drops hooks that are slow to return, so handle it afterwards.
                    localForm.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (isWheel)
                        {
                            localForm.ScrollCamera(clientPoint, wheelDelta);
                        }
                        else if (isLeftClick)
                        {
                            localForm.LeftClickCamera(clientPoint);
                        }
                        else
                        {
                            localForm.RightClickCamera(clientPoint);
                        }
                    }));
                }
            }
            return CallNextHookEx(mouseHookHandle, nCode, wParam, lParam);
        }

        // Import the SetWindowsHookEx function from user32.dll
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, MouseHookDelegate lpfn, IntPtr hMod, uint dwThreadId);

        // Import the UnhookWindowsHookEx function from user32.dll
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        // Import the CallNextHookEx function from user32.dll
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        // Import the GetCurrentThreadId function from kernel32.dll
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint GetCurrentThreadId();

        // Import the GetModuleHandle function from kernel32.dll
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        // Start the mouse hook
        private MouseHookDelegate _mouseHookDelegate;
        public void StartMouseHook()
        {
            _mouseHookDelegate = new MouseHookDelegate(MouseHookProc);
            IntPtr hMod = GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
            mouseHookHandle = SetWindowsHookEx(WH_MOUSE_LL, _mouseHookDelegate, hMod, 0U);
        }

        // Stop the mouse hook
        public void StopMouseHook()
        {
            if (mouseHookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(mouseHookHandle);
                mouseHookHandle = IntPtr.Zero;
            }
        }




        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        // Function to find a window by its title
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);




    }
}
