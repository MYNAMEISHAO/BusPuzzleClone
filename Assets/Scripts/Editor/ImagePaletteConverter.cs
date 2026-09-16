using System;
using UnityEngine;
namespace BusPuzzle3D.Editor {
public static class ImagePaletteConverter {
 // GPU resize/readback supports textures with Read/Write disabled; importer settings remain unchanged.
 public static int[] Convert(Texture source,int size,bool keepAspect,float alphaThreshold,GlobalColorConfig palette){
  if(source==null)throw new ArgumentNullException(nameof(source));if(size<1||size>64)throw new ArgumentOutOfRangeException(nameof(size));palette.ValidateConfig();
  int w=size,h=size;if(keepAspect){float scale=(float)size/Mathf.Max(source.width,source.height);w=Mathf.Max(1,Mathf.RoundToInt(source.width*scale));h=Mathf.Max(1,Mathf.RoundToInt(source.height*scale));}
  var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var previous=RenderTexture.active;Texture2D readback=null;bool previousSrgb=GL.sRGBWrite;
  try{GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;Graphics.Blit(source,rt);RenderTexture.active=rt;readback=new Texture2D(w,h,TextureFormat.RGBA32,false,false);readback.ReadPixels(new Rect(0,0,w,h),0,0);readback.Apply();return Quantize(readback.GetPixels(),w,h,size,alphaThreshold,palette);}
  finally{GL.sRGBWrite=previousSrgb;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);if(readback!=null)UnityEngine.Object.DestroyImmediate(readback);}
 }
 public static int[] Quantize(Color[] pixels,int width,int height,int size,float alphaThreshold,GlobalColorConfig palette){
  if(width<1||height<1||width>size||height>size||pixels==null||pixels.Length!=width*height)throw new ArgumentException("Invalid image buffer");
  var output=new int[size*size];for(int i=0;i<output.Length;i++)output[i]=-1;
  int offsetX=(size-width)/2,offsetY=(size-height)/2;
  for(int y=0;y<height;y++)for(int x=0;x<width;x++){Color c=pixels[y*width+x];if(c.a<=alphaThreshold)continue;output[(y+offsetY)*size+x+offsetX]=palette.FindNearest(c);}
  return output;
 }
}
}
