// Miguel Rodríguez Gallego
// Builds the two data files demo 06 reads, from public-domain sources:
//   1. NASA Visible Earth topography (16-bit greyscale PNG, 16384 × 8192, equirectangular), box-averaged to 1024 × 512
//   2. Natural Earth 1:110m countries (GeoJSON), turned into a compact binary of named rings in degrees
//
// Usage: dotnet run -- <topography.png> <countries.geojson> <output folder>
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

static class Program
{
    const int OutWidth = 1024, OutHeight = 512;

    static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Usage: EarthData <topography.png> <countries.geojson> <output folder>");
            return 1;
        }
        Directory.CreateDirectory(args[2]);
        WriteHeights(args[0], Path.Combine(args[2], "ProcGen-EarthHeight.bytes"));
        WriteCountries(args[1], Path.Combine(args[2], "ProcGen-EarthCountries.bytes"));
        return 0;
    }

    // ------------------------------------------------------------------ heights

    /// <summary>
    ///     A minimal PNG reader for one case: 16-bit greyscale, not interlaced. Rows are unfiltered one at a time
    ///     (only the previous row is kept), so the 268 MB image never sits in memory, and summed into output cells.
    /// </summary>
    static void WriteHeights(string path, string output)
    {
        using var file = File.OpenRead(path);
        var signature = new byte[8];
        file.ReadExactly(signature);

        int width = 0, height = 0;
        var idat = new MemoryStream();
        var header = new byte[8];
        while (true)
        {
            file.ReadExactly(header);
            int length = BinaryPrimitives.ReadInt32BigEndian(header);
            string type = System.Text.Encoding.ASCII.GetString(header, 4, 4);
            var data = new byte[length];
            file.ReadExactly(data);
            file.ReadExactly(new byte[4]); // CRC
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(4));
                if (data[8] != 16 || data[9] != 0 || data[12] != 0)
                    throw new NotSupportedException("Only 16-bit greyscale, non-interlaced PNGs");
            }
            else if (type == "IDAT") idat.Write(data);
            else if (type == "IEND") break;
        }
        Console.WriteLine($"Topography {width} × {height}");

        const int bpp = 2;
        int stride = width * bpp;
        var previous = new byte[stride];
        var row = new byte[stride];
        var sums = new double[OutWidth * OutHeight];
        int blockX = width / OutWidth, blockY = height / OutHeight;

        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        var filter = new byte[1];
        for (int y = 0; y < height; y++)
        {
            z.ReadExactly(filter);
            z.ReadExactly(row);
            for (int i = 0; i < stride; i++)
            {
                int a = i >= bpp ? row[i - bpp] : 0, b = previous[i], c = i >= bpp ? previous[i - bpp] : 0;
                int predictor = filter[0] switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException($"Filter {filter[0]}"),
                };
                row[i] = (byte)(row[i] + predictor);
            }
            int outY = y / blockY;
            for (int x = 0; x < width; x++)
                sums[outY * OutWidth + x / blockX] += (row[x * 2] << 8) | row[x * 2 + 1];
            (previous, row) = (row, previous);
        }

        using var writer = new BinaryWriter(File.Create(output));
        writer.Write(OutWidth);
        writer.Write(OutHeight);
        double perCell = blockX * blockY;
        int highest = 0;
        foreach (double s in sums)
        {
            int v = (int)Math.Round(s / perCell);
            highest = Math.Max(highest, v);
            writer.Write((ushort)v);
        }
        Console.WriteLine($"Wrote {OutWidth} × {OutHeight} heights, highest {highest}");
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    // ------------------------------------------------------------------ countries

    /// <summary> Format: count, then per country its name, its ring count, and per ring the point count and (lon, lat) floats </summary>
    static void WriteCountries(string path, string output)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var countries = new List<(string name, List<List<(float lon, float lat)>> rings)>();
        foreach (var feature in json.RootElement.GetProperty("features").EnumerateArray())
        {
            string name = feature.GetProperty("properties").GetProperty("NAME").GetString();
            var geometry = feature.GetProperty("geometry");
            var rings = new List<List<(float, float)>>();
            // Polygon or MultiPolygon: found by depth rather than trusting the type, since files nest them unevenly
            Collect(geometry.GetProperty("coordinates"), rings);
            countries.Add((name, rings));
        }

        using var writer = new BinaryWriter(File.Create(output));
        writer.Write(countries.Count);
        int points = 0;
        foreach (var (name, rings) in countries)
        {
            writer.Write(name);
            writer.Write(rings.Count);
            foreach (var ring in rings)
            {
                writer.Write(ring.Count);
                foreach (var (lon, lat) in ring)
                {
                    writer.Write(lon);
                    writer.Write(lat);
                }
                points += ring.Count;
            }
        }
        Console.WriteLine($"Wrote {countries.Count} countries, {points} points");
    }

    /// <summary> Only the outer ring of each polygon: holes are lakes and enclaves, too small to matter at this scale </summary>
    static void Collect(JsonElement e, List<List<(float, float)>> rings)
    {
        // How many arrays deep the numbers are: 2 for a ring, 3 for a polygon (outer ring first), 4 for several
        int depth = 0;
        for (var x = e; x.ValueKind == JsonValueKind.Array; x = x[0]) depth++;
        if (depth == 2) { AddRing(e, rings); return; }
        if (depth == 3) { AddRing(e[0], rings); return; }
        foreach (var child in e.EnumerateArray()) Collect(child, rings);
    }

    static void AddRing(JsonElement points, List<List<(float, float)>> rings)
    {
        var ring = new List<(float, float)>();
        foreach (var point in points.EnumerateArray())
            ring.Add(((float)point[0].GetDouble(), (float)point[1].GetDouble()));
        rings.Add(ring);
    }
}
