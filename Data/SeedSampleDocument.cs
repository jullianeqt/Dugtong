using System.IO.Compression;
using System.Text;

namespace Dugtong.Data;

/// <summary>
/// Generates a tiny placeholder PNG reading "SAMPLE ID / NOT REAL" for the demo verification documents.
/// Bytes are produced at runtime (no images are committed) and start with the PNG magic bytes,
/// so they pass <c>IFileStorageService</c> validation.
/// </summary>
public static class SeedSampleDocument
{
    public const string ContentType = "image/png";

    private const int Scale = 4;
    private const int Margin = 16;

    // 5x7 glyphs, one string per row, '#' = ink. Only the letters needed for the label.
    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['S'] = [".####", "#....", "#....", ".###.", "....#", "....#", "####."],
        ['A'] = [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['M'] = ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
        ['P'] = ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
        ['L'] = ["#....", "#....", "#....", "#....", "#....", "#....", "#####"],
        ['E'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
        ['I'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####"],
        ['D'] = ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
        ['N'] = ["#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#"],
        ['O'] = [".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
        ['T'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
        ['R'] = ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
    };

    private static readonly string[] Lines = ["SAMPLE ID", "NOT REAL"];

    public static byte[] CreatePng()
    {
        var cell = 6 * Scale;                       // 5 columns + 1 spacing
        var textWidth = Lines.Max(l => l.Length) * cell - Scale;
        var lineHeight = 7 * Scale;
        var gap = 2 * Scale;
        var width = textWidth + Margin * 2;
        var height = Lines.Length * lineHeight + (Lines.Length - 1) * gap + Margin * 2;

        var pixels = new byte[width * height];
        Array.Fill(pixels, (byte)235);
        for (var x = 0; x < width; x++) { pixels[x] = 60; pixels[(height - 1) * width + x] = 60; }
        for (var y = 0; y < height; y++) { pixels[y * width] = 60; pixels[y * width + width - 1] = 60; }

        for (var li = 0; li < Lines.Length; li++)
        {
            var top = Margin + li * (lineHeight + gap);
            for (var ci = 0; ci < Lines[li].Length; ci++)
            {
                if (!Glyphs.TryGetValue(Lines[li][ci], out var glyph)) continue;
                for (var gy = 0; gy < 7; gy++)
                for (var gx = 0; gx < 5; gx++)
                {
                    if (glyph[gy][gx] != '#') continue;
                    for (var dy = 0; dy < Scale; dy++)
                    for (var dx = 0; dx < Scale; dx++)
                        pixels[(top + gy * Scale + dy) * width + Margin + ci * cell + gx * Scale + dx] = 30;
                }
            }
        }

        // Raw scanlines: filter byte 0 + grayscale row.
        var raw = new byte[height * (width + 1)];
        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(pixels, y * width, raw, y * (width + 1) + 1, width);

        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(raw);

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var ihdr = new byte[13];
        WriteBigEndian(ihdr, 0, width);
        WriteBigEndian(ihdr, 4, height);
        ihdr[8] = 8;    // bit depth
        ihdr[9] = 0;    // grayscale
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", compressed.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        var lenBytes = new byte[4];
        WriteBigEndian(lenBytes, 0, data.Length);
        s.Write(lenBytes);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        var crcBytes = new byte[4];
        WriteBigEndian(crcBytes, 0, unchecked((int)Crc32(typeBytes, data)));
        s.Write(crcBytes);
    }

    private static void WriteBigEndian(byte[] buf, int offset, int value)
    {
        buf[offset] = (byte)(value >> 24);
        buf[offset + 1] = (byte)(value >> 16);
        buf[offset + 2] = (byte)(value >> 8);
        buf[offset + 3] = (byte)value;
    }

    private static uint Crc32(byte[] a, byte[] b)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var part in new[] { a, b })
            foreach (var x in part)
            {
                crc ^= x;
                for (var k = 0; k < 8; k++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        return ~crc;
    }
}
