using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FocusLock
{
    internal static class Theme
    {
        internal static readonly Color Paper = Color.FromArgb(244,248,247);
        internal static readonly Color Ink = Color.FromArgb(19,50,48);
        internal static readonly Color Gray = Color.FromArgb(83,109,105);
        internal static readonly Color Green = Color.FromArgb(8,117,98);
        internal static readonly Color Mint = Color.FromArgb(166,242,206);

        internal static GraphicsPath Shape(int x, int y, int w, int h, int r)
        {
            var p = new GraphicsPath();
            int d = 2*r;
            p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }

        internal static void Fill(Graphics g, Color c, int x, int y, int w, int h, int r)
        {
            using (var path=Shape(x,y,w,h,r))
            using (var brush=new SolidBrush(c)) g.FillPath(brush,path);
        }

        internal static void Text(Graphics g, string text, int x, int y, float size, Color color, bool bold=false)
        {
            using (var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using (var brush=new SolidBrush(color))
                g.DrawString(text,font,brush,x,y,StringFormat.GenericTypographic);
        }

        internal static void Moon(Graphics g, int x, int y, int d, Color sky)
        {
            using (var light=new SolidBrush(Color.FromArgb(255,234,178)))
                g.FillEllipse(light,x,y,d,d);
            using (var shade=new SolidBrush(sky))
                g.FillEllipse(shade,x+d*31/100,y-d*17/100,d*9/10,d*9/10);
            Star(g,x+d*84/100,y+d*20/100,d/7);
        }

        private static void Star(Graphics g,int x,int y,int s)
        {
            int a=Math.Max(1,s/4);
            g.FillPolygon(Brushes.LemonChiffon,new[] {new Point(x,y-s),new Point(x+a,y-a),
                new Point(x+s,y),new Point(x+a,y+a),new Point(x,y+s),new Point(x-a,y+a),
                new Point(x-s,y),new Point(x-a,y-a)});
        }

        internal static void Hero(Graphics g, string eyebrow, string title, string note, bool active)
        {
            var state=g.Save();
            using (var clip=Shape(24,22,432,150,20)) g.SetClip(clip);
            Color sky=active?Color.FromArgb(17,59,60):Color.FromArgb(50,69,82);
            using (var b=new SolidBrush(sky)) g.FillRectangle(b,24,22,432,150);
            using (var haze=new SolidBrush(Color.FromArgb(18,193,255,222)))
            {
                g.FillEllipse(haze,307,24,135,135);
                g.FillEllipse(haze,324,41,101,101);
            }
            Moon(g,348,51,52,Color.FromArgb(active?41:70,active?85:94,active?82:101));
            Star(g,315,70,5); Star(g,428,53,4); Star(g,335,105,3); Star(g,397,39,2);
            using (var ridge=new SolidBrush(Color.FromArgb(48,116,109)))
                g.FillClosedCurve(ridge,new[]{new Point(262,180),new Point(340,124),new Point(387,128),
                    new Point(470,92),new Point(480,190),new Point(292,190)});
            using (var hill=new SolidBrush(Color.FromArgb(29,86,82)))
                g.FillClosedCurve(hill,new[]{new Point(190,188),new Point(318,143),new Point(406,147),
                    new Point(474,132),new Point(488,185)});
            using (var pine=new SolidBrush(Color.FromArgb(10,46,49)))
            {
                g.FillEllipse(pine,310,151,250,70);
                for (int i=0;i<4;i++) {
                    int x=373+i*22, y=new[]{126,113,87,101}[i];
                    for(int j=0;j<3;j++)
                    {
                        int r=6+i*2+j*3, t=y+j*12;
                        g.FillPolygon(pine,new[]{new Point(x,t),new Point(x-r,t+24+i*4),new Point(x+r,t+24+i*4)});
                    }
                    g.FillRectangle(pine,x-2,y+40,4,32);
                }
            }
            Text(g,eyebrow,48,44,13,Mint,true);
            Text(g,title,46,71,27,Color.White,true);
            Text(g,note,48,119,14,Color.FromArgb(211,231,226));
            g.Restore(state);
        }
    }

    internal class Surface : Form
    {
        protected readonly float zoom;
        protected Surface(string title, int height)
        {
            Text=title;
            AutoScaleMode=AutoScaleMode.None;
            using(var g=CreateGraphics()) zoom=g.DpiX/96f;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;
            BackColor=Theme.Paper;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize=new Size(Px(480),Px(height));
            StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;
        }

        protected int Px(int n) { return (int)Math.Round(n*zoom); }

        protected T Place<T>(T control,int x,int y,int w,int h) where T:Control
        {
            control.SetBounds(Px(x),Px(y),Px(w),Px(h));
            Controls.Add(control);
            return control;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.ScaleTransform(zoom,zoom);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Draw(e.Graphics);
        }

        protected virtual void Draw(Graphics g) {}
    }

    internal sealed class ActionButton : Button
    {
        private readonly bool primary;
        internal ActionButton(string label,bool main,EventHandler click)
        {
            primary=main; Text=label; Click+=click;
            Cursor=Cursors.Hand; DoubleBuffered=true;
            FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
            BackColor=Theme.Paper;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool hover=ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color color=primary?(hover ? Theme.Ink : Theme.Green):(hover ? Color.FromArgb(222,236,231):BackColor);
            Theme.Fill(g,color,0,0,Width-1,Height-1,Height/3);
            using(var f=new Font("Microsoft YaHei UI",10.5f,FontStyle.Bold))
                TextRenderer.DrawText(g,Text,f,ClientRectangle,primary?Color.White:Theme.Gray,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-7,-7));
        }
    }

    internal sealed class ToggleRow : CheckBox
    {
        private readonly string description;
        internal ToggleRow(string title,string description,bool value)
        {
            Text=title; this.description=description; Checked=value;
            AccessibleName=title; AccessibleDescription=description;
            Cursor=Cursors.Hand; AutoSize=false; DoubleBuffered=true;
            BackColor=Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float z=g.DpiX/96f;
            g.ScaleTransform(z,z);
            int x=(int)Math.Round(Width/z)-47;
            Theme.Text(g,Text,0,5,16,Theme.Ink,true);
            Theme.Text(g,description,0,31,13,Theme.Gray);
            Theme.Fill(g,Checked?Theme.Green:Color.FromArgb(145,165,161),x,15,46,26,13);
            g.FillEllipse(Brushes.White,x+(Checked?23:3),18,20,20);
            if(Focused && ShowFocusCues) g.DrawRectangle(Pens.Teal,x-3,12,51,31);
        }
    }
}
