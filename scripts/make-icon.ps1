param([Parameter(Mandatory=$true)][string]$Source,[Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class MoXingIconBuilder {
    public static void Build(string sourcePath,string outputPath){
        using(var source=new Bitmap(sourcePath)){
            int left=source.Width,top=source.Height,right=-1,bottom=-1;
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++){
                if(source.GetPixel(x,y).A<=8)continue;
                if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;if(y>bottom)bottom=y;
            }
            if(right<left||bottom<top)throw new InvalidOperationException("Source image is empty");
            int width=right-left+1,height=bottom-top+1,side=(int)Math.Ceiling(Math.Max(width,height)*1.12);
            side=Math.Min(side,Math.Min(source.Width,source.Height));
            int cx=left+width/2,cy=top+height/2,cropX=Math.Max(0,Math.Min(source.Width-side,cx-side/2)),cropY=Math.Max(0,Math.Min(source.Height-side,cy-side/2));
            using(var master=new Bitmap(side,side,PixelFormat.Format32bppArgb))
            using(var initial=Graphics.FromImage(master)){
                initial.Clear(Color.Transparent);
                initial.DrawImage(source,new Rectangle(0,0,side,side),new Rectangle(cropX,cropY,side,side),GraphicsUnit.Pixel);
                int[] sizes={16,20,24,32,40,48,64,128,256};
                var frames=new List<byte[]>();
                foreach(int size in sizes){
                    using(var frame=new Bitmap(size,size,PixelFormat.Format32bppArgb))
                    using(var graphics=Graphics.FromImage(frame))
                    using(var stream=new MemoryStream()){
                        graphics.Clear(Color.Transparent);
                        graphics.CompositingMode=CompositingMode.SourceCopy;
                        graphics.CompositingQuality=CompositingQuality.HighQuality;
                        graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        graphics.SmoothingMode=SmoothingMode.HighQuality;
                        using(var attributes=new ImageAttributes()){attributes.SetWrapMode(WrapMode.TileFlipXY);graphics.DrawImage(master,new Rectangle(0,0,size,size),0,0,side,side,GraphicsUnit.Pixel,attributes);}
                        frame.Save(stream,ImageFormat.Png);
                        frames.Add(stream.ToArray());
                    }
                }
                using(var writer=new BinaryWriter(File.Create(outputPath))){
                    writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
                    int offset=6+16*sizes.Length;
                    for(int i=0;i<sizes.Length;i++){
                        int size=sizes[i];
                        writer.Write((byte)(size>=256?0:size));writer.Write((byte)(size>=256?0:size));
                        writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);
                        writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;
                    }
                    foreach(byte[] frame in frames)writer.Write(frame);
                }
            }
        }
    }
}
"@
[MoXingIconBuilder]::Build((Resolve-Path -LiteralPath $Source).Path,[IO.Path]::GetFullPath($Output))
