using System;
using QudEvolutionBenchmark;

// The cell mask: the true gameplay cells of an effect as 80 x 25 RGBA bytes for the _QMask texture of the QEB
// shaders. Contract: the comment above q_mask in fx/shaders/QebFx.cginc. scripts/v052/fxmask.py is the same
// algorithm in Python (the lab) and tests/v052/fxmask_check.py proves that both give the same bytes.
//   r  signed distance from the cell's centre to the outline of the cell set, in iso units (a cell is 1 wide and
//      1.5 tall, cells are rectangles), inside positive, stored as 0.5 + d / 16 and clamped (+-8 units)
//   g  pattern lines: Main 255, Cross 191, Second 128, else 0
//   b  landmarks: Node 255, Safe 128, else 0
//   a  order from the origin: iso distance to the origin / the largest such distance in the area; 0 outside
// Byte offset of cell (x, y): ((24 - y) * 80 + x) * 4. Unity keeps texture row 0 at the BOTTOM (v = 0), so the
// shader's lookup uv = ((x + 0.5) / 80, 1 - (y + 0.5) / 25) returns cell (x, y).
// Cells outside the map are ignored. A cell listed twice keeps the largest g and b and the lowest front.
// Options:
//   mapEdge  the map border counts as an outline. Default: an area cut by the border reads as going on beyond it.
//   fronts   n > 1: QebFxCell.Tag is a front index and a = (min(Tag, n - 1) + order) / n, so the fronts follow each
//            other through 0..1 (UltimateGathered).
//   spread   a cell outside the area, up to 8 units away, takes the a of the nearest area cell instead of 0, so a
//            bilinear read of a does not fall towards 0 inside the border cells. Equally near cells: the one in the
//            cell's own column, then in the nearer column, then on the left; in a column the upper one.
// The texture is clamped, so beyond the map a shader reads the border texels again: an effect ends its area at the
// map border itself (fx/shaders/probe/QebMaskProbe.shader shows how).
// Everything is integer arithmetic (no float rounding), allocates nothing per call and uses no Unity type.
// The caller uploads the buffer on Unity's main thread: Texture2D(80, 25, TextureFormat.RGBA32, no mip maps),
// FilterMode.Bilinear, TextureWrapMode.Clamp, LoadRawTextureData(rgba), Apply(false).
namespace QebCelestialFx
{
    public static class QebFxMask
    {
        public const int Width = 80, Height = 25, Bytes = Width * Height * 4;
        // QebFxCell.Role values (QudEvolutionBenchmark.ApexShape); 0 = a cell of the area without a role.
        public const byte Main = 1, Second = 2, Safe = 3, Node = 4, Cross = 5, Body = 6;

        const int Far = 1 << 20;   // "no such cell" cost
        const int Sat = 1024;      // 16 x (8 units) squared: the clamp of r
        const int Reach = 8;       // columns searched on each side (8.5 cells are more than 8 units away)
        // 16 x squared iso distance from a cell centre to the rectangle of a cell n columns / n rows away:
        // columns 4 (2n - 1)^2, rows 9 (2n - 1)^2; a row distance of 6 or more is beyond the clamp.
        static readonly int[] ColCost = { 0, 4, 36, 100, 196, 324, 484, 676, 900 };
        static readonly int[] RowCost = { 0, 9, 81, 225, 441, 729, Far };
        static readonly byte[] Green = { 0, 255, 128, 0, 0, 191, 0 };
        static readonly byte[] Blue = { 0, 0, 0, 128, 255, 0, 0 };
        static readonly byte[] InByte = new byte[Sat + 1], OutByte = new byte[Sat + 1];
        static readonly byte[] mark = new byte[Width * Height];          // 0 = not in the area, else front + 1
        static readonly int[] toIn = new int[Width * Height], toOut = new int[Width * Height];
        static readonly sbyte[] rowTo = new sbyte[Width * Height];      // rows to the nearest area cell of the column
        static readonly object gate = new object();

        static QebFxMask()
        {
            // byte = round(255 (0.5 +- sqrt(D) / 64)) for D = 16 d^2, decided on integers:
            // inside 128 + floor(255 sqrt(D) / 64), outside 128 - ceil(255 sqrt(D) / 64).
            for (int d = 0; d <= Sat; d++)
            {
                long n = 65025L * d, root = Isqrt(n);
                long up = 128 + root / 64, down = 128 - ((root * root < n ? root + 1 : root) + 63) / 64;
                InByte[d] = (byte)(up > 255 ? 255 : up); OutByte[d] = (byte)(down < 0 ? 0 : down);
            }
        }

        static long Isqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)Math.Sqrt((double)v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }

        // The area of a technique, Domain or front with its roles. Returns the number of area cells in the map.
        public static int Build(QebFxCell[] cells, int originX, int originY, byte[] rgba, int count = -1, bool mapEdge = false, int fronts = 1, bool spread = false)
        {
            return Run(cells, count, originX, originY, rgba, true, false, mapEdge, fronts, spread);
        }

