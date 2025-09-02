using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;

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

        // First pass: collect headers and compute template bounds
        var cells = new List<(uint offset, TileCellHeader hdr)>();
        int minX = int.MaxValue, minY = int.MaxValue;
        int maxX = int.MinValue, maxY = int.MinValue;
        long streamLen = stream.Length;
        int halfCy = tileHeight / 2;

        for (int i = 0; i < tileOffsets.Length; i++)
        {
          uint off = tileOffsets[i];
          if (off == 0) continue;
          stream.Position = off;
          var cellHdr = ReadStruct<TileCellHeader>(reader);
          cells.Add((off, cellHdr));

          // Normal block bounds (account for height offset)
          int x = cellHdr.X;
          int y = cellHdr.Y - (cellHdr.Height * halfCy);
          int x2 = x + tileWidth;
          int y2 = y + tileHeight;
          minX = Math.Min(minX, x);
          minY = Math.Min(minY, y);
          maxX = Math.Max(maxX, x2);
          maxY = Math.Max(maxY, y2);

          // Extra graphics bounds - only check if extra data offset is valid
          bool hasExtra = (cellHdr.Bitfield & 0x01) != 0;
          int extraLen = (int)(cellHdr.ExtraWidth * cellHdr.ExtraHeight);
          bool extraSizeOk = extraLen > 0 && extraLen < 1_000_000;
          // Offsets inside headers are relative to the header base
          long cellBase = off;
          bool extraOffsetOk = cellHdr.ExtraDataOffset > 0 && (cellBase + (long)cellHdr.ExtraDataOffset + extraLen) <= streamLen;

          if (hasExtra && extraSizeOk && extraOffsetOk)
          {
            int exLeft = cellHdr.ExtraX;
            int exTop = cellHdr.ExtraY - (cellHdr.Height * halfCy);
            int exRight = exLeft + (int)cellHdr.ExtraWidth;
            int exBottom = exTop + (int)cellHdr.ExtraHeight;
            minX = Math.Min(minX, exLeft);
            minY = Math.Min(minY, exTop);
            maxX = Math.Max(maxX, exRight);
            maxY = Math.Max(maxY, exBottom);
          }
        }

        if (cells.Count == 0)
        {
          return new Bitmap(Math.Max(1, tileWidth), Math.Max(1, tileHeight), PixelFormat.Format32bppArgb);
        }

        int totalWidth = Math.Max(1, maxX - minX);
        int totalHeight = Math.Max(1, maxY - minY);
        var bitmap = new Bitmap(totalWidth, totalHeight, PixelFormat.Format32bppArgb);
        var depth = new int[totalWidth, totalHeight];
        for (int dy = 0; dy < totalHeight; dy++)
          for (int dx = 0; dx < totalWidth; dx++)
            depth[dx, dy] = int.MinValue;

        // Draw order: sort by adjusted Y (height-aware) then X for more natural layering
        cells.Sort((a, b) =>
        {
          int ay = a.hdr.Y - (a.hdr.Height * halfCy);
          int by = b.hdr.Y - (b.hdr.Height * halfCy);
          int cmp = ay.CompareTo(by);
          return cmp != 0 ? cmp : a.hdr.X.CompareTo(b.hdr.X);
        });

        // Draw each cell with its components
        foreach (var cell in cells)
        {
          // Draw normal tile graphics first
          long imgStart = cell.offset + Marshal.SizeOf<TileCellHeader>();
          stream.Position = imgStart;
          int normalBytes = (tileWidth * tileHeight) / 2;
          byte[] tileData = reader.ReadBytes(normalBytes);

          // Try to obtain Z-data for normal tile
          byte[] zData = null;
          bool hasZ = (cell.hdr.Bitfield & 0x02) != 0;
          if (hasZ)
          {
            long zOff = cell.hdr.ZDataOffset != 0 ? (cell.offset + (long)cell.hdr.ZDataOffset) : (imgStart + normalBytes);
            if (zOff >= 0 && zOff + normalBytes <= streamLen)
            {
              long save = stream.Position;
              stream.Position = zOff;
              zData = reader.ReadBytes(normalBytes);
              stream.Position = save;
            }
          }

          int destX = cell.hdr.X - minX;
          int destY = (cell.hdr.Y - (cell.hdr.Height * halfCy)) - minY;
          DrawIsometricTile(bitmap, tileData, zData, destX, destY, tileWidth, tileHeight, depth);

          // Then draw extra graphics if present
          bool hasExtraData = (cell.hdr.Bitfield & 0x01) != 0;
          if (hasExtraData && cell.hdr.ExtraDataOffset > 0)
          {
            int extraLen = (int)(cell.hdr.ExtraWidth * cell.hdr.ExtraHeight);
            long extraPos = cell.offset + (long)cell.hdr.ExtraDataOffset;
            if (extraLen > 0 && extraLen < 1_000_000 && (extraPos + extraLen) <= streamLen)
            {
              stream.Position = extraPos;
              byte[] extraData = reader.ReadBytes(extraLen);

              // Extra Z is optional
              byte[] extraZ = null;
              long extraZPos = cell.hdr.ExtraZDataOffset > 0 ? (cell.offset + (long)cell.hdr.ExtraZDataOffset) : -1;
              if (extraZPos > 0 && (extraZPos + extraLen) <= streamLen)
              {
                stream.Position = extraZPos;
                extraZ = reader.ReadBytes(extraLen);
              }

              int exX = cell.hdr.ExtraX - minX;
              int exY = (cell.hdr.ExtraY - (cell.hdr.Height * halfCy)) - minY;
              DrawExtraGraphics(bitmap, extraData, extraZ, exX, exY,
                              (int)cell.hdr.ExtraWidth, (int)cell.hdr.ExtraHeight, depth);
            }
          }
        }

        return bitmap;
      }
    }

    private void DrawIsometricTile(Bitmap bitmap, byte[] tileData, byte[] zData, int startX, int startY,
                                   int tileWidth, int tileHeight, int[,] depth)
    {
      int dataIndex = 0;
      int zIndex = 0;

      // For TS (48x24): 23 rows; RA2 (60x30): 29 rows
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
          byte z = zData != null && zIndex < zData.Length ? zData[zIndex++] : (byte)0;

          if (colorIndex != 0)
          {
            Color pixelColor = palette.GetColor(colorIndex);
            int pixelX = rowStartX + x;
            int pixelY = startY + y;

            if (pixelX >= 0 && pixelX < bitmap.Width && pixelY >= 0 && pixelY < bitmap.Height)
            {
              if (z >= depth[pixelX, pixelY])
              {
                bitmap.SetPixel(pixelX, pixelY, pixelColor);
                depth[pixelX, pixelY] = z;
              }
            }
          }
        }
      }
    }

    private void DrawExtraGraphics(Bitmap bitmap, byte[] extraData, byte[] extraZ, int startX, int startY,
                                   int width, int height, int[,] depth)
    {
      for (int y = 0; y < height; y++)
      {
        for (int x = 0; x < width; x++)
        {
          int idx = y * width + x;
          if (idx >= extraData.Length) continue;

          byte colorIndex = extraData[idx];
          byte z = (extraZ != null && idx < extraZ.Length) ? extraZ[idx] : (byte)128;

          if (colorIndex != 0)
          {
            Color pixelColor = palette.GetColor(colorIndex);
            int pixelX = startX + x;
            int pixelY = startY + y;

            if (pixelX >= 0 && pixelX < bitmap.Width && pixelY >= 0 && pixelY < bitmap.Height)
            {
              if (z >= depth[pixelX, pixelY])
              {
                bitmap.SetPixel(pixelX, pixelY, pixelColor);
                depth[pixelX, pixelY] = z;
              }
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