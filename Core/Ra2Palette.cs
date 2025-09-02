using System;
using System.Drawing;

namespace TmpConverterUI
{
  public class Ra2Palette
  {
    private readonly Color[] colors = new Color[256];

    public Ra2Palette(byte[] paletteData)
    {
      if (paletteData.Length != 768)
        throw new ArgumentException("Palette data must be 768 bytes (256 RGB entries)");

      for (int i = 0; i < 256; i++)
      {
        byte r = (byte)((paletteData[i * 3] * 255) / 63);
        byte g = (byte)((paletteData[i * 3 + 1] * 255) / 63);
        byte b = (byte)((paletteData[i * 3 + 2] * 255) / 63);
        colors[i] = Color.FromArgb(255, r, g, b);
      }

      colors[0] = Color.FromArgb(0, 0, 0, 0);
    }

    public Color GetColor(byte index) => colors[index];
  }
}
