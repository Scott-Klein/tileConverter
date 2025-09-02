# Command & Conquer TMP Tile Format

## Table of Contents

1. [Overview](#overview)
2. [File Extensions and Theater Types](#file-extensions-and-theater-types)
3. [Tile Architecture](#tile-architecture)
4. [File Format Specification](#file-format-specification)
5. [Graphics Data Structure](#graphics-data-structure)
6. [Map Integration (IsoMapPack5)](#map-integration-isomappack5)
7. [Color Palettes (PAL)](#color-palettes-pal)
8. [Implementation Examples](#implementation-examples)
9. [Development Guidelines](#development-guidelines)
10. [Reference Information](#reference-information)

## Overview

TMP (Template) files are terrain tile files used in Command & Conquer: Tiberian Sun through Yuri's Revenge. They constitute the solid, mostly indestructible terrain foundation upon which every other game object is layered. Each TMP file contains a single terrain piece called a "tile" that can span multiple map cells.

**Supported Games:**

- Command & Conquer: Tiberian Sun
- Command & Conquer: Firestorm
- Command & Conquer: Red Alert 2
- Command & Conquer: Yuri's Revenge

## File Extensions and Theater Types

TMP files use theater-specific file extensions that correspond to their terrain types:

| Extension | Theater Type | Description                |
| --------- | ------------ | -------------------------- |
| `.tem`    | Temperate    | Standard temperate climate |
| `.sno`    | Snow         | Snow and ice terrain       |
| `.urb`    | Urban        | City/urban environment     |
| `.new`    | NewUrban     | Enhanced urban tileset     |
| `.lun`    | Lunar        | Moon/space environment     |
| `.des`    | Desert       | Desert terrain             |

## Tile Architecture

### Basic Properties

- **Maximum tile size**: 10×10 cells
- **Cell block size**:
  - Tiberian Sun: 48×24 pixels
  - Red Alert 2: 60×30 pixels
- Each tile consists of one or more cells arranged in various shapes
- Tiles are organized into tile sets with shared attributes

### Cell Graphics Components

Each tile cell contains two types of graphics:

1. **Normal Image**: Horizontal isometric view covering the cell shape
2. **Extra Image**: Optional vertical graphics perpendicular to normal image
   - Essential for creating 3D environment illusion
   - Enables object occlusion and hiding effects
   - Creates sense of depth between different height levels

### Cell Parameters

Each tile cell encodes several characteristics:

- **Height**: Elevation level of the terrain
- **Land Type**: Terrain category for game logic
- **Slope Type**: Surface angle and characteristics
- **Radar Colors**: Minimap appearance (top-left and bottom-right)

## File Format Specification

### File Header Structure

```c
struct FileHeader {
    unsigned int BlockWidth;        // Width in blocks
    unsigned int BlockHeight;       // Height in blocks
    unsigned int BlockImageWidth;   // Width of each block (48 for TS, 60 for RA2)
    unsigned int BlockImageHeight;  // Height of each block (24 for TS, 30 for RA2)
};
```

**Alternative naming convention (Olaf van der Spek documentation):**

```c
struct t_tmp_ts_header {
    __int32 cblocks_x;              // width of blocks
    __int32 cblocks_y;              // height in blocks
    __int32 cx;                     // width of each block, always 48
    __int32 cy;                     // height of each block, always 24
};
```

### Index Table

Following the file header is an array of `BlockWidth × BlockHeight` 32-bit pointers:

- **0**: No tile cell at this position
- **Non-zero**: Offset from file start to the corresponding tile cell header

### Tile Cell Header Structure

```c
struct TileCellHeader {
    signed int X;                    // Tile cell X offset (can be negative)
    signed int Y;                    // Tile cell Y offset (can be negative)
    unsigned int ExtraDataOffset;    // Offset to extra image data (RELATIVE TO START OF THIS HEADER)
    unsigned int ZDataOffset;        // Offset to Z-buffer data (RELATIVE TO START OF THIS HEADER)
    unsigned int ExtraZDataOffset;   // Offset to extra Z-buffer data (RELATIVE TO START OF THIS HEADER)
    signed int ExtraX;               // Extra image X offset
    signed int ExtraY;               // Extra image Y offset
    unsigned int ExtraWidth;         // Extra image width
    unsigned int ExtraHeight;        // Extra image height
    unsigned char Bitfield;          // Feature flags (see below)
    unsigned char Padding[3];        // Unused padding bytes (typically 0xCD)
    unsigned char Height;            // Cell height level
    unsigned char LandType;          // Terrain type identifier
    unsigned char SlopeType;         // Slope characteristics
    RGB TopLeftRadarColor;           // Minimap color (top-left)
    RGB BottomRightRadarColor;       // Minimap color (bottom-right)
    unsigned char Padding2[3];       // Additional padding
};

struct RGB {
    unsigned char Red;
    unsigned char Green;
    unsigned char Blue;
};
```

**Alternative structure (Olaf van der Spek documentation):**

```c
struct t_tmp_image_header {
    __int32 x;                      // position
    __int32 y;
    __int32 unknown1[3];            // corresponds to ExtraDataOffset, ZDataOffset, ExtraZDataOffset
    __int32 x_extra;                // position of extra graphics
    __int32 y_extra;
    __int32 cx_extra;               // size of extra graphics
    __int32 cy_extra;
    __int32 unknown2[4];            // corresponds to remaining fields
};
```

### Bitfield Flags

The `Bitfield` byte uses the 3 least significant bits as boolean flags:

| Bit     | Name             | Description                 |
| ------- | ---------------- | --------------------------- |
| 0 (LSB) | `HasExtraData`   | Extra graphics data present |
| 1       | `HasZData`       | Z-buffer data present       |
| 2       | `HasDamagedData` | Damage/variant control flag |
| 3-7     | Unused           | Ignored by game engine      |

**Example interpretations:**

- `0xCB`, `0x03`, `0x83`, `0x4B` all result in `xxxxx011` = HasDamagedData=0, HasZData=1, HasExtraData=1

**Damage/Variant System:**

- **HasDamagedData = 0**: Game randomly selects from variant files (suffixed A-G, e.g., `clear01a.tem`)
- **HasDamagedData = 1**: No randomization (used for bridges and critical structures)

### Land Type Classifications

The `LandType` field categorizes terrain for game logic:

| Value    | Terrain Type | Notes                   |
| -------- | ------------ | ----------------------- |
| 0, 1, 13 | Clear        | Standard clear terrain  |
| 0-4      | Ice          | Ice terrain variations  |
| 5        | Tunnel       | Underground passages    |
| 6        | Railroad     | Train tracks            |
| 7, 8, 15 | Rock/Cliff   | Solid rock formations   |
| 9        | Water        | Water bodies            |
| 10       | Beach        | Shore/beach terrain     |
| 11, 12   | Road         | Paved roads             |
| 14       | Rough        | Rough/difficult terrain |
| 15       | Cliff        | Cliff faces             |

**Special Cases:**

- Wall, Tiberium, and Weeds don't use LandType numbers
- These are processed based on overlays placed on cells

### Radar Colors

The minimap uses two radar colors per cell:

- **TopLeftRadarColor**: Simulates light source from top-left
- **BottomRightRadarColor**: Creates shadow/depth effect
- Different colors between adjacent tiles enhance terrain demarcation
- Compare to unused `LowRadarColor` and `HighRadarColor` fields

## Graphics Data Structure

### Normal Graphics (Tiberian Sun)

**Format**: Isometric diamond shape (not rectangular)
**Size**: `(BlockImageWidth × BlockImageHeight) / 2` bytes per cell

- TS (48×24): 576 bytes, 23 diamond rows
- RA2 (60×30): 900 bytes, 29 diamond rows

**Isometric Structure:**
For TS (48×24):

```
Line  1: 4 pixels  (x offset: 22)
Line  2: 8 pixels  (x offset: 20)
...
Line 12: 48 pixels (x offset: 0, widest point)
Line 13: 44 pixels (x offset: 2)
...
Line 23: 4 pixels  (x offset: 22)
```

For RA2 (60×30), the same 4-pixel step pattern applies, with 29 rows total.

**Drawing Pattern:**

- Lines 1-12: Width increases by 4 pixels per line, X offset decreases by 2
- Lines 13-23: Width decreases by 4 pixels per line, X offset increases by 2

### Z-Buffer Data

**Size**: Same as normal graphics (e.g., 576 for TS, 900 for RA2)
**Purpose**: Per-pixel depth to composite overlapping cells/extras correctly
**Location**:

- If `ZDataOffset` is non-zero, it is relative to the start of the tile cell header (`header_base + ZDataOffset`).
- If `ZDataOffset` is zero but `HasZData` is set, Z bytes immediately follow the normal bytes.

### Extra Graphics

**Size**: `ExtraWidth × ExtraHeight` bytes
**Format**: Rectangular bitmap (standard rectangular array)
**Position**: Drawn at `(ExtraX, ExtraY)` coordinates
**Condition**: Present when `0 < ExtraWidth < 256` and `HasExtraData` flag is set
**Offsets**: `ExtraDataOffset` and `ExtraZDataOffset` are relative to the start of the tile cell header

**Rendering Notes:**

- Extra graphics are drawn with transparency (0 values are transparent)
- Use Extra Z when present to composite against normals; if absent, use a safe default Z when needed
- Used for vertical elements like cliff faces, building walls; essential for 3D depth illusion

### Height and Positioning

- Each cell’s effective screen Y is `Y - (Height × (BlockImageHeight / 2))`.
- Apply the same height shift to `ExtraY` when placing extra graphics.
- Compute template bounds over all cells using height-adjusted Y and including valid extras.

### Offsets Are Header-Relative (Important)

- `ZDataOffset`, `ExtraDataOffset`, and `ExtraZDataOffset` are measured from the start of the tile cell header, not from the file start.
- Reader logic: `absolute = header_base + relative_offset`.
- If `ZDataOffset == 0` but `HasZData == 1`, Z data comes directly after normal bytes.

## Map Integration (IsoMapPack5)

TMP tiles are referenced in maps through the `[IsoMapPack5]` section, which contains compressed tile placement data.

### IsoMapPack5 Structure

```c
struct IsoMapPack5Tile {
    __int16 X, Y;                   // Map cell coordinates
    __int32 TileIndex;              // TMP file index (0xFFFF = no tile)
    unsigned char TileSubIndex;     // Sub-cell within tile
    unsigned char Level;            // Height level
    unsigned char IceGrowth;        // Ice expansion flag (TS Snow theater)
};
```

**Total size**: 11 bytes per tile entry

### Field Descriptions

**X, Y Coordinates:**

- Cell coordinates within the map
- Depends on map size defined in `[Map]` section
- Total cells = `((MapWidth × 2) - 1) × MapHeight`

**TileIndex:**

- References TMP files in theater tilesets
- Index 0 = first TMP in first tileset
- Index 0xFFFF (65535) = no tile (replaced with clear tiles)

**TileSubIndex:**

- Sub-cell within a multi-cell tile
- For tiles spanning multiple cells, each cell has different sub-index

**Level:**

- Height level of the terrain
- Used for elevation and line-of-sight calculations

**IceGrowth (Tiberian Sun Snow Theater):**

- 0 = Ice growth not allowed on this tile
- 1+ = Ice growth allowed (ice can regrow and expand)
- Set on ice tiles and surrounding water for expansion logic

### Compression Format

Map data uses chunked LZO compression with base64 encoding:

1. **Total data size**: `(11 bytes × number of tiles) + 4 bytes padding`
2. **Termination**: 4 padding bytes form coordinate (0,0) for game termination
3. **Compression**: miniLZO algorithm
4. **Encoding**: Base64 for text storage

### Decompression Process

```
1. Concatenate all [IsoMapPack5] values into single string
2. Base64 decode to byte array
3. For each chunk:
   a. Read 2 bytes: InputSize (compressed chunk size)
   b. Read 2 bytes: OutputSize (decompressed size, typically 8192)
   c. Read InputSize bytes of compressed data
   d. Decompress using lzo1x_decompress
4. Combine all decompressed chunks into single array
5. Parse as IsoMapPack5Tile structures (11 bytes each)
```

### Map Optimization

Maps without `[IsoMapPack5]` section are blank/flat terrain filled with height-0 clear tiles.

**Compression Optimization:**

- Remove height-0 clear tiles (game auto-fills them)
- Sort tiles by: X → TileIndex → SubTileIndex → Level
- Results in better compression ratios
- Effectiveness varies by tileset usage

## Color Palettes (PAL)

PAL files contain color palettes for rendering TMP graphics and other game objects.

### PAL File Structure

```c
struct PAL {
    struct {
        unsigned char red;      // 6-bit value (0-63)
        unsigned char green;    // 6-bit value (0-63)
        unsigned char blue;     // 6-bit value (0-63)
    } colours[256];
};
```

### Color Format Details

**Bit Depth**: 18-bit total (6 bits per channel)

- Each color value ranges 0-63 (not 0-255)
- Top 2 bits of each byte are always zero
- Pure red = `00111111` (63 decimal) in red byte

**Game Conversion**: Engine converts 18-bit palette to 16-bit Hi-Color

- Ignores least significant bit of red and blue channels
- Results in 5:6:5 RGB format
- Green channel retains 6 bits, red/blue reduced to 5 bits

**Palette Design Recommendations:**

- Design in 5:6:5 format to avoid color loss
- Red and blue values should be divisible by 8
- Green values should be divisible by 4
- This prevents unwanted color shifts during conversion

## Implementation Examples

### Reading TMP File Header (C++)

```cpp
class Ctmp_ts_file {
private:
    t_tmp_ts_header* header;
    unsigned char* data;

public:
    int get_c_tiles() const {
        return get_cblocks_x() * get_cblocks_y();
    }

    int get_cblocks_x() const {
        return header->cblocks_x;
    }

    int get_cblocks_y() const {
        return header->cblocks_y;
    }

    const int* get_index() const {
        return reinterpret_cast<const int*>(data + sizeof(t_tmp_ts_header));
    }

    const t_tmp_image_header* get_image_header(int i) const {
        return reinterpret_cast<const t_tmp_image_header*>(data + get_index()[i]);
    }

    bool has_extra_graphics(int i) const {
        return get_image_header(i)->cx_extra > 0 &&
               get_image_header(i)->cx_extra < 256;
    }
};
```

### Calculating Template Bounds

```cpp
void get_rect(int& x, int& y, int& cx, int& cy) const {
    x = INT_MAX; y = INT_MAX;
    cx = INT_MIN; cy = INT_MIN;

    for (int i = 0; i < get_c_tiles(); i++) {
        if (get_index()[i]) {
            int x_t = get_x(i);
            int y_t = get_y(i);
            int x2_t = x_t + 48;  // Block width
            int y2_t = y_t + 24;  // Block height

            // Check extra graphics bounds
            if (has_extra_graphics(i)) {
                int y_t_extra = get_y_extra(i);
                int y2_t_extra = y_t_extra + get_cy_extra(i);
                y = min(y, y_t_extra);
                cy = max(cy, y2_t_extra);
            }

            x = min(x, x_t);
            cx = max(cx, x2_t);
            y = min(y, y_t);
            cy = max(cy, y2_t);
        }
    }
    cx -= x; cy -= y;
}
```

### Rendering Isometric Graphics

```cpp
void draw_tile(unsigned char* dest, int tile_index) const {
    const unsigned char* src = get_image(tile_index);
    unsigned char* line = dest + get_x(tile_index) +
                         canvas_width * get_y(tile_index);

    int x_offset = 24;  // Center of 48-pixel width
    int line_width = 0;

    // Draw expanding lines (1-12)
    for (int y = 0; y < 12; y++) {
        line_width += 4;
        x_offset -= 2;
        memcpy(line + x_offset, src, line_width);
        src += line_width;
        line += canvas_width;
    }

    // Draw contracting lines (13-23)
    for (int y = 12; y < 23; y++) {
        line_width -= 4;
        x_offset += 2;
        memcpy(line + x_offset, src, line_width);
        src += line_width;
        line += canvas_width;
    }

    // Draw extra graphics if present
    if (has_extra_graphics(tile_index)) {
        draw_extra_graphics(dest, tile_index, src + 576);  // Skip Z-data
    }
}
```

### Processing Map Data

```cpp
struct MapTile {
    int16_t x, y;
    int32_t tile_index;
    uint8_t sub_index, level, ice_growth;
};

std::vector<MapTile> parse_isomap_pack5(const std::string& compressed_data) {
    // 1. Decode base64
    std::vector<uint8_t> encoded = base64_decode(compressed_data);
    std::vector<uint8_t> decompressed;

    // 2. Decompress chunks
    size_t pos = 0;
    while (pos < encoded.size()) {
        uint16_t input_size = *(uint16_t*)&encoded[pos];
        uint16_t output_size = *(uint16_t*)&encoded[pos + 2];
        pos += 4;

        std::vector<uint8_t> chunk_out(output_size);
        lzo1x_decompress(&encoded[pos], input_size,
                        chunk_out.data(), &output_size, nullptr);

        decompressed.insert(decompressed.end(),
                          chunk_out.begin(), chunk_out.end());
        pos += input_size;
    }

    // 3. Parse tile structures
    std::vector<MapTile> tiles;
    for (size_t i = 0; i < decompressed.size(); i += 11) {
        MapTile tile;
        memcpy(&tile, &decompressed[i], 11);
        if (tile.x == 0 && tile.y == 0) break;  // Terminator
        tiles.push_back(tile);
    }

    return tiles;
}
```

## Development Guidelines

### Reading TMP Files

1. Parse file header to get dimensions and block size.
2. Read index table (BlockWidth × BlockHeight) to locate valid tile cells.
3. For each valid index:
   - Read `TileCellHeader` at `offset`.
   - Treat `ZDataOffset`, `ExtraDataOffset`, `ExtraZDataOffset` as relative to `offset` (header base).
   - Check flags (`HasExtraData`, `HasZData`) before reading optional data.
   - Read normal bytes: `(BlockImageWidth × BlockImageHeight) / 2`.
   - Read Z bytes: at header-relative `ZDataOffset` or immediately after normal bytes when `ZDataOffset == 0`.
   - Read extras: at header-relative `ExtraDataOffset`; ExtraZ at header-relative `ExtraZDataOffset` if present.
4. Handle edge cases:
   - Apply height shift: use `Y - Height × (BlockImageHeight/2)` and `ExtraY - Height × (BlockImageHeight/2)` for placement and bounds.
   - Negative X/Y offsets are valid.
   - Validate that every `base + offset + length` is within file bounds; skip if invalid.

### Rendering Implementation

**Coordinate Systems:**

- Handle isometric-to-rectangular drawing for diamond normals.
- Use height-adjusted Y for all placement.
- Account for negative X/Y.
- Don’t place cells using grid row/col; always use header X/Y.

**Graphics Processing:**

- Use per-pixel Z to composite: update a pixel only if incoming Z ≥ current depth.
- Normals: Z length equals normal length.
- Extras: use ExtraZ when present; choose a conservative default when absent.
- Transparency: color index 0 is transparent.
- Palette: convert 6-bit PAL to ARGB/RGB as needed.

**Performance Considerations:**

- Cache frequently accessed tile data
- Pre-calculate tile bounds for culling
- Use efficient memory layout for tile storage

### Map Tool Development

**Creating Maps:**

- Use `TileIndex` 0xFFFF for empty/clear cells
- Ensure proper sub-index assignment for multi-cell tiles
- Set appropriate height levels for gameplay mechanics

**Optimization Strategies:**

- Remove redundant height-0 clear tiles before compression
- Sort tiles optimally: X → TileIndex → SubTileIndex → Level
- Test compression ratios with different sorting methods

**Theater-Specific Features:**

- Implement ice growth logic for Snow theater
- Handle theater-specific land types correctly
- Account for tileset variations between games

### Error Handling Best Practices

**File Validation:**

- Check file header for reasonable dimensions.
- Validate index table entries are within file bounds.
- All optional data must be validated: ensure `(header_base + offset + length) ≤ file_length`.

**Graceful Degradation:**

- Handle missing variant files (A–G suffixes).
- Skip extras or Z sections with invalid offsets/lengths instead of attempting to draw them.
- Log diagnostics for unusual but valid configurations.

**Memory Management:**

- Use appropriate buffer sizes for decompression
- Handle large tiles (up to 10×10 cells) efficiently
- Prevent buffer overruns in graphics processing

## Reference Information

### File Locations

**Tiberian Sun:**

- TMP files: `tibsun.mix/isotemp.mix/*.tem`
- Theater data: `temperat.ini`

**Red Alert 2:**

- TMP files: `ra2.mix/isotemp.mix/*.tmp`
- Theater data: `temperat.ini`, `snow.ini`, `urban.ini`

### Related File Formats

**Theater INI Files:**

- Define tileset properties and tile indices
- Specify `ClearTile` index for blank terrain
- Control tile set organization and attributes

**MIX Archives:**

- Container format for TMP collections
- Theater-specific: `iso<theater>.mix`
- Requires MIX file reader for extraction

**SHP Files:**

- Sprite graphics for objects placed on terrain
- Different format from TMP terrain graphics
- Uses same palette system (PAL files)

### Version Differences

**Tiberian Sun vs Red Alert 2:**

- Block size: 48×24 (TS) vs 60×30 (RA2)
- Normal/Z sizes follow `(W×H)/2` rule (576 vs 900 bytes)
- Offsets are header-relative in both; Z can be inline after normal bytes when `ZDataOffset==0`

**Firestorm/Yuri's Revenge:**

- Same format as base games
- Additional theater types in some cases
- Expanded tileset libraries

### Tools and Libraries

**Recommended Libraries:**

- **miniLZO**: For IsoMapPack5 decompression
- **Base64**: For data encoding/decoding
- **Standard graphics libraries**: For palette conversion

**Existing Tools:**

- Various community-developed TMP viewers
- Map editors with TMP support
- Palette editors for PAL files

### Copyright and Licensing

This documentation is based on community reverse-engineering efforts and the original work by Olaf van der Spek (released under GNU General Public License). When implementing tools:

- Respect original game copyrights
- Don't redistribute original game assets
- Credit community research contributions
- Follow applicable open-source licenses

### Further Reading

- ModEnc Wiki: Community documentation for C&C modding
- XCC Utilities: Classic toolset for C&C file formats
- Community forums: PPMSite, ModDB, C&C Community

---

_This documentation represents the collective knowledge of the Command & Conquer modding community. It is provided for educational and development purposes to support the creation of tools and modifications for these classic games._
