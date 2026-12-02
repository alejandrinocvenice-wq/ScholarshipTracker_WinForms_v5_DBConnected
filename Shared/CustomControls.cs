using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScholarshipTracker.WinForms.Shared
{
    public class PillButton : Button
    {
        private Color _fillColor = Color.FromArgb(99, 71, 232);

        public Color FillColor
        {
            get => _fillColor;
            set
            {
                _fillColor = value;
                Invalidate();
            }
        }

        public PillButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Height = 36;
            Font = new Font("Segoe UI", 10F);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (var brush = new SolidBrush(_fillColor))
            {
                int cornerRadius = Height / 2;
                var path = GetRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), cornerRadius);
                e.Graphics.FillPath(brush, path);
            }

            using (var pen = new Pen(_fillColor))
            {
                int cornerRadius = Height / 2;
                var path = GetRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), cornerRadius);
                e.Graphics.DrawPath(pen, path);
            }

            using (var brush = new SolidBrush(ForeColor))
            using (var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.None
            })
            {
                var textBounds = new RectangleF(10, 2, Math.Max(0, Width - 20), Math.Max(0, Height - 4));
                e.Graphics.DrawString(Text, Font, brush, textBounds, format);
            }
        }

        private GraphicsPath GetRoundedRectangle(Rectangle rect, int cornerRadius)
        {
            var path = new GraphicsPath();
            int diameter = cornerRadius * 2;

            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }
    }

    public class RoundedCardPanel : Panel
    {
        private int _cornerRadius = 12;
        private Color _borderColor = Color.FromArgb(226, 230, 240);
        private Color _fillColor = Color.White;

        public int CornerRadius
        {
            get => _cornerRadius;
            set
            {
                _cornerRadius = value;
                Invalidate();
            }
        }

        public Color BorderColor
        {
            get => _borderColor;
            set
            {
                _borderColor = value;
                Invalidate();
            }
        }

        public Color FillColor
        {
            get => _fillColor;
            set
            {
                _fillColor = value;
                BackColor = value;
                Invalidate();
            }
        }

        public RoundedCardPanel()
        {
            BackColor = _fillColor;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);

            using (var brush = new SolidBrush(_fillColor))
            {
                var path = GetRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), _cornerRadius);
                e.Graphics.FillPath(brush, path);
            }

            using (var pen = new Pen(_borderColor, 1))
            {
                var path = GetRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), _cornerRadius);
                e.Graphics.DrawPath(pen, path);
            }

            base.OnPaint(e);
        }

        private GraphicsPath GetRoundedRectangle(Rectangle rect, int cornerRadius)
        {
            var path = new GraphicsPath();
            int diameter = cornerRadius * 2;

            if (diameter > Math.Min(rect.Width, rect.Height))
                diameter = Math.Min(rect.Width, rect.Height);

            int radius = diameter / 2;

            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }
    }
}
