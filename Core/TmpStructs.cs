using System.Runtime.InteropServices;

namespace TmpConverterUI
{
  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  public struct TmpFileHeader
  {
    public uint BlockWidth;
    public uint BlockHeight;
    public uint BlockImageWidth;
    public uint BlockImageHeight;
  }

  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  public struct TileCellHeader
  {
    public int X;
    public int Y;
    public uint ExtraDataOffset;
    public uint ZDataOffset;
    public uint ExtraZDataOffset;
    public int ExtraX;
    public int ExtraY;
    public uint ExtraWidth;
    public uint ExtraHeight;
    public byte Bitfield;
    public byte Padding1;
    public byte Padding2;
    public byte Padding3;
    public byte Height;
    public byte LandType;
    public byte SlopeType;
    public byte TopLeftRadarR;
    public byte TopLeftRadarG;
    public byte TopLeftRadarB;
    public byte BottomRightRadarR;
    public byte BottomRightRadarG;
    public byte BottomRightRadarB;
    public byte Padding4;
    public byte Padding5;
    public byte Padding6;
  }
}
