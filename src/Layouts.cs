using System;
using System.Collections.Generic;

namespace KeyOverlay
{
    public static class Layouts
    {
        public static readonly string[] Names = new string[]
        {
            "4K", "6K", "8K", "12K", "16K", "20K", "24K",
            "108K", "Foot2K", "Foot4K", "Foot6K", "Foot8K"
        };

        public static List<Node> Build(string name)
        {
            if (name == null) name = "8K";
            switch (name.ToUpperInvariant())
            {
                case "4K": return Grid(new int[] { 0x44, 0x46, 0x4A, 0x4B }, 4, 64, 10);
                case "6K": return Grid(new int[] { 0x53, 0x44, 0x46, 0x4A, 0x4B, 0x4C }, 6, 64, 10);
                case "8K": return Grid(new int[] { 0x41, 0x53, 0x44, 0x46, 0x4A, 0x4B, 0x4C, 0xBA }, 8, 64, 10);
                case "12K": return Grid(new int[] { 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B, 0x4C, 0xBA, 0xDE, 0xDC }, 12, 58, 8);
                case "16K": return Grid(new int[] { 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49 }, 8, 58, 8);
                case "20K": return Grid(new int[] { 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4F, 0x50 }, 10, 54, 8);
                case "24K": return Grid(new int[] { 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B }, 8, 54, 8);
                case "FOOT2K": return Foot(2);
                case "FOOT4K": return Foot(4);
                case "FOOT6K": return Foot(6);
                case "FOOT8K": return Foot(8);
                case "108K": return Full();
            }
            return Grid(new int[] { 0x41, 0x53, 0x44, 0x46, 0x4A, 0x4B, 0x4C, 0xBA }, 8, 64, 10);
        }

        private static List<Node> Grid(int[] vks, int perRow, double box, double gap)
        {
            List<Node> list = new List<Node>();
            for (int i = 0; i < vks.Length; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                Node n = new Node();
                n.X = col * (box + gap);
                n.Y = row * (box + gap);
                n.W = box;
                n.H = box;
                n.Vk = vks[i];
                n.Label = Native.KeyName(vks[i]);
                list.Add(n);
            }
            return list;
        }

        private static List<Node> Foot(int count)
        {
            List<Node> list = new List<Node>();
            int[] vks = new int[] { 0x5A, 0x58, 0x43, 0x56, 0x4E, 0x4D, 0xBC, 0xBE };
            double box = 110;
            double gap = 16;
            int left = count / 2;
            for (int i = 0; i < count; i++)
            {
                int col = i < left ? i : i - left;
                int row = i < left ? 0 : 1;
                Node n = new Node();
                n.X = col * (box + gap);
                n.Y = row * (box + gap);
                n.W = box;
                n.H = box;
                n.Vk = vks[i % vks.Length];
                n.Label = (i < left ? "L" : "R") + ((i % left) + 1);
                n.Font = 34;
                list.Add(n);
            }
            return list;
        }

        private static Node Key(List<Node> list, string label, int vk, double x, double y, double units, double u, double gap)
        {
            Node n = new Node();
            n.X = x;
            n.Y = y;
            n.W = units * u - gap;
            n.H = u - gap;
            n.Vk = vk;
            n.Label = label;
            n.Font = Math.Min(18, (u - gap) * 0.42);
            list.Add(n);
            return n;
        }