        // A plain cell list: roles and tags are ignored, every cell counts as Body (g = b = 0).
        public static int BuildPlain(QebFxCell[] cells, int originX, int originY, byte[] rgba, int count = -1, bool mapEdge = false, bool spread = false)
        {
            return Run(cells, count, originX, originY, rgba, false, false, mapEdge, 1, spread);
        }

        // Points (struck creature cells): r from the point set, a = 255 on every point, g = b = 0.
        public static int BuildPoints(QebFxCell[] points, byte[] rgba, int count = -1)
        {
            return Run(points, count, 0, 0, rgba, false, true, false, 1, false);
        }

        static int Run(QebFxCell[] cells, int count, int ox, int oy, byte[] rgba, bool roles, bool points, bool mapEdge, int fronts, bool spread)
        {
            if (rgba == null || rgba.Length < Bytes) throw new ArgumentException("QebFxMask needs a buffer of 8000 bytes.", "rgba");
            int n = cells == null ? 0 : count < 0 || count > cells.Length ? cells.Length : count;
            if (fronts < 1) fronts = 1; else if (fronts > 255) fronts = 255;
            lock (gate)
            {
                Array.Clear(mark, 0, mark.Length); Array.Clear(rgba, 0, Bytes);
                int members = 0; long farthest = 0;
                for (int k = 0; k < n; k++)
                {
                    int x = cells[k].X, y = cells[k].Y;
                    if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                    int i = y * Width + x, front = cells[k].Tag < fronts ? cells[k].Tag : fronts - 1;
                    if (mark[i] == 0)
                    {
                        mark[i] = (byte)(front + 1); members++;
                        long far = Order(x - ox, y - oy); if (far > farthest) farthest = far;
                    }
                    else if (front + 1 < mark[i]) mark[i] = (byte)(front + 1);
                    if (!roles) continue;
                    int role = cells[k].Role; if (role >= Green.Length) continue;
                    int o = ((Height - 1 - y) * Width + x) * 4;
                    if (Green[role] > rgba[o + 1]) rgba[o + 1] = Green[role];
                    if (Blue[role] > rgba[o + 2]) rgba[o + 2] = Blue[role];
                }
                Columns(mapEdge);
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        int i = y * Width + x, o = ((Height - 1 - y) * Width + x) * 4;
                        bool inside = mark[i] != 0, border = inside && mapEdge;
                        int[] cost = inside ? toOut : toIn;
                        int best = cost[i], at = i;
                        for (int k = 1; k <= Reach; k++)
                        {
                            int a = ColCost[k]; if (a >= best) break;
                            if (x - k >= 0) { int v = a + cost[i - k]; if (v < best) { best = v; at = i - k; } } else if (border) best = a;
                            if (x + k < Width) { int v = a + cost[i + k]; if (v < best) { best = v; at = i + k; } } else if (border && a < best) best = a;
                        }
                        bool near = best <= Sat;
                        if (!near) best = Sat;
                        rgba[o] = inside ? InByte[best] : OutByte[best];
                        if (points) { if (inside) rgba[o + 3] = 255; continue; }
                        if (!inside) { if (!spread || !near) continue; i = at + rowTo[at] * Width; }
                        rgba[o + 3] = OrderByte(i % Width - ox, i / Width - oy, mark[i] - 1, fronts, farthest);
                    }
                return members;
            }
        }

        // 4 x squared iso distance between two cells.
        static long Order(int dx, int dy) { return 4L * dx * dx + 9L * dy * dy; }

        // round(255 (front + sqrt(order / farthest)) / fronts), decided on integers.
        static byte OrderByte(int dx, int dy, int front, int fronts, long farthest)
        {
            long m = farthest == 0 ? 0 : Isqrt(260100L * Order(dx, dy) / farthest);
            return (byte)(((m + 510L * front) / fronts + 1) / 2);
        }

        // Per cell: cost of the nearest area cell (toIn, its row offset in rowTo; the upper one on a tie) and of the
        // nearest other cell (toOut) in its own column.
        static void Columns(bool mapEdge)
        {
            for (int x = 0; x < Width; x++)
            {
                int near = 6, other = mapEdge ? 0 : 6;
                for (int y = 0; y < Height; y++)
                {
                    int i = y * Width + x;
                    if (mark[i] != 0) { near = 0; if (other < 6) other++; } else { other = 0; if (near < 6) near++; }
                    toIn[i] = near; toOut[i] = other; rowTo[i] = (sbyte)-near;
                }
                near = 6; other = mapEdge ? 0 : 6;
                for (int y = Height - 1; y >= 0; y--)
                {
                    int i = y * Width + x;
                    if (mark[i] != 0) { near = 0; if (other < 6) other++; } else { other = 0; if (near < 6) near++; }
                    if (near < toIn[i]) { toIn[i] = near; rowTo[i] = (sbyte)near; }
                    toIn[i] = RowCost[toIn[i]]; toOut[i] = RowCost[other < toOut[i] ? other : toOut[i]];
                }
            }
        }
    }
}
