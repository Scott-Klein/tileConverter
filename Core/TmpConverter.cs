using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace TmpConverterUI
{
  public class TmpConverter
  {
    private readonly Ra2Palette palette;

    public TmpConverter(Ra2Palette palette)
    {
      this.palette = palette;
    }

    public Bitmap ConvertTmpToPng(byte[] tmpData)
    {
      using (var stream = new MemoryStream(tmpData))
      using (var reader = new BinaryReader(stream))
      {
        var header = ReadStruct<TmpFileHeader>(reader);

        int tileWidth = (int)header.BlockImageWidth;
        int tileHeight = (int)header.BlockImageHeight;

        uint[] tileOffsets = new uint[header.BlockWidth * header.BlockHeight];
        for (int i = 0; i < tileOffsets.Length; i++)
        {
          tileOffsets[i] = reader.ReadUInt32();
        }

        int totalWidth = (int)(header.BlockWidth * tileWidth);
        int totalHeight = (int)(header.BlockHeight * tileHeight);

        var bitmap = new Bitmap(totalWidth, totalHeight, PixelFormat.Format32bppArgb);

        for (int tileIndex = 0; tileIndex < tileOffsets.Length; tileIndex++)
        {
          if (tileOffsets[tileIndex] == 0) continue;

          stream.Position = tileOffsets[tileIndex];
          var tileHeader = ReadStruct<TileCellHeader>(reader);

          // Normal image (diamond) bytes: half of rectangular area; z-data follows, unused here.
          int normalBytes = (tileWidth * tileHeight) / 2;
          byte[] tileData = reader.ReadBytes(normalBytes);

          int tileX = (tileIndex % (int)header.BlockWidth) * tileWidth;
          int tileY = (tileIndex / (int)header.BlockWidth) * tileHeight;

          DrawIsometricTile(bitmap, tileData, tileX, tileY, tileWidth, tileHeight);

          bool hasExtraData = (tileHeader.Bitfield & 1) != 0;
          if (hasExtraData && tileHeader.ExtraWidth > 0 && tileHeader.ExtraWidth < 256)
          {
            long returnPos = stream.Position;
            if (tileHeader.ExtraDataOffset > 0 && tileHeader.ExtraDataOffset < stream.Length)
            {
              stream.Position = tileHeader.ExtraDataOffset;
              byte[] extraData = reader.ReadBytes((int)(tileHeader.ExtraWidth * tileHeader.ExtraHeight));
              DrawExtraGraphics(bitmap, extraData,
                  tileX + tileHeader.ExtraX,
                  tileY + tileHeader.ExtraY,
                  (int)tileHeader.ExtraWidth,
                  (int)tileHeader.ExtraHeight);
              stream.Position = returnPos;
            }
          }
        }

        return bitmap;
      }
    }

    private void DrawIsometricTile(Bitmap bitmap, byte[] tileData, int startX, int startY, int tileWidth, int tileHeight)
    {
      int dataIndex = 0;

      // For TS (48x24): 23 rows; RA2 (60x30): 29 rows.
      int isoRows = tileHeight - 1;

      for (int y = 0; y < isoRows; y++)
      {
        int rowWidth;

        if (y < tileHeight / 2)
        {
          rowWidth = 4 + (y * 4);
        }
        else
        {
          int rowsFromBottomExclusive = (tileHeight - 2) - y;
          rowWidth = 4 + (rowsFromBottomExclusive * 4);
        }

        int rowStartX = startX + (tileWidth / 2) - (rowWidth / 2);

        for (int x = 0; x < rowWidth && dataIndex < tileData.Length; x++)
        {
          byte colorIndex = tileData[dataIndex++];
          if (colorIndex != 0)
          {
            Color pixelColor = palette.GetColor(colorIndex);
            int pixelX = rowStartX + x;
            int pixelY = startY + y;

            if (pixelX >= 0 && pixelX < bitmap.Width && pixelY >= 0 && pixelY < bitmap.Height)
            {
              bitmap.SetPixel(pixelX, pixelY, pixelColor);
            }
          }
        }
      }
    }

    private void DrawExtraGraphics(Bitmap bitmap, byte[] extraData, int startX, int startY, int width, int height)
    {
      for (int y = 0; y < height; y++)
      {
        for (int x = 0; x < width; x++)
        {
          byte colorIndex = extraData[y * width + x];
          if (colorIndex != 0)
          {
            Color pixelColor = palette.GetColor(colorIndex);
            int pixelX = startX + x;
            int pixelY = startY + y;

            if (pixelX >= 0 && pixelX < bitmap.Width && pixelY >= 0 && pixelY < bitmap.Height)
            {
              bitmap.SetPixel(pixelX, pixelY, pixelColor);
            }
          }
        }
      }
    }

    private static T ReadStruct<T>(BinaryReader reader) where T : struct
    {
      byte[] bytes = reader.ReadBytes(Marshal.SizeOf<T>());
      GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
      try
      {
        return Marshal.PtrToStructure<T>(handle.AddrOfPinnedObject());
      }
      finally
      {
        handle.Free();
      }
    }
  }
}
