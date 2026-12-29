using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using rtsp_camera_viewer_common;

namespace rtsp_camera_viewer
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }


        private bool CamerasEnabled = false;



        private VideoView[] vlc_list;
        WindowsAPI WPAI;

        


        private void Form1_Load(object sender, EventArgs e)
        {
            //Failures here may indicate 32-bit build in use.

            try
            {
                ConfigLoader.VlcInit();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Check VLC is installed, or copy libvlccore and libvlc DLL files to the running directory. Exception intializing vlc core: " + ex.ToString());
                Application.Exit();
                return;

            }

            WindowState = FormWindowState.Maximized;

            try
            {
                LoadVideoStreams();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to load a list of cameras, check config.ini or SQL. \n" + ex.Message);
                Application.Exit();
                return;
            }

            WPAI = new WindowsAPI(this);
            WPAI.StartMouseHook();
            tmrWatch.Enabled = true;

        }


        public void LoadVideoStreams()
        {
            ConfigLoader.LoadStreamList();
            if (ConfigLoader.UsingCachedSources)
            {
                Text += " (SQL unavailable - using cached camera list)";
            }

            //Init objects.
            vlc_list = new VideoView[ConfigLoader.CameraSourceList.Count];

            if (ConfigLoader.AutoStart)
            {
                RefreshCameras();
                VlcResize();
            }

            //Optional add ways to load camera feeds.
        }

        public void RefreshCameras()
        {
            CameraOff();
            CamerasEnabled = true;
            for (int Index = 0; Index < ConfigLoader.CameraSourceList.Count; Index++)
            {
                RefreshCamera(Index);
            }
            VlcResize();
        }

        public void RefreshCamera(int Index)
        {
            CameraInfo Camera = ConfigLoader.CameraSourceList[Index];

            // Heavy VLC init can run on background thread.
            LibVLC _LibVLC = new LibVLC(Camera.GetVlcArgs().ToArray());
            MediaPlayer player = new MediaPlayer(_LibVLC);
            player.Media = new Media(_LibVLC, Camera.Address, FromType.FromLocation);

            // VideoView is a WinForms control — must be created and wired on the UI thread.
            Program.frm1.Invoke(new System.Windows.Forms.MethodInvoker(delegate
            {
                vlc_list[Index] = new VideoView();
                vlc_list[Index].MediaPlayer = player;
                Controls.Add(vlc_list[Index]);
            }));

            player.Volume = 0;
            player.Play();
        }


        public void VlcResize()
        {
            if (vlc_list == null || vlc_list.Length == 0)
            {
                return; // skip if not active
            }

            ResetZoom();

            // Re-enable audio if swapping from fullscreen.
            foreach (VideoView Cam in vlc_list)
            {
                Cam.Visible = true;
                Cam.MediaPlayer.Volume = ConfigLoader.AudioEnabled ? 100 : 0;
                Cam.BringToFront();
            }
            ConfigLoader.FullScreenSize = false; // Clear fullscreen property.

            int LocX = ConfigLoader.LocXStart;
            int LocY = ConfigLoader.LocYStart;

            // Set number of columns for land/port.
            //            int ConfigLoader.MaxColumns = MaxCols;
            /*
            if (Width > Height)
            {
                // Landscape
                ConfigLoader.MaxColumns = 3;
            }
            */

            int MaxRows = ConfigLoader.GetRowCount();
            int MaxCells = ConfigLoader.GetCellCount();

            // Camera Ratio 16:9 - Calculate ratio:
            double MaxHeight = (Height - (LocY + 50)) / MaxRows / 9d; // Divide height by number of rows (rounded up), total size minus start Y offset.
            double MaxWidth = (Width - (LocX + 50)) / (double)ConfigLoader.MaxColumns / 16d;

            int RatioMultiY = (int)Math.Round(MaxHeight); // Size by availble height.
            int RatioMultiX = (int)Math.Round(MaxWidth); // Size by available width.

            int RatioMulti = Math.Min(RatioMultiY, RatioMultiX); // Pick lowest ratio to ensure does not go over edge.
            Size ViewSize = new Size(RatioMulti * 16, RatioMulti * 9);

            int ColumnCount = 0;
            int RowCount = 1;
            List<int> SkipCells = new List<int>();
            int SkippedCells = 0;

            for (int i = 0; i < MaxCells; i++) //Loop through each cell position.
            {
                if (!SkipCells.Contains(i))
                {
                    int vi = i - SkippedCells;
                    if (vi >= ConfigLoader.CameraSourceList.Count)
                    {
                        continue; //avoid index exception.
                    }
                    if (ConfigLoader.CameraSourceList[vi].Rotate == 90 || ConfigLoader.CameraSourceList[vi].Rotate == 270)
                    {
                        //Span up to 3 rows when rotated.
                        int spanSize = 3;
                        if (MaxRows < spanSize)
                        {
                            spanSize = MaxRows;
                        }


                        if (spanSize == 2)
                        {
                            SkipCells.Add(i + ConfigLoader.MaxColumns);
                            MaxCells++;
                        }
                        else if (spanSize == 3)
                        {
                            SkipCells.Add(i + ConfigLoader.MaxColumns);
                            SkipCells.Add(i + (ConfigLoader.MaxColumns * 2));
                            MaxCells += 2;
                        }

                        vlc_list[vi].Size = new Size(ViewSize.Width, (ViewSize.Height * spanSize));
                    }
                    else
                    {
                        vlc_list[vi].Size = ViewSize;
                    }
                    vlc_list[vi].Location = new Point(LocX, LocY);
                }
                else
                {
                    SkippedCells++;
                }
                LocX += ViewSize.Width;
                ColumnCount++;
                if (ColumnCount == ConfigLoader.MaxColumns) //Next row.
                {
                    RowCount++;
                    LocY += ViewSize.Height + 5; //5px split between panels.
                    ColumnCount = 0;
                    LocX = ConfigLoader.LocXStart;
                }
            }

            btnAudio.BringToFront();
            btnRefresh.BringToFront();
            btnOff.BringToFront();
            btnSettings.BringToFront();
            btnM.BringToFront();

        }

        private void EnableFullScreen(VideoView vlc_control)
        {
            foreach (VideoView Cam in vlc_list)
            {
                if (!ReferenceEquals(Cam, vlc_control))
                {
                    Cam.Visible = false;
                    Cam.MediaPlayer.Volume = 0;
                }
            }
            vlc_control.Visible = true;
            vlc_control.Location = new Point(20, 50);
            vlc_control.Size = new Size(this.Width - 70, this.Height - 90);
            vlc_control.MediaPlayer.Volume = ConfigLoader.AudioEnabled ? 100 : 0;
            ConfigLoader.FullScreenSize = true;
        }


        private const double ZoomStep = 1.25; // Zoom change per wheel notch.
        private const double ZoomMax = 10;
        private const int WheelNotch = 120; // Windows WHEEL_DELTA.

        private static readonly RectangleF WholeFrame = new RectangleF(0, 0, 1, 1);

        private double ZoomLevel = 1;
        private RectangleF ZoomView = WholeFrame; // Visible part of the frame, as fractions of its size.
        private PointF ZoomFocus; // Spot on the frame being zoomed, as fractions of its size.
        private Point ZoomCursor; // Cursor position ZoomFocus was taken from.
        private int WheelRemainder = 0;

        private VideoView DragCam; // Camera being dragged, null when not dragging.
        private VideoTrack DragTrack;
        private Point DragCursor; // Cursor and view when the drag started.
        private RectangleF DragView;

        // Zoom towards/away from the spot under the cursor. ClientPoint is relative to the form's client area.
        // Scrolling up over the grid opens that camera, scrolling down when fully zoomed out returns to the grid.
        public void ScrollCamera(Point ClientPoint, int Delta)
        {
            if (!CamerasEnabled || !IsCameraArea(ClientPoint))
            {
                return;
            }

            // Touchpads and smooth wheels send partial notches.
            if (Math.Sign(Delta) != Math.Sign(WheelRemainder))
            {
                WheelRemainder = 0;
            }
            WheelRemainder += Delta;
            int Notches = WheelRemainder / WheelNotch;
            WheelRemainder -= Notches * WheelNotch;
            if (Notches == 0)
            {
                return;
            }

            VideoView Cam;
            if (!ConfigLoader.FullScreenSize)
            {
                Cam = CameraAt(ClientPoint);
                if (Notches < 0 || Cam == null)
                {
                    return;
                }
                SetZoomFocus(Cam, ClientPoint);
                EnableFullScreen(Cam);
                return;
            }

            Cam = vlc_list.FirstOrDefault(c => c.Visible);
            if (Cam == null)
            {
                return;
            }
            if (Notches < 0 && ZoomLevel == 1)
            {
                VlcResize();
                return;
            }
            if (!TryGetVideoTrack(Cam, out VideoTrack Track))
            {
                return; // Video size not known yet.
            }

            // Hold the same spot until the mouse moves, the frame edges can stop it from sitting under the cursor.
            if (Math.Abs(ClientPoint.X - ZoomCursor.X) > 3 || Math.Abs(ClientPoint.Y - ZoomCursor.Y) > 3)
            {
                SetZoomFocus(Cam, ClientPoint);
            }

            ZoomLevel = Math.Clamp(ZoomLevel * Math.Pow(ZoomStep, Notches), 1, ZoomMax);
            if (ZoomLevel < 1.01)
            {
                ZoomLevel = 1; // Absorb rounding from stepping in and out.
            }

            // The black bars around the video are used up first as it grows.
            SizeF Fitted = FitSize(FrameSize(Cam, Track), Cam.Size);
            float ViewW = (float)Math.Min(1, Cam.Width / (Fitted.Width * ZoomLevel));
            float ViewH = (float)Math.Min(1, Cam.Height / (Fitted.Height * ZoomLevel));
            float DrawnW = (float)(Fitted.Width * ZoomLevel * ViewW);
            float DrawnH = (float)(Fitted.Height * ZoomLevel * ViewH);
            float CursorX = Math.Clamp((ClientPoint.X - Cam.Left - (Cam.Width - DrawnW) / 2) / DrawnW, 0, 1);
            float CursorY = Math.Clamp((ClientPoint.Y - Cam.Top - (Cam.Height - DrawnH) / 2) / DrawnH, 0, 1);

            ZoomView = new RectangleF(
                Math.Clamp(ZoomFocus.X - CursorX * ViewW, 0, 1 - ViewW),
                Math.Clamp(ZoomFocus.Y - CursorY * ViewH, 0, 1 - ViewH),
                ViewW, ViewH);

            ApplyZoomView(Cam, Track);

            if (DragCam != null)
            {
                StartDrag(ClientPoint); // Carry on dragging from the new zoom.
            }
        }

        // Hold and drag to move around while zoomed in.
        public void StartDrag(Point ClientPoint)
        {
            DragCam = null;
            if (!CamerasEnabled || !ConfigLoader.FullScreenSize || ZoomLevel == 1 || !IsCameraArea(ClientPoint))
            {
                return;
            }
            VideoView Cam = vlc_list.FirstOrDefault(c => c.Visible);
            if (Cam == null || !TryGetVideoTrack(Cam, out DragTrack))
            {
                return;
            }
            DragCam = Cam;
            DragCursor = ClientPoint;
            DragView = ZoomView;
        }

        public void MoveDrag(Point ClientPoint)
        {
            if (DragCam == null)
            {
                return;
            }

            // The whole frame at this zoom, in pixels. The view moves opposite to the mouse so the picture follows it.
            SizeF Fitted = FitSize(FrameSize(DragCam, DragTrack), DragCam.Size);
            float MovedX = (float)((ClientPoint.X - DragCursor.X) / (Fitted.Width * ZoomLevel));
            float MovedY = (float)((ClientPoint.Y - DragCursor.Y) / (Fitted.Height * ZoomLevel));
            RectangleF View = new RectangleF(
                Math.Clamp(DragView.X - MovedX, 0, 1 - DragView.Width),
                Math.Clamp(DragView.Y - MovedY, 0, 1 - DragView.Height),
                DragView.Width, DragView.Height);
            if (View == ZoomView)
            {
                return;
            }
            ZoomView = View;
            ApplyZoomView(DragCam, DragTrack);
            SetZoomFocus(DragCam, ClientPoint); // Scrolling next zooms on what is now under the cursor.
        }

        public void EndDrag()
        {
            DragCam = null;
        }

        private void ApplyZoomView(VideoView Cam, VideoTrack Track)
        {
            if (ZoomLevel == 1)
            {
                Cam.MediaPlayer.CropGeometry = null;
                return;
            }

            // Crop is given as left+top+right+bottom margins. VLC 3 misreads the WxH+X+Y form when X or Y is not 0.
            // VLC scales the margins from the source size, even when the transform filter has rotated the frame.
            int CropLeft = (int)(ZoomView.Left * Track.Width);
            int CropTop = (int)(ZoomView.Top * Track.Height);
            int CropRight = (int)((1 - ZoomView.Right) * Track.Width);
            int CropBottom = (int)((1 - ZoomView.Bottom) * Track.Height);
            Cam.MediaPlayer.CropGeometry = $"{CropLeft}+{CropTop}+{CropRight}+{CropBottom}";
        }

        private void ResetZoom()
        {
            EndDrag();
            if (ZoomLevel != 1)
            {
                foreach (VideoView Cam in vlc_list)
                {
                    Cam.MediaPlayer.CropGeometry = null;
                }
            }
            ZoomLevel = 1;
            ZoomView = WholeFrame;
        }

        // Record which spot on the frame is under the cursor.
        private void SetZoomFocus(VideoView Cam, Point ClientPoint)
        {
            SizeF Drawn = Cam.Size;
            if (TryGetVideoTrack(Cam, out VideoTrack Track))
            {
                SizeF Frame = FrameSize(Cam, Track);
                Drawn = FitSize(new SizeF(Frame.Width * ZoomView.Width, Frame.Height * ZoomView.Height), Cam.Size);
            }
            float X = Math.Clamp((ClientPoint.X - Cam.Left - (Cam.Width - Drawn.Width) / 2) / Drawn.Width, 0, 1);
            float Y = Math.Clamp((ClientPoint.Y - Cam.Top - (Cam.Height - Drawn.Height) / 2) / Drawn.Height, 0, 1);
            ZoomFocus = new PointF(ZoomView.X + X * ZoomView.Width, ZoomView.Y + Y * ZoomView.Height);
            ZoomCursor = ClientPoint;
        }

        private static bool TryGetVideoTrack(VideoView Cam, out VideoTrack Track)
        {
            using (Media media = Cam.MediaPlayer.Media)
            {
                foreach (MediaTrack t in media?.Tracks ?? Array.Empty<MediaTrack>())
                {
                    if (t.TrackType == TrackType.Video && t.Data.Video.Width > 0 && t.Data.Video.Height > 0)
                    {
                        Track = t.Data.Video;
                        return true;
                    }
                }
            }
            Track = default;
            return false;
        }

        // Frame size as displayed, allowing for non-square pixels and rotation.
        private SizeF FrameSize(VideoView Cam, VideoTrack Track)
        {
            float Width = Track.Width;
            if (Track.SarNum > 0 && Track.SarDen > 0)
            {
                Width = Width * Track.SarNum / Track.SarDen;
            }
            bool Rotated = ConfigLoader.CameraSourceList[Array.IndexOf(vlc_list, Cam)].GetRotateBlock();
            return Rotated ? new SizeF(Track.Height, Width) : new SizeF(Width, Track.Height);
        }

        // Largest size with the shape of Content that fits in Area, which is how VLC draws the video.
        private static SizeF FitSize(SizeF Content, SizeF Area)
        {
            float Scale = Math.Min(Area.Width / Content.Width, Area.Height / Content.Height);
            return new SizeF(Content.Width * Scale, Content.Height * Scale);
        }


        //Individual VideoView audio has known bug with VLC3.
        //https://code.videolan.org/videolan/vlc/-/issues/28194
        //Workaround to apply --aout=directsound will not work in VLC4.
        private void btnAudio_Click(object sender, EventArgs e)
        {
            if (ConfigLoader.AudioEnabled == true)
            {
                //Disable Audio.
                ConfigLoader.AudioEnabled = false;
                btnAudio.Text = "Enable Audio";
                foreach (VideoView cam in vlc_list)
                {
                    cam.MediaPlayer.Volume = 0;
                }
            }
            else
            {
                //Enable Audio.
                ConfigLoader.AudioEnabled = true;
                btnAudio.Text = "Disable Audio";
                if (ConfigLoader.FullScreenSize)
                {
                    vlc_list.FirstOrDefault(cam => cam.Visible).MediaPlayer.Volume = 100;
                }
                else
                {
                    foreach (VideoView cam in vlc_list)
                    {
                        cam.MediaPlayer.Volume = 100;
                    }
                }
            }

        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            CameraOff();
            CamerasEnabled = true;

            await Task.Run(() =>
            {
                for (int Index = 0; Index < ConfigLoader.CameraSourceList.Count; Index++)
                    RefreshCamera(Index);
            });

            VlcResize();
        }

        private void btnOff_Click(object sender, EventArgs e)
        {
            CameraOff();
        }


        public void CameraOff()
        {
            CamerasEnabled = false;
            for (int Index = 0; Index < vlc_list.Length; Index++)
            {
                CameraOff(Index);
            }
        }
        public void CameraOff(int Index)
        {
            if (vlc_list[Index] == null)
            {
                return;
            }
            vlc_list[Index].MediaPlayer.Dispose();
            vlc_list[Index].Dispose();
            Controls.Remove(vlc_list[Index]);
        }



        private void tmrRefresh_Tick(object sender, EventArgs e)
        {
            RefreshCameras();
        }


        // ClientPoint is relative to the form's client area, the same as the camera panel locations.
        // Left click opens a camera from the grid, or starts a drag when one is already open.
        public void LeftClickCamera(Point ClientPoint)
        {
            if (ConfigLoader.FullScreenSize)
            {
                StartDrag(ClientPoint);
                return;
            }

            if (!CamerasEnabled || !IsCameraArea(ClientPoint))
            {
                return;
            }

            VideoView Cam = CameraAt(ClientPoint);
            if (Cam != null)
            {
                EnableFullScreen(Cam);
            }
        }

        // Right click returns to the grid.
        public void RightClickCamera(Point ClientPoint)
        {
            if (CamerasEnabled && ConfigLoader.FullScreenSize && IsCameraArea(ClientPoint))
            {
                VlcResize();
            }
        }

        // Inside the form and not on one of the buttons, which can overlap the cameras.
        private bool IsCameraArea(Point ClientPoint)
        {
            if (vlc_list.Any(c => c == null || c.IsDisposed))
            {
                return false; // Cameras still loading.
            }
            return ClientRectangle.Contains(ClientPoint) && !(GetChildAtPoint(ClientPoint) is Button);
        }

        private VideoView CameraAt(Point ClientPoint)
        {
            return vlc_list.FirstOrDefault(c => c.Bounds.Contains(ClientPoint));
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            if (!CamerasEnabled) return;
            VlcResize();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (WPAI != null)
            {
                WPAI.StopMouseHook();
            }
        }


        bool FullScreenMode = false;
        private void btnM_Click(object sender, EventArgs e)
        {
            int taskBarHandle = (int)WindowsAPI.FindWindow("Shell_TrayWnd", "");

            if (FullScreenMode)
            {
                FullScreenMode = false;
                // Change to normal mode.
                WindowState = FormWindowState.Maximized;
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowsAPI.ShowWindow(taskBarHandle, WindowsAPI.SW.SW_SHOW);
            }
            else
            {
                FullScreenMode = true;
                // Change to fullscreen.
                WindowState = FormWindowState.Maximized;
                FormBorderStyle = FormBorderStyle.None;

                this.Bounds = Screen.PrimaryScreen.Bounds;
                WindowsAPI.SetWindowPos(this.Handle, WindowsAPI.HWND_TOP, 0, 0, Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height, WindowsAPI.SWP_SHOWWINDOW);

                //Hide taskbar
                WindowsAPI.ShowWindow(taskBarHandle, WindowsAPI.SW.SW_HIDE);
            }
        }



        private void tmrWatch_Tick(object sender, EventArgs e)
        {
            if (!CamerasEnabled)
            {
                return;
            }
            for (int index = 0; index < vlc_list.Length; index++)
            {
                try
                {
                    if (!vlc_list[index].MediaPlayer.IsPlaying)
                    {
                        Logger.LogMessage("Camera not playing - refreshing source: " + index.ToString());
                        CameraOff(index);
                        RefreshCamera(index);
                        VlcResize();
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogMessage("Failed to refresh camera: " + ex.Message);
                }

            }
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            ConfigLoader.OpenSettingsApp();
        }
    }
}
