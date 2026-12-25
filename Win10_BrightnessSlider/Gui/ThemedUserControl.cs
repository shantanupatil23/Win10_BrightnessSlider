using System;
using System.Diagnostics; // Added for Debugger check
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Win10_BrightnessSlider.Gui
{
	public class ThemedUserControl : UserControl
	{
		// RESTORED: This flag lets you disable the border for embedded controls
		public bool DrawFrame_isEnabled { get; set; } = true;

		public Color FrameColor { get; set; } = Color.FromArgb(63, 63, 63);

		public bool IsFirstItem { get; set; }
		public bool IsLastItem { get; set; }

		public ThemedUserControl()
		{
			this.DoubleBuffered = true;
			this.Resize += (s, e) => this.Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);

			// This prevents the "Double Border" inside your wButton wrapper.
			if (!DrawFrame_isEnabled)
				return;


			var rect = this.ClientRectangle;
			rect.Width -= 1;
			rect.Height -= 1;

			Pen penToUse = new Pen(this.FrameColor, 1);
			
			if (Debugger.IsAttached) {
				penToUse = new Pen(Color.Orange, 1)
				{
					DashStyle = DashStyle.Custom,
					DashPattern = new float[] { 10, 10 }
				};
			}

			using (penToUse)
			{
				if (Form1.isWindows11)
				{
					DrawRoundedBorders(e.Graphics, penToUse, rect);
				}
				else
				{
					// Standard Win10 Lines
					e.Graphics.DrawLine(penToUse, 0, 0, rect.Width, 0);
					e.Graphics.DrawLine(penToUse, 0, 0, 0, rect.Height);
				}
			}
		}

		private void DrawRoundedBorders(Graphics g, Pen pen, Rectangle rect)
		{
			int radius = 8;
			int d = radius * 2;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			if (IsFirstItem && IsLastItem)
			{
				using (GraphicsPath path = DrawingFn.RoundedRect(rect, radius))
				{
					g.DrawPath(pen, path);
				}
				return;
			}

			using (GraphicsPath path = new GraphicsPath())
			{
				if (IsFirstItem)
				{
					// Left edge up to top-left arc -> top edge -> top-right arc -> right edge down
					path.AddLine(rect.Left, rect.Bottom, rect.Left, rect.Top + radius);
					path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
					path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
					path.AddLine(rect.Right, rect.Top + radius, rect.Right, rect.Bottom);
				}
				else if (IsLastItem)
				{
					// Left edge down to bottom-left arc -> bottom edge -> bottom-right arc -> right edge up
					path.AddLine(rect.Left, rect.Top, rect.Left, rect.Bottom - radius);
					path.AddArc(rect.Left, rect.Bottom - d, d, d, 180, -90);
					path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 90, -90);
					path.AddLine(rect.Right, rect.Bottom - radius, rect.Right, rect.Top);
				}
				else
				{
					// Middle items: side borders only for a unified flyout panel
					g.DrawLine(pen, rect.Left, rect.Top, rect.Left, rect.Bottom);
					g.DrawLine(pen, rect.Right, rect.Top, rect.Right, rect.Bottom);
					return;
				}

				g.DrawPath(pen, path);
			}
		}


	}
}