        private static List<Node> Full()
        {
            List<Node> list = new List<Node>();
            double u = 42;
            double gap = 4;
            double rowY = u;

            Key(list, "Esc", 0x1B, 0, 0, 1, u, gap);
            double x = 1.4 * u;
            x = FnRow(list, x, 0, u, gap, 0x70, 4);
            x = FnRow(list, x + 0.25 * u, 0, u, gap, 0x74, 4);
            FnRow(list, x + 0.25 * u, 0, u, gap, 0x78, 4);
            double navX = 15.4 * u;
            Key(list, "PrtSc", 0x2C, navX, 0, 1, u, gap);
            Key(list, "ScrLk", 0x91, navX + u, 0, 1, u, gap);
            Key(list, "Pause", 0x13, navX + 2 * u, 0, 1, u, gap);

            // Row 1: ` 1..0 - = Back
            x = 0;
            x += 1 * u; Key(list, "`", 0xC0, x - 1 * u, rowY, 1, u, gap);
            int[] digits = new int[] { 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30 };
            foreach (int vk in digits) { Key(list, Native.KeyName(vk), vk, x, rowY, 1, u, gap); x += u; }
            Key(list, "-", 0xBD, x, rowY, 1, u, gap); x += u;
            Key(list, "=", 0xBB, x, rowY, 1, u, gap); x += u;
            Key(list, "Back", 0x08, x, rowY, 2, u, gap);

            // Row 2: Tab Q..P [ ] \
            rowY += u;
            x = 0;
            Key(list, "Tab", 0x09, x, rowY, 1.5, u, gap); x += 1.5 * u;
            int[] qrow = new int[] { 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4F, 0x50 };
            foreach (int vk in qrow) { Key(list, Native.KeyName(vk), vk, x, rowY, 1, u, gap); x += u; }
            Key(list, "[", 0xDB, x, rowY, 1, u, gap); x += u;
            Key(list, "]", 0xDD, x, rowY, 1, u, gap); x += u;
            Key(list, "\\", 0xDC, x, rowY, 1.5, u, gap);

            // Row 3: Caps A..L ; ' Enter
            rowY += u;
            x = 0;
            Key(list, "Caps", 0x14, x, rowY, 1.75, u, gap); x += 1.75 * u;
            int[] arow = new int[] { 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B, 0x4C };
            foreach (int vk in arow) { Key(list, Native.KeyName(vk), vk, x, rowY, 1, u, gap); x += u; }
            Key(list, ";", 0xBA, x, rowY, 1, u, gap); x += u;
            Key(list, "'", 0xDE, x, rowY, 1, u, gap); x += u;
            Key(list, "Enter", 0x0D, x, rowY, 2.25, u, gap);

            // Row 4: LShift Z..M , . / RShift
            rowY += u;
            x = 0;
            Key(list, "LShift", 0xA0, x, rowY, 2.25, u, gap); x += 2.25 * u;
            int[] zrow = new int[] { 0x5A, 0x58, 0x43, 0x56, 0x42, 0x4E, 0x4D };
            foreach (int vk in zrow) { Key(list, Native.KeyName(vk), vk, x, rowY, 1, u, gap); x += u; }
            Key(list, ",", 0xBC, x, rowY, 1, u, gap); x += u;
            Key(list, ".", 0xBE, x, rowY, 1, u, gap); x += u;
            Key(list, "/", 0xBF, x, rowY, 1, u, gap); x += u;
            Key(list, "RShift", 0xA1, x, rowY, 2.75, u, gap);

            // Row 5: LCtrl LWin LAlt Space RAlt RWin Menu RCtrl
            rowY += u;
            x = 0;
            Key(list, "LCtrl", 0xA2, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "LWin", 0x5B, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "LAlt", 0xA4, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "Space", 0x20, x, rowY, 6.25, u, gap); x += 6.25 * u;
            Key(list, "RAlt", 0xA5, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "RWin", 0x5C, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "Menu", 0x5D, x, rowY, 1.25, u, gap); x += 1.25 * u;
            Key(list, "RCtrl", 0xA3, x, rowY, 1.25, u, gap);

            // Nav cluster
            double ny = u;
            Key(list, "Ins", 0x2D, navX, ny, 1, u, gap);
            Key(list, "Home", 0x24, navX + u, ny, 1, u, gap);
            Key(list, "PgUp", 0x21, navX + 2 * u, ny, 1, u, gap);
            ny += u;
            Key(list, "Del", 0x2E, navX, ny, 1, u, gap);
            Key(list, "End", 0x23, navX + u, ny, 1, u, gap);
            Key(list, "PgDn", 0x22, navX + 2 * u, ny, 1, u, gap);
            ny += u;
            Key(list, "Up", 0x26, navX + u, ny, 1, u, gap);
            ny += u;
            Key(list, "Left", 0x25, navX, ny, 1, u, gap);
            Key(list, "Down", 0x28, navX + u, ny, 1, u, gap);
            Key(list, "Right", 0x27, navX + 2 * u, ny, 1, u, gap);

            // Numpad
            double nx = 19.4 * u;
            double numY = u;
            Key(list, "NumLk", 0x90, nx, numY, 1, u, gap);
            Key(list, "N/", 0x6F, nx + u, numY, 1, u, gap);
            Key(list, "N*", 0x6A, nx + 2 * u, numY, 1, u, gap);
            Key(list, "N-", 0x6D, nx + 3 * u, numY, 1, u, gap);
            numY += u;
            Key(list, "N7", 0x67, nx, numY, 1, u, gap);
            Key(list, "N8", 0x68, nx + u, numY, 1, u, gap);
            Key(list, "N9", 0x69, nx + 2 * u, numY, 1, u, gap);
            Key(list, "N+", 0x6B, nx + 3 * u, numY, 1, u, gap);
            numY += u;
            Key(list, "N4", 0x64, nx, numY, 1, u, gap);
            Key(list, "N5", 0x65, nx + u, numY, 1, u, gap);
            Key(list, "N6", 0x66, nx + 2 * u, numY, 1, u, gap);
            Key(list, "Enter", 0x0D, nx + 3 * u, numY, 1, u, gap);
            numY += u;
            Key(list, "N1", 0x61, nx, numY, 1, u, gap);
            Key(list, "N2", 0x62, nx + u, numY, 1, u, gap);
            Key(list, "N3", 0x63, nx + 2 * u, numY, 1, u, gap);
            Key(list, "=", 0x0D, nx + 3 * u, numY, 1, u, gap);
            numY += u;
            Key(list, "N0", 0x60, nx, numY, 2, u, gap);
            Key(list, "N.", 0x6E, nx + 2 * u, numY, 1, u, gap);
            Key(list, "+", 0x6B, nx + 3 * u, numY, 1, u, gap);

            return list;
        }

        private static double FnRow(List<Node> list, double x, double y, double u, double gap, int start, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int vk = start + i;
                Key(list, Native.KeyName(vk), vk, x, y, 1, u, gap);
                x += u;
            }
            return x;
        }
    }
}
