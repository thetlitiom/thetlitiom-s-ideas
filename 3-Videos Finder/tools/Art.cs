using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class Art{
 static Color C(string color){return ColorTranslator.FromHtml("#"+color);}
 static GraphicsPath Round(int x,int y,int w,int h,int d){
  var p=new GraphicsPath();p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 static Bitmap Logo(int size){
  var bmp=new Bitmap(size,size);
  using(var g=Graphics.FromImage(bmp)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size/256f,size/256f);
   g.FillPath(new LinearGradientBrush(new Point(0,0),new Point(210,256),C("8876FF"),C("4636BF")),Round(3,3,250,250,112));
   g.FillPath(Brushes.White,Round(37,54,171,128,54));
   g.FillPolygon(Brushes.White,new[]{new Point(63,164),new Point(63,209),new Point(110,169)});
   var purple=new SolidBrush(C("584BD1"));
   g.FillPath(purple,Round(68,93,17,38,16));g.FillPath(purple,Round(118,93,17,38,16));
   g.DrawArc(new Pen(purple,7),91,122,21,17,12,156);
   var pink=C("FF98B2");
   g.DrawLine(new Pen(pink,18){EndCap=LineCap.Round},189,176,219,208);
   g.FillEllipse(purple,136,123,76,76);g.DrawEllipse(new Pen(pink,13),139,126,70,70);
   g.FillPolygon(Brushes.White,new[]{new Point(167,145),new Point(167,177),new Point(191,161)});
  }
  return bmp;
 }
 static void Main(){
  int[] sizes={256,64,48,32,24,16};
  using(var bw=new BinaryWriter(File.Create("app.ico"))){
   bw.Write((ushort)0);bw.Write((ushort)1);bw.Write((ushort)sizes.Length);int offset=6+sizes.Length*16;
   var payload=new MemoryStream();
   foreach(int n in sizes){
    var img=new MemoryStream();Logo(n).Save(img,ImageFormat.Png);
    bw.Write((byte)n);bw.Write((byte)n);bw.Write((ushort)0);bw.Write((ushort)1);bw.Write((ushort)32);bw.Write((int)img.Length);bw.Write(offset);offset+=(int)img.Length;img.WriteTo(payload);
   }
   payload.WriteTo(bw.BaseStream);
  }
  using(var bmp=new Bitmap(164,314,PixelFormat.Format24bppRgb))
  using(var g=Graphics.FromImage(bmp)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.Clear(C("EEEDFF")); var lavender=new SolidBrush(C("DDDBFC"));
   g.FillEllipse(lavender,-75,200,240,240);
   g.FillEllipse(lavender,97,-76,134,134);
   g.DrawImage(Logo(256),35,82,94,94);
   var font=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
   g.DrawString("视频寻找酱",font,new SolidBrush(C("453897")),new RectangleF(0,190,164,34),new StringFormat{Alignment=StringAlignment.Center});
   bmp.Save("wizard.bmp",ImageFormat.Bmp);
  }
 }
}
