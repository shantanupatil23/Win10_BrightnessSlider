using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using System.Threading;
using System.Drawing.Drawing2D;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

namespace Win10_BrightnessSlider
{
    [JsonObject(MemberSerialization.OptIn)] //newtonsoft Json Ignore All Prop/field
    public partial class uc_brSlider3 : Gui.ThemedUserControl, Iuc_brSlider
    {
        public RichInfoScreen riScreen { get; set; }


        public static bool tracker_jumpToValue_enabled = true;

        private bool _useAcrylicGlass = false;
        /// <summary>
        /// When true, hides GDI child Labels/PictureBox (which lose alpha on DWM glass)
        /// and paints them cleanly with GDI+ in OnPaint.
        /// </summary>
        public bool UseAcrylicGlass
        {
            get => _useAcrylicGlass;
            set
            {
                _useAcrylicGlass = value;
                lbl_Name.Visible = !value;
                lbl_value.Visible = !value;
                pictureBox1.Visible = !value;
                Invalidate();
            }
        }

        public uc_brSlider3()
        {
            InitializeComponent();
            DoubleBuffered = true;

            trackBar1.Scroll += trackBar1_Scroll;
            trackBar1.MouseWheel += TrackBar1_MouseWheel;

            trackBar1.MouseUp += TrackBar1_MouseUp;
            trackBar1.MouseDown += TrackBar1_MouseDown;

            

            lbl_value.TextChanged += Label1_TextChanged;

            trackBar1.SmallChange = 5;
            trackBar1.LargeChange = 5;
            trackBar1.Minimum = 0;
            trackBar1.Maximum = 100;

            if (tracker_jumpToValue_enabled)
            {
                trackBar1.LargeChange = 0;
            }


            if (Debugger.IsAttached)  {
               // trackBar1.BackColor = Color.Red;
            }

            Disposed += Uc_brSlider_Disposed;
        }

        private void uc_brSlider3_Load(object sender, EventArgs e) { }

        //private void TrackBar1_KeyPress(object sender, KeyPressEventArgs e) {
        //    Slider_SetBrightness_UP();
        //}

        //private void TrackBar1_KeyDown(object sender, KeyEventArgs e) {
        //    Slider_SetBrightness_UP();
        //}





        private void Uc_brSlider_Disposed(object sender, EventArgs e)
        {
            pictureBox1.Image?.Dispose();
            riScreen = null;
        }

        bool _isMouseDown { get; set; } = false;
        private void TrackBar1_MouseDown(object sender, MouseEventArgs e) => _isMouseDown = true;
        private void TrackBar1_MouseUp(object sender, MouseEventArgs e) => _isMouseDown = false;

        private void TrackBar1_MouseWheel(object sender, MouseEventArgs e)
        {
            trackBar1_Scroll(null, null);
            //if (e.Delta > 0)  Slider_SetBrightness_UP() else  Slider_SetBrightness_DOWN();
        }

        private void trackBar1_Scroll(object sender, EventArgs e)
        {
            var safevalue = (int)MathFn.Clamp(trackBar1.Value, trackBar1.Minimum, trackBar1.Maximum); //without this. trackbar goes into negatives.
            var val = riScreen.SetBrightness((int)safevalue, _isMouseDown);
            if (val != -1)
            {
                lbl_value.Text = val + "";
                if (_useAcrylicGlass) Invalidate();
                (this.FindForm() as Form1)?.NotifyManualBrightnessAdjustment(val);
            }
        }

        // value 0 to 100, REQUİRES GUİ - made these 3 for mouse hover on notify-rect
        public void Slider_SetBrightness(int value  )
        {
            var safevalue = (int)MathFn.Clamp(value, trackBar1.Minimum, trackBar1.Maximum); //without this. trackbar goes into negatives.
            var val = riScreen.SetBrightness(safevalue, _isMouseDown:false);
            if (val != -1)
            {
                lbl_value.Text = val + "";
                trackBar1.Value = val;
                (this.FindForm() as Form1)?.NotifyManualBrightnessAdjustment(val);
            }
        }
        public void Slider_SetBrightness_UP()
        {
            var newValue = trackBar1.Value + trackBar1.SmallChange;
            Slider_SetBrightness((int)newValue);
        }
        public void Slider_SetBrightness_DOWN()
        {
            var newValue = trackBar1.Value - trackBar1.SmallChange;
            Slider_SetBrightness((int)newValue);
        }

     

        public void UpdateSliderControl()
        {
            int val = riScreen.GetBrightness();

            lbl_value.Text = val + "";
            if (val != -1)
                trackBar1.Value = val;
            if (_useAcrylicGlass)
                Invalidate();
        }

        public void Set_MonitorName(string monitorName)
        {
            lbl_Name.Text = monitorName;
            if (_useAcrylicGlass)
                Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_useAcrylicGlass)
            {
                e.Graphics.Clear(Color.FromArgb(0, 0, 0, 0));
                return;
            }
            base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (!_useAcrylicGlass)
                return;

            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

            if (pictureBox1.Image != null)
            {
                e.Graphics.DrawImage(pictureBox1.Image, pictureBox1.Bounds);
            }

            if (!string.IsNullOrEmpty(lbl_Name.Text))
            {
                using (var nameBrush = new SolidBrush(Color.FromArgb(215, lbl_Name.ForeColor)))
                {
                    e.Graphics.DrawString(lbl_Name.Text, lbl_Name.Font, nameBrush, lbl_Name.Location);
                }
            }

            if (!string.IsNullOrEmpty(lbl_value.Text))
            {
                using (var valBrush = new SolidBrush(Color.FromArgb(255, lbl_value.ForeColor)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    var valRect = new RectangleF(
                        trackBar1.Right + 2,
                        lbl_value.Top,
                        Math.Max(30, this.ClientSize.Width - trackBar1.Right - 20),
                        lbl_value.Height);
                    e.Graphics.DrawString(lbl_value.Text, lbl_value.Font, valBrush, valRect, sf);
                }
            }
        }


        public string NotifyIconText => " " + riScreen.avail_MonitorName + " : " + lbl_value.Text + "%";

        public RichInfoScreen richInfoScreen { 
            get => throw new NotImplementedException(); 
            set => throw new NotImplementedException(); 
        }

        private void Label1_TextChanged(object sender, EventArgs e)
        {
            Task.Run(() =>  {
                try
                {
                    var f1 = (this.FindForm() as Form1); //after slider scroll ends, upate text

                    ////slider with buttons
                    //if (f1 is null)
                    //    f1 = (this.Parent.FindForm() as Form1); //after slider scroll ends, upate text
                    
                    f1?.Invoke((Action)delegate {
                        f1?.GUI_Update_NotifyIconText();
                    });
                    
                }
                catch (Exception ex)
                {
                    RamLogger.Log("  @Label1_TextChanged . not important. ignore this \r\n\r\n" + ex);
                }


            });
        }

       



    }
}
