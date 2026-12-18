using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace FocusLock
{
    internal static class IconBuilder
    {
        static void Main(string[] args)
        {
            int[] sizes={16,24,32,48,64,128,256};
            using(var data=new MemoryStream())
            using(var file=new BinaryWriter(File.Create(args[0])))
            {
                file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
                foreach(int n in sizes)
                {
                    using(var bitmap=new Bitmap(n,n))
                    using(var g=Graphics.FromImage(bitmap))
                    using(var image=new MemoryStream())
                    {
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.ScaleTransform(n/256f,n/256f);
                        Color sky=Color.FromArgb(17,59,60);
                        Theme.Fill(g,sky,4,4,248,248,58);
                        Theme.Moon(g,46,48,163,sky);
                        bitmap.Save(image,ImageFormat.Png);
                        file.Write((byte)n); file.Write((byte)n); file.Write((short)0);
                        file.Write((short)1); file.Write((short)32); file.Write((int)image.Length);
                        file.Write(6+16*sizes.Length+(int)data.Length);
                        image.WriteTo(data);
                    }
                }
                file.Write(data.ToArray());
            }
        }
    }
}
